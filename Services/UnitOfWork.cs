using Services.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services
{
    public class UnitOfWork : IUnitOfWork
    {
        public IK40DeviceInterface k40Device { get; }
        public IK40CommandInterface k40Command { get; }
        public IK40CommandResultInterface k40CommandResult { get; }
        public IK40CommandRepository k40CommandRepository { get; }

        public UnitOfWork(IK40DeviceInterface _k40Device,
                          IK40CommandInterface _k40Command,
                          IK40CommandResultInterface _k40CommandResult,
                          IK40CommandRepository _k40CommandRepository)
        {
            k40Device = _k40Device;
            k40Command = _k40Command;
            k40CommandResult = _k40CommandResult;
            k40CommandRepository = _k40CommandRepository;
        }
    }
}
