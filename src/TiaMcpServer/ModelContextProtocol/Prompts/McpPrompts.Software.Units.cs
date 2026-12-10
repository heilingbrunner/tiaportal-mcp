using ModelContextProtocol.Server;
using System.ComponentModel;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpPrompts
    {
        #region Software Unit Templates

        [McpServerPrompt(Name = "GetSoftwareUnits"), Description("List the software units of a PLC software")]
        public static string GetSoftwareUnits(string softwarePath, bool includeContent = false)
        {
            return $@"List the software units and safety units of a PLC software.

Common parameter values:
- softwarePath: defines the path in the project structure to the PLC software
- includeContent: true also lists the paths of every block, PLC data type and tag table in each unit; default false (counts only)

Objects inside a unit are addressed with a path that starts with 'Software units/<unit>/', e.g. 'Software units/Unit1/Group/FB_Motor'.

Use the GetSoftwareUnits tool with these parameters:
- softwarePath: {softwarePath}
- includeContent: {includeContent}";
        }

        [McpServerPrompt(Name = "GetSoftwareUnitInfo"), Description("Show one software unit in detail")]
        public static string GetSoftwareUnitInfo(string softwarePath, string unitName)
        {
            return $@"Get the details of one software unit: namespace, comment, author, its blocks, PLC data types and tag tables, and its relations.

Common parameter values:
- softwarePath: defines the path in the project structure to the PLC software
- unitName: name of the software unit, as listed by GetSoftwareUnits

Use the GetSoftwareUnitInfo tool with these parameters:
- softwarePath: {softwarePath}
- unitName: {unitName}";
        }

        #endregion
    }
}
