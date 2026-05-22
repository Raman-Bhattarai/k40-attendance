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

        public async Task<string> HandleDeviceCmdAsync(
            IQueryCollection query,
            string body)
        {
            try
            {
                var sn = query["SN"].ToString();

                if (string.IsNullOrWhiteSpace(sn))
                    return "ERROR";

                _logger.LogInformation("Command result received => SN: {SN}", sn);
                _logger.LogInformation("Raw Body: {Body}", body);

                var parsed = ParseCommandResult(body);

                if (parsed == null || string.IsNullOrWhiteSpace(parsed.CommandId))
                {
                    _logger.LogWarning("Invalid command result format from device {SN}", sn);
                    return "OK";
                }

                // ---------------------------------------------------
                // 1. Determine status
                // ---------------------------------------------------
                var isSuccess = IsSuccess(parsed.Result);

                // ---------------------------------------------------
                // 2. Update command execution record
                // ---------------------------------------------------
                var updateResult = await _repo.UpdateCommandResultAsync(
                    sn,
                    parsed.CommandId,
                    isSuccess,
                    parsed.Result,
                    parsed.CommandText,
                    body
                );

                // ---------------------------------------------------
                // 3. Insert command log (audit trail)
                // ---------------------------------------------------
                await _repo.InsertCommandLogAsync(
                    sn,
                    parsed.CommandId,
                    parsed.CommandText,
                    parsed.Result,
                    isSuccess,
                    body
                );

                _logger.LogInformation(
                    "Command processed => SN: {SN}, CommandId: {CommandId}, Success: {Success}",
                    sn,
                    parsed.CommandId,
                    isSuccess);

                return "OK";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "K40 Command Result processing failed");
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

            return result == "0"
                || result.Equals("OK", StringComparison.OrdinalIgnoreCase)
                || result.Equals("SUCCESS", StringComparison.OrdinalIgnoreCase);
        }

        // -----------------------------
        // Parser
        // -----------------------------
        private CommandResultDto ParseCommandResult(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return new CommandResultDto();

            // Format: C:1:OK
            if (body.StartsWith("C:"))
            {
                var parts = body.Split(':');

                return new CommandResultDto
                {
                    CommandId = parts.Length > 1 ? parts[1] : null,
                    Result = parts.Length > 2 ? parts[2] : null
                };
            }

            // Format: ID=1&Return=0&CMD=INFO
            var dict = body
                .Split('&')
                .Select(x => x.Split('='))
                .Where(x => x.Length == 2)
                .ToDictionary(x => x[0], x => x[1]);

            return new CommandResultDto
            {
                CommandId = dict.GetValueOrDefault("ID"),
                Result = dict.GetValueOrDefault("Return"),
                CommandText = dict.GetValueOrDefault("CMD")
            };
        }
    }
}
