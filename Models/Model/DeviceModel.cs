using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Models.Model
{
    public class Device
    {
        public string SN { get; set; }
        public string IpAddress { get; set; }
        public DateTime FirstSeenAt { get; set; }
        public DateTime LastSeenAt { get; set; }
    }
    public class CommandResultDto
    {
        public string? CommandId { get; set; }
        public string? Result { get; set; }
        public string? CommandText { get; set; }
        public string? RawLine { get; set; }
    }
}
