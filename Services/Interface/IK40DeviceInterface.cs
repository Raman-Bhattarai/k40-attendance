using Microsoft.AspNetCore.Http;

namespace Services.Interface
{
    public interface IK40DeviceInterface
    {
        Task<string> HandleCDataGetAsync(IQueryCollection query);
        Task<string> HandleCDataPostAsync(IQueryCollection query, string body);
    }
}
