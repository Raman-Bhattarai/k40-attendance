using Dapper;
using Helper.DBHelper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Services.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Service
{
    public class K40CommandRepository : IK40CommandRepository
    {
        private readonly ILogger<K40CommandRepository> _logger;

        public K40CommandRepository(ILogger<K40CommandRepository> logger)
        {
            _logger = logger;
        }

        public async Task RegisterDeviceIfNotExistsAsync(string sn)
        {
            try
            {
                using var connection = DBHelper.GetConnection();

                var sql = @"
                            IF NOT EXISTS (
                                SELECT 1
                                FROM Devices
                                WHERE SerialNumber = @SerialNumber
                            )
                            BEGIN
                                INSERT INTO K40Devices
                                (
                                    SerialNumber,
                                    DeviceName,
                                    IsActive,
                                    CreatedAt,
                                    LastSeenAt
                                )
                                VALUES
                                (
                                    @SerialNumber,
                                    @DeviceName,
                                    1,
                                    GETDATE(),
                                    GETDATE()
                                )
                            END
                            ";

                await connection.ExecuteAsync(
                    sql,
                    new
                    {
                        SerialNumber = sn,
                        DeviceName = $"ZKTeco-{sn}"
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to register device => SN: {SN}",
                    sn);

                throw;
            }
        }

        public async Task UpdateDeviceLastSeenAsync(string sn)
        {
            try
            {
                using var connection = DBHelper.GetConnection();

                var sql = @"
                            UPDATE Devices
                            SET
                                LastSeenAt = GETDATE()
                            WHERE SerialNumber = @SerialNumber
                            ";

                await connection.ExecuteAsync(
                    sql,
                    new
                    {
                        SerialNumber = sn
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed updating device last seen => SN: {SN}",
                    sn);

                throw;
            }
        }

        // ---------------------------------------------------
        // Update main command status table
        // ---------------------------------------------------
        public async Task<bool> UpdateCommandResultAsync(
            string sn,
            string commandId,
            bool isSuccess,
            string? result,
            string? commandText,
            string rawResponse)
        {
            try
            {
                using var conn = DBHelper.GetConnection();

                var sql = @"
                            UPDATE DeviceCommands
                            SET 
                                Status = @Status,
                                Result = @Result,
                                CommandText = @CommandText,
                                Response = @Response,
                                UpdatedAt = GETDATE()
                            WHERE DeviceSN = @SN 
                              AND CommandId = @CommandId
                              AND Status = 'Pending'";

                using var cmd = new SqlCommand(sql, conn);

                cmd.Parameters.AddWithValue("@SN", sn);
                cmd.Parameters.AddWithValue("@CommandId", commandId);
                cmd.Parameters.AddWithValue("@Status", isSuccess ? "Success" : "Failed");
                cmd.Parameters.AddWithValue("@Result", (object?)result ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CommandText", (object?)commandText ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Response", rawResponse);

                var rows = await cmd.ExecuteNonQueryAsync();

                if (rows == 0)
                {
                    _logger.LogWarning(
                        "No command row updated. SN: {SN}, CommandId: {CommandId}",
                        sn, commandId);
                }

                return rows > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to update command result. SN: {SN}, CommandId: {CommandId}",
                    sn, commandId);

                return false;
            }
        }

        // ---------------------------------------------------
        // Insert audit log table
        // ---------------------------------------------------
        public async Task InsertCommandLogAsync(
            string sn,
            string commandId,
            string? commandText,
            string? result,
            bool isSuccess,
            string rawResponse)
        {
            try
            {
                using var conn = DBHelper.GetConnection();

                var sql = @"
                            INSERT INTO CommandLogs
                            (
                                DeviceSN,
                                CommandId,
                                CommandText,
                                Result,
                                IsSuccess,
                                RawResponse,
                                CreatedAt
                            )
                            VALUES
                            (
                                @SN,
                                @CommandId,
                                @CommandText,
                                @Result,
                                @IsSuccess,
                                @RawResponse,
                                GETDATE()
                            )";

                using var cmd = new SqlCommand(sql, conn);

                cmd.Parameters.AddWithValue("@SN", sn);
                cmd.Parameters.AddWithValue("@CommandId", commandId);
                cmd.Parameters.AddWithValue("@CommandText", (object?)commandText ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Result", (object?)result ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@IsSuccess", isSuccess);
                cmd.Parameters.AddWithValue("@RawResponse", rawResponse);

                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to insert command log. SN: {SN}, CommandId: {CommandId}",
                    sn, commandId);
            }
        }
    }
}
