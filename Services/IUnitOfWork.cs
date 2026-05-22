using Services.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services
{
    public interface IUnitOfWork
    {
        IK40DeviceInterface k40Device { get; }
        IK40CommandInterface k40Command { get; }
        IK40CommandResultInterface k40CommandResult { get; }
        IK40CommandRepository k40CommandRepository { get; }
    }
}
