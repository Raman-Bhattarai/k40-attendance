using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Service;

namespace attendance.Controllers
{
    [ApiController]
    [Route("iclock")]
    public class IClockController : ControllerBase
    {
        private readonly ILogger<IClockController> _logger;
        private readonly IUnitOfWork _unitOfWork;

        public IClockController(ILogger<IClockController> logger,
                                IUnitOfWork unitOfWork)
        {
            _logger = logger;
            _unitOfWork = unitOfWork;
        }

        [HttpGet("cdata")]
        public async Task<IActionResult> GetCData()
        {
            try {
                var result =
                        await _unitOfWork.k40Device.HandleCDataGetAsync(Request.Query);

                if (string.IsNullOrWhiteSpace(result) || result == "ERROR")
                    return Content("OK", "text/plain");

                var sn = Request.Query["SN"];

                _logger.LogInformation(
                    "GET:  cdata from device {SN}",
                    sn.ToString());

                return Content(result, "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GET /iclock/cdata failed");

                return Content("OK", "text/plain");
            }
        }

        [HttpPost("cdata")]
        public async Task<IActionResult> PostCData()
        {
            try
            {
                using var reader =
                    new StreamReader(Request.Body);

                var body =
                    await reader.ReadToEndAsync();

                var result =
                    await _unitOfWork.k40Device.HandleCDataPostAsync(
                            Request.Query,
                            body);

                if (string.IsNullOrWhiteSpace(result) || result == "ERROR")
                    return Content("OK", "text/plain");

                var sn = Request.Query["SN"];

                _logger.LogInformation(
                    "POST:  cdata from device {SN}",
                    sn.ToString());

                return Content(result, "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "POST /iclock/cdata failed");

                return Content("OK", "text/plain");
            }
        }

        [HttpGet("getrequest")]
        public async Task<IActionResult> GetRequest()
        {
            try
            {
                var result =
                    await _unitOfWork.k40Command.HandleGetRequestAsync(
                        HttpContext,
                        Request.Query);

                var sn = Request.Query["SN"];

                _logger.LogInformation(
                    "GET: getrequest from device {SN}",
                    sn.ToString());

                return Content(result ?? "OK", "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GET /iclock/getrequest failed");

                return Content("OK", "text/plain");
            }
        }

        [HttpPost("devicecmd")]
        public async Task<IActionResult> DeviceCmd()
        {
            try
            {
                using var reader = new StreamReader(Request.Body);
                var body = await reader.ReadToEndAsync();

                var result =
                    await _unitOfWork.k40CommandResult.HandleDeviceCmdAsync(
                            Request.Query,
                            body);

                var sn = Request.Query["SN"];

                _logger.LogInformation(
                    "POST: devicecmd from device {SN}",
                    sn.ToString());

                return Content(result ?? "OK", "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "POST /iclock/devicecmd failed");

                return Content("OK", "text/plain");
            }
        }
    }
}
