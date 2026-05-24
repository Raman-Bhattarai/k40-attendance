using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Interface
{
    public interface IK40CommandRepository
    {
        Task RegisterDeviceIfNotExistsAsync(string sn);
        Task UpdateDeviceLastSeenAsync(string sn);
        Task<bool> UpdateCommandResultAsync(
            string sn,
            string commandId,
            bool isSuccess,
            string? result,
            string? commandText,
            string rawResponse);

        Task InsertCommandLogAsync(
            string sn,
            string commandId,
            string? commandText,
            string? result,
            bool isSuccess,
            string rawResponse);
    }
}
