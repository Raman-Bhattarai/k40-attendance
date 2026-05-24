using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Service;
using System.Web;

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

                if (result == "ERROR")
                {
                    return StatusCode(500, result);
                }

                return Content(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Controller GET /iclock/cdata failed");

                return StatusCode(500, "ERROR");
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

                if (result == "ERROR")
                {
                    return StatusCode(500, result);
                }

                return Content(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Controller POST /iclock/cdata failed");

                return StatusCode(500, "ERROR");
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

                return Content(result, "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Controller GET /iclock/getrequest failed");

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

                return Content(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Controller POST /iclock/devicecmd failed");

                return Content("ERROR");
            }
        }
    }
}
