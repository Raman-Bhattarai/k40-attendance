using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Models.Model;
using Services.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Service
{
    public class K40CommandResultService : IK40CommandResultInterface
    {
        private readonly ILogger<K40CommandResultService> _logger;
        private readonly IK40CommandRepository _repo;

        public K40CommandResultService(
            ILogger<K40CommandResultService> logger,
            IK40CommandRepository repo)
        {
            _logger = logger;
            _repo = repo;
        }

        public async Task<string> HandleDeviceCmdAsync(IQueryCollection query, string body)
        {
            try
            {
                var sn = query["SN"].ToString()?.Trim();

                if (string.IsNullOrWhiteSpace(sn))
                {
                    _logger.LogWarning("DeviceCmd rejected: Missing SN");
                    return "ERROR";
                }

                await _repo.UpdateDeviceLastSeenAsync(sn);

                await _repo.RegisterDeviceIfNotExistsAsync(sn);

                _logger.LogInformation(
                    "Device command result received => SN: {SN}",
                    sn);

                _logger.LogDebug(
                    "Raw devicecmd body from {SN}: {Body}",
                    sn,
                    body);

                if (string.IsNullOrWhiteSpace(body))
                {
                    _logger.LogWarning(
                        "Empty devicecmd body received from device {SN}",
                        sn);

                    return "OK";
                }

                var results = ParseCommandResults(body);

                if (results.Count == 0)
                {
                    _logger.LogWarning(
                        "No valid command result found from device {SN}",
                        sn);

                    return "OK";
                }

                foreach (var parsed in results)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(parsed.CommandId))
                            continue;

                        var isSuccess = IsSuccess(parsed.Result);

                        // --------------------------------------------
                        // Update command execution status
                        // --------------------------------------------
                        await _repo.UpdateCommandResultAsync(
                            sn,
                            parsed.CommandId,
                            isSuccess,
                            parsed.Result,
                            parsed.CommandText,
                            parsed.RawLine
                        );

                        // --------------------------------------------
                        // Insert audit log
                        // --------------------------------------------
                        await _repo.InsertCommandLogAsync(
                            sn,
                            parsed.CommandId,
                            parsed.CommandText,
                            parsed.Result,
                            isSuccess,
                            parsed.RawLine
                        );

                        _logger.LogInformation(
                            "Command processed => SN: {SN}, CommandId: {CommandId}, Success: {Success}",
                            sn,
                            parsed.CommandId,
                            isSuccess);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Failed processing command result => SN: {SN}, CommandId: {CommandId}",
                            sn,
                            parsed.CommandId);
                    }
                }

                // ----------------------------------------------------
                // 7. RESPONSE TO DEVICE
                // ----------------------------------------------------
                return "OK";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "K40 Command Result processing failed");

                return "ERROR";
            }
        }

        // -----------------------------
        // Status checker
        // -----------------------------
        private bool IsSuccess(string? result)
        {
            if (string.IsNullOrWhiteSpace(result))
                return false;

            result = result.Trim();

            return result == "0"
                || result == "OK"
                || result == "ok"
                || result == "SUCCESS"
                || result == "success";
        }

        // -----------------------------
        // Parser
        // -----------------------------
        private List<CommandResultDto> ParseCommandResults(string body)
        {
            var results = new List<CommandResultDto>();

            if (string.IsNullOrWhiteSpace(body))
                return results;

            // --------------------------------------------------------
            // Normalize line endings
            // --------------------------------------------------------
            body = body.Replace("\r", "");

            // --------------------------------------------------------
            // Split lines
            // --------------------------------------------------------
            var lines = body
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            // --------------------------------------------------------
            // If device sent single-line response
            // --------------------------------------------------------
            if (lines.Count == 0)
            {
                lines.Add(body.Trim());
            }

            // --------------------------------------------------------
            // Parse each line
            // --------------------------------------------------------
            foreach (var line in lines)
            {
                try
                {
                    var parsed = ParseSingleCommandResult(line);

                    if (parsed != null)
                    {
                        parsed.RawLine = line;
                        results.Add(parsed);
                    }
                }
                catch
                {
                    // Ignore malformed lines
                }
            }

            return results;
        }

        private CommandResultDto? ParseSingleCommandResult(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return null;

            // =======================================================
            // FORMAT 1
            // C:1:OK
            // =======================================================
            if (line.StartsWith("C:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(':');

                return new CommandResultDto
                {
                    CommandId = parts.Length > 1
                        ? parts[1]?.Trim()
                        : null,

                    Result = parts.Length > 2
                        ? parts[2]?.Trim()
                        : null
                };
            }

            // =======================================================
            // FORMAT 2
            // ID=1&Return=0&CMD=INFO
            // =======================================================
            if (line.Contains("="))
            {
                var dict = line
                    .Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Split('=', 2))
                    .Where(x => x.Length == 2)
                    .ToDictionary(
                        x => x[0].Trim(),
                        x => x[1].Trim(),
                        StringComparer.OrdinalIgnoreCase);

                return new CommandResultDto
                {
                    CommandId =
                        dict.GetValueOrDefault("ID"),

                    Result =
                        dict.GetValueOrDefault("Return"),

                    CommandText =
                        dict.GetValueOrDefault("CMD")
                };
            }

            // =======================================================
            // FORMAT 3
            // 123\tOK
            // =======================================================
            if (line.Contains('\t'))
            {
                var parts = line.Split('\t');

                return new CommandResultDto
                {
                    CommandId = parts.Length > 0
                        ? parts[0]?.Trim()
                        : null,

                    Result = parts.Length > 1
                        ? parts[1]?.Trim()
                        : null
                };
            }

            return null;
        }
    }
}
