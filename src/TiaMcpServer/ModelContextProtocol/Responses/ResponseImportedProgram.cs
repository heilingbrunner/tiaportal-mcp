using System.Collections.Generic;

namespace TiaMcpServer.ModelContextProtocol
{
    public class ResponseImportedProgram : ResponseMessage
    {
        public string? Directory { get; set; }

        /// <summary>True when nothing was imported; 'Planned' says what a real run would do.</summary>
        public bool? DryRun { get; set; }

        /// <summary>Dry run only: the affected files as a markdown table (columns Git, Type, File); show it to the user unchanged.</summary>
        public string? Table { get; set; }

        /// <summary>Dry run only: each file that would be imported and whether it creates or overwrites its object.</summary>
        public IEnumerable<ResponsePlannedProgramItem>? Planned { get; set; }

        /// <summary>ImportPlcProgramChanges only: files git reports as deleted; they cannot be imported.</summary>
        public IEnumerable<string>? Deleted { get; set; }

        /// <summary>ImportPlcProgramChanges only: how many files git reports as changed below the folder.</summary>
        public int? Changed { get; set; }

        /// <summary>Objects imported per area (blocks, types) and per format (source, xml).</summary>
        public IDictionary<string, int>? Written { get; set; }

        public IEnumerable<ResponseImportedProgramItem>? Items { get; set; }

        /// <summary>Files that never imported, with the error of the last attempt.</summary>
        public IEnumerable<string>? Failures { get; set; }

        /// <summary>Files that look like part of the tree but are not imported, with the reason.</summary>
        public IEnumerable<string>? Ignored { get; set; }

        /// <summary>Software units of the folder that the project does not have yet: a real import creates them, a dry run only lists them.</summary>
        public IEnumerable<string>? NewUnits { get; set; }

        /// <summary>How many passes over the pending files were made; more than 1 means some objects waited for others.</summary>
        public int? Rounds { get; set; }

        /// <summary>The complete result as markdown tables (counts, every failed, ignored and deleted file); show it to the user unchanged.</summary>
        public string? Report { get; set; }
    }
}
