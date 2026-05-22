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

        public K40CommandService(
            ILogger<K40CommandService> logger)
        {
            _logger = logger;
        }

        public async Task<string> HandleGetRequestAsync(IQueryCollection query)
        {
            try
            {
                var sn = query["SN"].ToString();

                _logger.LogInformation("K40 Command Poll => SN: {SN}", sn);

                var sql = @"UPDATE TOP (1) DeviceCommands
                            SET 
                                Status = 'SENT',
                                SentAt = GETDATE(),
                                LastTriedAt = GETDATE(),
                                RetryCount = RetryCount + 1
                            OUTPUT INSERTED.Command, INSERTED.Id
                            WHERE 
                                DeviceSN = @SN
                                AND Status IN ('PENDING', 'FAILED')
                                AND RetryCount < MaxRetry
                                AND (ExpiresAt IS NULL OR ExpiresAt > GETDATE())
                            ORDER BY Priority ASC, CreatedAt ASC;
                        ";

                var result = await DBHelper.QueryFirstOrDefaultAsync<dynamic>(
                    sql,
                    new { SN = sn }
                );

                if (result == null)
                    return "OK";

                // log delivery
                await LogCommandEvent(sn, result.Id, result.Command, "SENT", "Delivered to device");

                return result.Command;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Command polling failed");
                return "OK";
            }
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
                (DeviceSN, CommandId, Command, Event, Message)
                VALUES
                (@SN, @CommandId, @Command, @Event, @Message)
            ";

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
