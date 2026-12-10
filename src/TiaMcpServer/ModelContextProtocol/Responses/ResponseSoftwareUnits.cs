using System.Collections.Generic;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public class ResponseSoftwareUnits : ResponseMessage
    {
        public IEnumerable<SoftwareUnitInfo>? Items { get; set; }
    }
}
