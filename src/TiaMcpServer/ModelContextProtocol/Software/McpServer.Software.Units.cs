using ModelContextProtocol;
using ModelContextProtocol.Server;
using System;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Nodes;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        #region software units

        [McpServerTool(Name = "GetSoftwareUnits", Title = "Get software units", ReadOnly = true, OpenWorld = false, UseStructuredContent = true),
         Description("List the software units and safety units of a PLC software with their namespace, comment, author and the number of blocks, PLC data types and tag tables. Objects inside a unit are addressed with a path that starts with 'Software units/<unit>/', e.g. blockPath 'Software units/Unit1/Group/FB_Motor'; ExportPlcProgram and the program import tools include the units")]
        public static ResponseSoftwareUnits GetSoftwareUnits(
            [Description("softwarePath: defines the path in the project structure to the PLC software")] string softwarePath,
            [Description("includeContent: true also lists the paths of every block, PLC data type and tag table in each unit; default false (counts only)")] bool includeContent = false)
        {
            try
            {
                var units = Portal.GetSoftwareUnitInfos(softwarePath, includeContent: includeContent);

                return new ResponseSoftwareUnits
                {
                    Message = units.Count == 0
                        ? $"No software units found in '{softwarePath}'"
                        : $"Found {units.Count} software unit(s) in '{softwarePath}'",
                    Items = units,
                    Meta = new JsonObject
                    {
                        ["timestamp"] = DateTime.Now,
                        ["success"] = true,
                        ["count"] = units.Count
                    }
                };
            }
            catch (Exception ex) when (ex is not McpException)
            {
                throw new McpException($"Unexpected error retrieving software units from '{softwarePath}': {ex.Message}", ex);
            }
        }

        [McpServerTool(Name = "GetSoftwareUnitInfo", Title = "Get software unit info", ReadOnly = true, OpenWorld = false, UseStructuredContent = true),
         Description("Show one software unit in detail: namespace, comment, author, the paths of its blocks, PLC data types and tag tables, and its relations to other units and objects")]
        public static ResponseSoftwareUnits GetSoftwareUnitInfo(
            [Description("softwarePath: defines the path in the project structure to the PLC software")] string softwarePath,
            [Description("unitName: name of the software unit, as listed by GetSoftwareUnits")] string unitName)
        {
            try
            {
                var units = Portal.GetSoftwareUnitInfos(softwarePath, unitName, includeContent: true, includeRelations: true);

                if (units.Count == 0)
                {
                    throw new McpException($"Software unit '{unitName}' not found in '{softwarePath}'. Use 'GetSoftwareUnits' to list the available units");
                }

                return new ResponseSoftwareUnits
                {
                    Message = $"Software unit info retrieved for '{unitName}' in '{softwarePath}'",
                    Items = units,
                    Meta = new JsonObject
                    {
                        ["timestamp"] = DateTime.Now,
                        ["success"] = true
                    }
                };
            }
            catch (Exception ex) when (ex is not McpException)
            {
                throw new McpException($"Unexpected error retrieving software unit '{unitName}' from '{softwarePath}': {ex.Message}", ex);
            }
        }

        #endregion
    }
}
