using Helper.DBHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Services.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Service
{
    public class K40CommandService : IK40CommandInterface
    {
        private readonly ILogger<K40CommandService> _logger;

        public K40CommandService(ILogger<K40CommandService> logger)
        {
            _logger = logger;
        }

        public async Task<string> HandleGetRequestAsync(HttpContext httpContext, IQueryCollection query)
        {
            try
            {
                var sn = query["SN"].ToString().Trim();

                if (string.IsNullOrWhiteSpace(sn))
                {
                    _logger.LogWarning("K40 getrequest without SN");
                    return "OK";
                }

                var ip =
                    httpContext.Connection.RemoteIpAddress?.ToString();

                var pushVersion = query["pushver"].ToString();
                var options = query["options"].ToString();
                var language = query["language"].ToString();

                _logger.LogInformation(
                    "K40 Command Poll => SN: {SN}, IP: {IP}",
                    sn,
                    ip);

                // =========================
                // REGISTER / UPDATE DEVICE
                // =========================

                await UpsertDeviceAsync(
                    sn,
                    ip,
                    pushVersion,
                    options,
                    language);

                // =========================
                // GET NEXT COMMAND
                // =========================

                var sql = @";WITH NextCommand AS
                            (
                                SELECT TOP 1 *
                                FROM DeviceCommands WITH (UPDLOCK, READPAST)
                                WHERE
                                    DeviceSN = @SN
                                    AND Status IN ('PENDING', 'FAILED')
                                    AND RetryCount < MaxRetry
                                    AND (
                                        ExpiresAt IS NULL
                                        OR ExpiresAt > GETDATE()
                                    )
                                ORDER BY
                                    Priority ASC,
                                    CreatedAt ASC
                            )

                            UPDATE NextCommand
                            SET
                                Status = 'SENT',
                                SentAt = ISNULL(SentAt, GETDATE()),
                                LastTriedAt = GETDATE(),
                                RetryCount = RetryCount + 1
                            OUTPUT
                                INSERTED.Id,
                                INSERTED.Command,
                                INSERTED.CommandType,
                                INSERTED.Priority;
                        ";

                var result = await DBHelper.QueryFirstOrDefaultAsync<dynamic>(
                    sql,
                    new { SN = sn }
                );

                if (result == null)
                {
                    await UpdateDeviceHeartbeatAsync(sn);

                    return "OK";
                }

                // log delivery
                await LogCommandEvent(sn, result.Id, result.Command, "SENT", "Delivered to device");

                await UpdateDeviceHeartbeatAsync(sn);

                return result.Command;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Command polling failed");
                return "OK";
            }
        }

        // =========================
        // DEVICE REGISTRATION
        // =========================
        public async Task UpsertDeviceAsync(
            string sn,
            string? ip,
            string? pushVersion,
            string? options,
            string? language)
        {
            var sql = @"
                        IF EXISTS (SELECT 1 FROM Devices WHERE SN = @SN)
                        BEGIN
                            UPDATE Devices
                            SET
                                LastSeenAt = GETDATE(),
                                IPAddress = @IP,
                                PushVersion = @PushVersion,
                                DeviceOptions = @Options,
                                Language = @Language,
                                IsOnline = 1,
                                LastIPAddress = @IP
                            WHERE SN = @SN
                        END
                        ELSE
                        BEGIN
                            INSERT INTO Devices
                            (
                                SN,
                                DeviceName,
                                FirstSeenAt,
                                LastSeenAt,
                                IPAddress,
                                LastIPAddress,
                                PushVersion,
                                DeviceOptions,
                                Language,
                                IsOnline,
                                CreatedAt
                            )
                            VALUES
                            (
                                @SN,
                                @SN,
                                GETDATE(),
                                GETDATE(),
                                @IP,
                                @IP,
                                @PushVersion,
                                @Options,
                                @Language,
                                1,
                                GETDATE()
                            )
                        END";

            await DBHelper.ExecuteAsync(sql, new
            {
                SN = sn,
                IP = ip,
                PushVersion = pushVersion,
                Options = options,
                Language = language
            });
        }

        // =========================
        // HEARTBEAT
        // =========================
        public async Task UpdateDeviceHeartbeatAsync(string sn, string? ip = null)
        {
            var sql = @"
        UPDATE Devices
        SET
            LastSeenAt = GETDATE(),
            IsOnline = 1,
            IPAddress = COALESCE(@IP, IPAddress)
        WHERE SN = @SN";

            await DBHelper.ExecuteAsync(sql, new
            {
                SN = sn,
                IP = ip
            });
        }

        private async Task LogCommandEvent(
        string sn,
        long commandId,
        string command,
        string evt,
        string message)
        {
            var sql = @"
                        INSERT INTO DeviceCommandLogs
                        (
                            DeviceSN,
                            CommandId,
                            Command,
                            Event,
                            Message,
                            CreatedAt
                        )
                        VALUES
                        (
                            @SN,
                            @CommandId,
                            @Command,
                            @Event,
                            @Message,
                            GETDATE()
                        )";

            await DBHelper.ExecuteAsync(sql, new
            {
                SN = sn,
                CommandId = commandId,
                Command = command,
                Event = evt,
                Message = message
            });
        }
    }
}
