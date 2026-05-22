using Helper.DBHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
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
    public class K40DeviceService : IK40DeviceInterface
    {
        private readonly ILogger<K40DeviceService> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMemoryCache _cache;

        public K40DeviceService(ILogger<K40DeviceService> logger,
                                IHttpContextAccessor httpContextAccessor,
                                IMemoryCache cache)
        {
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            _cache = cache;
        }

        public async Task<string> HandleCDataGetAsync(IQueryCollection query)
        {
            try
            {
                var sn = query["SN"].ToString();
                var table = query["table"].ToString();
                var options = query["options"].ToString();
                var pushver = query["pushver"].ToString();

                var httpContext = _httpContextAccessor.HttpContext;

                //var ip = httpContext?.Connection?.RemoteIpAddress?.ToString();
                var ip = httpContext?.Request?.Headers["X-Forwarded-For"].FirstOrDefault()
                            ?? httpContext?.Connection?.RemoteIpAddress?.ToString();

                _logger.LogInformation(
                    "K40 GET Request => SN: {SN}, table: {table}, options: {options}, pushver: {pushver}, IP: {IP}",
                    sn, table, options, pushver, ip);

                if (string.IsNullOrWhiteSpace(sn))
                {
                    _logger.LogWarning("Device SN missing in request");
                    return "ERROR";
                }

                // STEP 1: Check if device exists
                var device = await GetBySNAsync(sn);

                if (device == null)
                {
                    // REGISTER DEVICE
                    await RegisterAsync(new Device
                    {
                        SN = sn,
                        FirstSeenAt = DateTime.UtcNow,
                        LastSeenAt = DateTime.UtcNow,
                        IpAddress = ip
                    });

                    _logger.LogInformation("New device registered => SN: {SN}", sn);
                }
                else
                {
                    // UPDATE LAST SEEN
                    device.LastSeenAt = DateTime.UtcNow;
                    device.IpAddress = ip;

                    await UpdateLastSeenAsync(device);

                    _logger.LogInformation("Device heartbeat updated => SN: {SN}", sn);
                }

                /*
                 K40 behavior notes:
                 - Returning "OK" tells device server is alive
                 - You can later extend this to return commands
                */

                return "OK";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "K40 GET /iclock/cdata failed");
                return "ERROR";
            }
        }

        private async Task<Device?> GetBySNAsync(string sn)
        {
            var sql = "SELECT TOP 1 * FROM Devices WHERE SN = @sn";
            return await DBHelper.QueryFirstOrDefaultAsync<Device>(sql, new { sn });
        }

        private async Task RegisterAsync(Device device)
        {
            var sql = @"
                INSERT INTO Devices (SN, FirstSeenAt, LastSeenAt, IpAddress)
                VALUES (@SN, @FirstSeenAt, @LastSeenAt, @IpAddress)";

            await DBHelper.ExecuteAsync(sql, device);
        }

        private async Task UpdateLastSeenAsync(Device device)
        {
            var sql = @"
                UPDATE Devices
                SET LastSeenAt = @LastSeenAt,
                    IpAddress = @IpAddress
                WHERE SN = @SN";

            await DBHelper.ExecuteAsync(sql, device);
        }


        public async Task<string> HandleCDataPostAsync(IQueryCollection query, string body)
        {
            try
            {
                var sn = query["SN"].ToString();
                var table = query["table"].ToString();

                _logger.LogInformation(
                    "K40 POST Request => SN: {SN}, table: {table}",
                    sn,
                    table);

                _logger.LogInformation(
                    "Payload: {Payload}",
                    body);

                /*
                 Common POST tables:

                 ATTLOG     -> attendance logs
                 OPERLOG    -> operation logs
                 USERINFO   -> user info
                 BIOPHOTO   -> biometric/photo data
                 templatev10/templatev11 -> fingerprint templates
                */

                switch (table?.ToUpper())
                {
                    case "ATTLOG":

                        await HandleAttendanceLogsAsync(
                            sn,
                            body);

                        break;

                    case "OPERLOG":

                        await HandleOperationLogsAsync(
                            sn,
                            body);

                        break;

                    case "USERINFO":

                        await HandleUserInfoAsync(
                            sn,
                            body);

                        break;

                    default:

                        _logger.LogWarning(
                            "Unhandled table type: {Table}",
                            table);

                        break;
                }

                return "OK";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "POST /iclock/cdata failed");

                return "ERROR";
            }
        }

        // =========================
        // PRIVATE METHODS
        // =========================
        private async Task HandleAttendanceLogsAsync(string sn, string body)
        {
            var lines = SplitDeviceLines(body);

            foreach (var line in lines)
            {
                try
                {
                    var parts = line.Split('\t');

                    if (parts.Length < 2)
                    {
                        _logger.LogWarning("Invalid ATTLOG row: {Line}", line);
                        continue;
                    }

                    var pin = parts[0];
                    var timestamp = DateTime.Parse(parts[1]);

                    var status = parts.Length > 2 ? parts[2] : "0";
                    var verify = parts.Length > 3 ? parts[3] : "0";
                    var workCode = parts.Length > 4 ? parts[4] : "0";

                    _logger.LogInformation(
                        "ATTLOG => SN:{SN}, PIN:{PIN}, Time:{Time}, Status:{Status}",
                        sn, pin, timestamp, status);

                    // TODO: Save to DB
                    await SaveAttendanceAsync(sn, pin, timestamp, status, verify, workCode);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error parsing ATTLOG line: {Line}", line);
                }
            }
        }

        private async Task HandleOperationLogsAsync(string sn, string body)
        {
            var lines = SplitDeviceLines(body);

            foreach (var line in lines)
            {
                try
                {
                    _logger.LogInformation(
                        "OPERLOG => SN:{SN}, Data:{Line}",
                        sn, line);

                    await SaveOperationLogAsync(sn, line);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error parsing OPERLOG line: {Line}", line);
                }
            }
        }

        private async Task HandleUserInfoAsync(string sn, string body)
        {
            var lines = SplitDeviceLines(body);

            foreach (var line in lines)
            {
                try
                {
                    var parts = line.Split('\t');

                    if (parts.Length < 2)
                    {
                        _logger.LogWarning("Invalid USERINFO row: {Line}", line);
                        continue;
                    }

                    var pin = parts[0];
                    var name = parts.Length > 1 ? parts[1] : "";
                    var password = parts.Length > 2 ? parts[2] : "";
                    var privilege = parts.Length > 3 ? parts[3] : "0";
                    var cardNo = parts.Length > 4 ? parts[4] : "";

                    _logger.LogInformation(
                        "USERINFO => SN:{SN}, PIN:{PIN}, Name:{Name}",
                        sn, pin, name);

                    // TODO: Save/Update user in DB
                    await SaveOrUpdateUserAsync(sn, pin, name, password, privilege, cardNo);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error parsing USERINFO line: {Line}", line);
                }
            }
        }

        private List<string> SplitDeviceLines(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return new List<string>();

            return body
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();
        }

        private Task SaveAttendanceAsync(string sn, string pin, DateTime time, string status, string verify, string workCode)
        {
            // Insert into Attendance table
            return Task.CompletedTask;
        }

        private Task SaveOrUpdateUserAsync(string sn, string pin, string name, string password, string privilege, string cardNo)
        {
            // Upsert into UserInfo table
            return Task.CompletedTask;
        }

        private Task SaveOperationLogAsync(string sn, string data)
        {
            return Task.CompletedTask;
        }
    }
}
