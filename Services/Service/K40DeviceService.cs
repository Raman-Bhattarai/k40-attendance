using Helper.DBHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
        private readonly IK40CommandInterface _commandService;
        private readonly IMemoryCache _cache;

        public K40DeviceService(ILogger<K40DeviceService> logger,
                                IHttpContextAccessor httpContextAccessor,
                                IK40CommandInterface commandService,
                                IMemoryCache cache)
        {
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            _commandService = commandService;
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
                var language = query["language"].ToString();

                var ip = GetClientIp();

                // =========================
                // FULL DEVICE DEBUG LOG (KEEP THIS)
                // =========================
                _logger.LogInformation(
                    "K40 GET Request => SN:{SN}, table:{Table}, options:{Options}, pushver:{Pushver}, IP:{IP}",
                    sn, table, options, pushver, ip);


                if (string.IsNullOrWhiteSpace(sn))
                {
                    _logger.LogWarning("Device SN missing in request");
                    return "ERROR";
                }

                // =========================
                // DEVICE CACHE KEY
                // =========================
                var cacheKey = $"device_{sn}";

                Device device;

                if (!_cache.TryGetValue(cacheKey, out device))
                {
                    // =========================
                    // UPSERT SAFE DEVICE LOAD
                    // =========================
                    device = await GetBySNAsync(sn);

                    if (device == null)
                    {
                        device = new Device
                        {
                            SN = sn,
                            FirstSeenAt = DateTime.UtcNow,
                            LastSeenAt = DateTime.UtcNow,
                            IpAddress = ip
                        };

                        await _commandService.UpsertDeviceAsync(device.SN, device.IpAddress, pushver, options, language);

                        _logger.LogInformation("New device registered => SN:{SN}", sn);
                    }

                    // store in cache (fast next request)
                    _cache.Set(cacheKey, device, TimeSpan.FromMinutes(10));
                }

                // =========================
                // HEARTBEAT UPDATE (ALWAYS UPDATE DB)
                // =========================
                device.LastSeenAt = DateTime.UtcNow;
                device.IpAddress = ip;

                await _commandService.UpdateDeviceHeartbeatAsync(device.SN, device.IpAddress);

                // optionally refresh cache after update
                _cache.Set(cacheKey, device, TimeSpan.FromMinutes(10));

                if (!string.IsNullOrEmpty(options))
                {
                    return BuildDeviceOptions(sn);
                }

                return "OK";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "K40 GET /iclock/cdata failed");
                return "ERROR";
            }
        }

        public async Task<string> HandleCDataPostAsync(IQueryCollection query, string body)
        {
            try
            {
                var sn = query["SN"].ToString();
                var table = query["table"].ToString()?.ToUpper();
                var options = query["options"].ToString();
                var pushver = query["pushver"].ToString();
                var language = query["language"].ToString();

                var ip = GetClientIp();

                // =========================
                // VALIDATION
                // =========================
                if (string.IsNullOrWhiteSpace(sn))
                {
                    _logger.LogWarning("POST /iclock/cdata missing SN");
                    return "ERROR";
                }

                // =========================
                // FULL DEBUG LOGGING
                // =========================
                _logger.LogInformation(
                    "K40 POST Request => SN:{SN}, Table:{Table}, IP:{IP}",
                    sn,
                    table,
                    ip);

                // Optional:
                // Avoid logging huge biometric/template payloads
                if (table != "BIOPHOTO" &&
                    table != "TEMPLATEV10" &&
                    table != "TEMPLATEV11")
                {
                    _logger.LogInformation(
                        "K40 Payload => SN:{SN}, Payload:{Payload}",
                        sn,
                        body);
                }

                // =========================
                // ENSURE DEVICE EXISTS
                // (MULTI-DEVICE SAFE)
                // =========================
                var device = await GetOrRegisterDeviceAsync(sn, ip, pushver, options, language);

                // =========================
                // UPDATE HEARTBEAT
                // =========================
                device.LastSeenAt = DateTime.UtcNow;
                device.IpAddress = ip;

                await _commandService.UpdateDeviceHeartbeatAsync(device.SN, device.IpAddress);

                // =========================
                // SPLIT DEVICE LINES ONCE
                // =========================
                var lines = SplitDeviceLines(body);

                /*
                 Common POST tables:

                 ATTLOG         -> attendance logs
                 OPERLOG        -> operation logs
                 USERINFO       -> user information
                 BIOPHOTO       -> user photo
                 templatev10    -> fingerprint template
                 templatev11    -> fingerprint template
                */

                switch (table)
                {
                    case "ATTLOG":

                        await HandleAttendanceLogsAsync(
                            sn,
                            lines);

                        break;

                    case "OPERLOG":

                        await HandleOperationLogsAsync(
                            sn,
                            lines);

                        break;

                    case "USERINFO":

                        await HandleUserInfoAsync(
                            sn,
                            lines);

                        break;

                    case "BIOPHOTO":
                        break;

                    case "TEMPLATEV10":
                    case "TEMPLATEV11":
                        break;

                    default:

                        _logger.LogWarning(
                            "Unhandled POST table => SN:{SN}, Table:{Table}",
                            sn,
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
        private string BuildDeviceOptions(string sn)
        {
            return $@"GET OPTION FROM: {sn}
                ATTLOGStamp=0
                OPERLOGStamp=0
                ATTPHOTOStamp=0
                USERLOGStamp=0
                ErrorDelay=30
                Delay=10
                TransTimes=00:00;00:00
                TransInterval=5
                TransFlag=TransData AttLog OpLog EnrollUser ChgUser
                Realtime=1
                Encrypt=None";
                }

        private string GetClientIp()
        {
            var httpContext = _httpContextAccessor.HttpContext;

            return httpContext?.Request?.Headers["X-Forwarded-For"].FirstOrDefault()
                   ?? httpContext?.Connection?.RemoteIpAddress?.ToString()
                   ?? "UNKNOWN";
        }
        private async Task<Device?> GetBySNAsync(string sn)
        {
            var sql = "SELECT TOP 1 * FROM Devices WHERE SN = @sn";
            return await DBHelper.QueryFirstOrDefaultAsync<Device>(sql, new { sn });
        }

        // =========================
        // ATTENDANCE LOGS
        // =========================
        private async Task HandleAttendanceLogsAsync(
            string sn,
            List<string> lines)
        {
            if (lines == null || lines.Count == 0)
                return;

            foreach (var line in lines)
            {
                try
                {
                    var parts = line.Split('\t');

                    if (parts.Length < 2)
                    {
                        _logger.LogWarning(
                            "Invalid ATTLOG row => SN:{SN}, Line:{Line}",
                            sn,
                            line);

                        continue;
                    }

                    var pin = parts.ElementAtOrDefault(0)?.Trim();

                    if (string.IsNullOrWhiteSpace(pin))
                    {
                        _logger.LogWarning(
                            "ATTLOG PIN missing => SN:{SN}, Line:{Line}",
                            sn,
                            line);

                        continue;
                    }

                    // safer than DateTime.Parse
                    if (!DateTime.TryParse(
                            parts.ElementAtOrDefault(1),
                            out var timestamp))
                    {
                        _logger.LogWarning(
                            "Invalid ATTLOG timestamp => SN:{SN}, Line:{Line}",
                            sn,
                            line);

                        continue;
                    }

                    var status = parts.ElementAtOrDefault(2) ?? "0";
                    var verify = parts.ElementAtOrDefault(3) ?? "0";
                    var workCode = parts.ElementAtOrDefault(4) ?? "0";

                    _logger.LogInformation(
                        "ATTLOG => SN:{SN}, PIN:{PIN}, Time:{Time}, Status:{Status}, Verify:{Verify}",
                        sn,
                        pin,
                        timestamp,
                        status,
                        verify);

                    // IMPORTANT:
                    // DB should enforce UNIQUE(SN, PIN, PunchTime)
                    // to prevent duplicate attendance insertions

                    await SaveAttendanceAsync(
                        sn,
                        pin,
                        timestamp,
                        status,
                        verify,
                        workCode);

                    await UpdateDailyAttendanceAsync(sn, pin, timestamp);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "ATTLOG parsing failed => SN:{SN}, Line:{Line}",
                        sn,
                        line);
                }
            }
        }

        // =========================
        // OPERATION LOGS
        // =========================
        private async Task HandleOperationLogsAsync(
            string sn,
            List<string> lines)
        {
            if (lines == null || lines.Count == 0)
                return;

            foreach (var line in lines)
            {
                try
                {
                    _logger.LogInformation(
                        "OPERLOG => SN:{SN}, Data:{Data}",
                        sn,
                        line);

                    await SaveOperationLogAsync(
                        sn,
                        line);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "OPERLOG parsing failed => SN:{SN}, Line:{Line}",
                        sn,
                        line);
                }
            }
        }

        // =========================
        // USERINFO
        // =========================
        private async Task HandleUserInfoAsync(
            string sn,
            List<string> lines)
        {
            if (lines == null || lines.Count == 0)
                return;

            foreach (var line in lines)
            {
                try
                {
                    var parts = line.Split('\t');

                    var pin = parts.ElementAtOrDefault(0)?.Trim();

                    if (string.IsNullOrWhiteSpace(pin))
                    {
                        _logger.LogWarning(
                            "USERINFO PIN missing => SN:{SN}, Line:{Line}",
                            sn,
                            line);

                        continue;
                    }

                    var name = parts.ElementAtOrDefault(1)?.Trim() ?? "";
                    var password = parts.ElementAtOrDefault(2)?.Trim() ?? "";
                    var privilege = parts.ElementAtOrDefault(3)?.Trim() ?? "0";
                    var cardNo = parts.ElementAtOrDefault(4)?.Trim() ?? "";

                    _logger.LogInformation(
                        "USERINFO => SN:{SN}, PIN:{PIN}, Name:{Name}, Privilege:{Privilege}",
                        sn,
                        pin,
                        name,
                        privilege);

                    await SaveOrUpdateUserAsync(
                        sn,
                        pin,
                        name,
                        password,
                        privilege,
                        cardNo);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "USERINFO parsing failed => SN:{SN}, Line:{Line}",
                        sn,
                        line);
                }
            }
        }

        // =========================
        // DEVICE LINE SPLITTER
        // =========================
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
                .Distinct()
                .ToList();
        }
        

        // =========================
        // DEVICE CACHE/UPSERT
        // =========================
        private async Task<Device> GetOrRegisterDeviceAsync(
            string sn,
            string ip,
            string pushver,
            string options,
            string language)
        {
            var cacheKey = $"device_{sn}";

            if (_cache.TryGetValue(cacheKey, out Device cached))
                return cached;

            var device = await GetBySNAsync(sn);

            if (device == null)
            {
                device = new Device
                {
                    SN = sn,
                    FirstSeenAt = DateTime.UtcNow,
                    LastSeenAt = DateTime.UtcNow,
                    IpAddress = ip
                };

                await _commandService.UpsertDeviceAsync(device.SN, device.IpAddress, pushver, options, language);

                _logger.LogInformation(
                    "New device registered => SN:{SN}",
                    sn);
            }

            _cache.Set(
                cacheKey,
                device,
                TimeSpan.FromMinutes(10));

            return device;
        }

        // =========================
        // SAVE ATTENDANCE
        // =========================
        private async Task SaveAttendanceAsync(
            string sn,
            string pin,
            DateTime time,
            string status,
            string verify,
            string workCode)
        {
            try
            {
                /*
                 IMPORTANT:
                 Add UNIQUE INDEX in SQL Server:

                 CREATE UNIQUE INDEX IX_Attendance_Dedup
                 ON AttendanceLogs(SN, PIN, PunchTime);

                 This prevents duplicate attendance insertions
                 from device retries/re-pushes.
                */

                var sql = @"
                            IF NOT EXISTS
                            (
                                SELECT 1
                                FROM AttendanceLogs
                                WHERE SN = @SN
                                  AND PIN = @PIN
                                  AND PunchTime = @PunchTime
                            )
                            BEGIN
                                INSERT INTO AttendanceLogs
                                (
                                    SN,
                                    PIN,
                                    PunchTime,
                                    StatusCode,
                                    VerifyMode,
                                    WorkCode,
                                    CreatedAt
                                )
                                VALUES
                                (
                                    @SN,
                                    @PIN,
                                    @PunchTime,
                                    @StatusCode,
                                    @VerifyMode,
                                    @WorkCode,
                                    @CreatedAt
                                )
                            END";

                await DBHelper.ExecuteAsync(sql, new
                {
                    SN = sn,
                    PIN = pin,
                    PunchTime = time,
                    StatusCode = status,
                    VerifyMode = verify,
                    WorkCode = workCode,
                    CreatedAt = DateTime.UtcNow
                });

                _logger.LogInformation(
                    "Attendance saved => SN:{SN}, PIN:{PIN}, Time:{Time}",
                    sn,
                    pin,
                    time);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "SaveAttendanceAsync failed => SN:{SN}, PIN:{PIN}",
                    sn,
                    pin);

                throw;
            }
        }

        private async Task UpdateDailyAttendanceAsync(
            string sn,
            string pin,
            DateTime punchTime)
        {
            var date = punchTime.Date;

            var sql = @"
                        DECLARE @First DATETIME2;
                        DECLARE @Last DATETIME2;
                        DECLARE @Count INT;

                        SELECT 
                            @First = MIN(PunchTime),
                            @Last = MAX(PunchTime),
                            @Count = COUNT(*)
                        FROM AttendanceLogs
                        WHERE SN = @SN
                          AND PIN = @PIN
                          AND CAST(PunchTime AS DATE) = @Date;

                        IF EXISTS (
                            SELECT 1 
                            FROM DailyAttendance
                            WHERE SN = @SN AND PIN = @PIN AND AttendanceDate = @Date
                        )
                        BEGIN
                            UPDATE DailyAttendance
                            SET 
                                FirstCheckIn = @First,
                                LastCheckOut = @Last,
                                TotalPunches = @Count,
                                WorkMinutes = DATEDIFF(MINUTE, @First, @Last),
                                UpdatedAt = GETDATE()
                            WHERE SN = @SN AND PIN = @PIN AND AttendanceDate = @Date;
                        END
                        ELSE
                        BEGIN
                            INSERT INTO DailyAttendance
                            (
                                SN,
                                PIN,
                                AttendanceDate,
                                FirstCheckIn,
                                LastCheckOut,
                                TotalPunches,
                                WorkMinutes,
                                CreatedAt
                            )
                            VALUES
                            (
                                @SN,
                                @PIN,
                                @Date,
                                @First,
                                @Last,
                                @Count,
                                DATEDIFF(MINUTE, @First, @Last),
                                GETDATE()
                            );
                        END";

            await DBHelper.ExecuteAsync(sql, new
            {
                SN = sn,
                PIN = pin,
                Date = date
            });
        }

        // =========================
        // SAVE OR UPDATE USER
        // =========================
        private async Task SaveOrUpdateUserAsync(
            string sn,
            string pin,
            string name,
            string password,
            string privilege,
            string cardNo)
        {
            try
            {
                /*
                 IMPORTANT:
                 Add UNIQUE INDEX:

                 CREATE UNIQUE INDEX IX_DeviceUsers_SN_PIN
                 ON DeviceUsers(SN, PIN);
                */

                var sql = @"
                            IF EXISTS
                            (
                                SELECT 1
                                FROM DeviceUsers
                                WHERE SN = @SN
                                  AND PIN = @PIN
                            )
                            BEGIN
                                UPDATE DeviceUsers
                                SET
                                    UserName = @UserName,
                                    PasswordValue = @PasswordValue,
                                    PrivilegeLevel = @PrivilegeLevel,
                                    CardNumber = @CardNumber,
                                    UpdatedAt = @UpdatedAt
                                WHERE SN = @SN
                                  AND PIN = @PIN
                            END
                            ELSE
                            BEGIN
                                INSERT INTO DeviceUsers
                                (
                                    SN,
                                    PIN,
                                    UserName,
                                    PasswordValue,
                                    PrivilegeLevel,
                                    CardNumber,
                                    CreatedAt,
                                    UpdatedAt
                                )
                                VALUES
                                (
                                    @SN,
                                    @PIN,
                                    @UserName,
                                    @PasswordValue,
                                    @PrivilegeLevel,
                                    @CardNumber,
                                    @CreatedAt,
                                    @UpdatedAt
                                )
                            END";

                await DBHelper.ExecuteAsync(sql, new
                {
                    SN = sn,
                    PIN = pin,
                    UserName = name,
                    PasswordValue = password,
                    PrivilegeLevel = privilege,
                    CardNumber = cardNo,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });

                _logger.LogInformation(
                    "USERINFO saved => SN:{SN}, PIN:{PIN}, Name:{Name}",
                    sn,
                    pin,
                    name);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "SaveOrUpdateUserAsync failed => SN:{SN}, PIN:{PIN}",
                    sn,
                    pin);

                throw;
            }
        }

        // =========================
        // SAVE OPERATION LOG
        // =========================
        private async Task SaveOperationLogAsync(
            string sn,
            string data)
        {
            try
            {
                var sql = @"
                            INSERT INTO OperationLogs
                            (
                                SN,
                                LogData,
                                CreatedAt
                            )
                            VALUES
                            (
                                @SN,
                                @LogData,
                                @CreatedAt
                            )";

                await DBHelper.ExecuteAsync(sql, new
                {
                    SN = sn,
                    LogData = data,
                    CreatedAt = DateTime.UtcNow
                });

                _logger.LogInformation(
                    "OPERLOG saved => SN:{SN}",
                    sn);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "SaveOperationLogAsync failed => SN:{SN}",
                    sn);

                throw;
            }
        }
    }
}
