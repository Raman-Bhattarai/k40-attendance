using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Interface
{
    public interface IK40CommandInterface
    {
        Task<string> HandleGetRequestAsync(HttpContext httpContext, IQueryCollection query);
        Task UpsertDeviceAsync(
            string sn,
            string? ip,
            string? pushVersion,
            string? options,
            string? language);
        Task UpdateDeviceHeartbeatAsync(string sn, string? ip = null);
    }
}
