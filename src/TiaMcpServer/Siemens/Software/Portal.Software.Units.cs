using Microsoft.Extensions.Logging;
using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.Units;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        // Software units (TIA Portal V20 and newer).
        //
        // Callers: the group resolvers of Portal.Blocks.cs and Portal.Types.cs (GetPlcBlockGroupByPath,
        // GetPlcTypeGroupByPath), GetBlockPath and GetTypePath. Affected API: none new; the paths
        // the existing tools take and return may now start with 'Software units/<unit>/'.
        // Reads/writes no data files.
        //
        // A software unit owns its own block, type, tag table and external source groups. They are
        // reached through the PlcUnitProvider service of the PlcSoftware, not through a property of
        // it, and are addressed here with a leading 'Software units/<unit>' path segment. A path
        // without that segment means the PLC software level, so every existing path keeps working.

        #region software units

        /// <summary>
        /// The first path segment of everything that lives in a software unit. A fixed English name
        /// on purpose: the localized system folder names of TIA Portal would make a path or an
        /// export tree written on one installation unreadable on another.
        /// </summary>
        public const string UnitFolderName = "Software units";

        /// <summary>
        /// Splits 'Software units/&lt;unit&gt;/&lt;rest&gt;' into the unit name and the rest. False when the
        /// path does not start with the unit folder. A path that has the folder but no unit name
        /// yields true with an empty <paramref name="unitName"/>, which names no unit.
        /// </summary>
        public static bool TrySplitUnitPath(string? path, out string unitName, out string rest)
        {
            unitName = string.Empty;
            rest = string.Empty;

            var segments = NormalizeGroupPath(path).Split(new[] { '/' }, 3, StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0 || !segments[0].Equals(UnitFolderName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            unitName = segments.Length > 1 ? segments[1] : string.Empty;
            rest = segments.Length > 2 ? segments[2] : string.Empty;

            return true;
        }

        /// <summary>'Software units/&lt;unit&gt;', the path prefix of everything in <paramref name="unitName"/>.</summary>
        public static string UnitPathPrefix(string unitName)
        {
            return UnitFolderName + "/" + unitName;
        }

        /// <summary>
        /// The software units and safety units of one PLC software, units first. Empty when the PLC
        /// has no unit provider; a provider that cannot be read throws, so that a failed read does
        /// not look like 'no units'.
        /// </summary>
        private static IReadOnlyList<PlcUnitBase> GetUnits(PlcSoftware software)
        {
            var group = software.GetService<PlcUnitProvider>()?.UnitGroup;

            if (group == null)
            {
                return Array.Empty<PlcUnitBase>();
            }

            var units = new List<PlcUnitBase>();

            units.AddRange(group.Units);

            var safetyUnits = group.SafetyUnits;

            if (safetyUnits != null)
            {
                units.AddRange(safetyUnits);
            }

            return units;
        }

        /// <summary>
        /// Says where a path points: IsUnit is true when it starts with the unit folder; Unit is
        /// then the named unit, or null when there is none of that name. Remainder is the normalized
        /// path below the unit (or the whole path for the PLC software level).
        /// </summary>
        private static (bool IsUnit, PlcUnitBase? Unit, string Remainder) SplitUnitScope(PlcSoftware software, string? path)
        {
            if (!TrySplitUnitPath(path, out var unitName, out var rest))
            {
                return (false, null, NormalizeGroupPath(path));
            }

            var unit = unitName.Length == 0
                ? null
                : GetUnits(software).FirstOrDefault(u => u.Name.Equals(unitName, StringComparison.OrdinalIgnoreCase));

            return (true, unit, rest);
        }

        /// <summary>The block group a group path starts in, and the path below it; Root is null for an unknown unit.</summary>
        private static (PlcBlockGroup? Root, string Remainder) ResolveBlockRoot(PlcSoftware software, string? path)
        {
            var scope = SplitUnitScope(software, path);

            return (scope.IsUnit ? (PlcBlockGroup?)scope.Unit?.BlockGroup : software.BlockGroup, scope.Remainder);
        }

        /// <summary>The type group a group path starts in, and the path below it; Root is null for an unknown unit.</summary>
        private static (PlcTypeGroup? Root, string Remainder) ResolveTypeRoot(PlcSoftware software, string? path)
        {
            var scope = SplitUnitScope(software, path);

            return (scope.IsUnit ? (PlcTypeGroup?)scope.Unit?.TypeGroup : software.TypeGroup, scope.Remainder);
        }

        /// <summary>
        /// 'Software units/&lt;unit&gt;' when the group lies in a software unit, otherwise empty.
        /// Walks up to the system group, whose parent is the unit.
        /// </summary>
        private static string UnitPrefixOf<T>(T? group, Func<T, T?> parent, Func<T, bool> isSystemRoot)
            where T : class
        {
            var unit = UnitOf(group, parent, isSystemRoot);

            return unit == null ? string.Empty : UnitPathPrefix(unit.Name);
        }

        /// <summary>The software unit a group lies in, or null for the PLC software level.</summary>
        private static PlcUnitBase? UnitOf<T>(T? group, Func<T, T?> parent, Func<T, bool> isSystemRoot)
            where T : class
        {
            var current = group;

            while (current != null)
            {
                if (isSystemRoot(current))
                {
                    return (current as IEngineeringObject)?.Parent as PlcUnitBase;
                }

                try
                {
                    current = parent(current);
                }
                catch (Exception)
                {
                    break;
                }
            }

            return null;
        }

        /// <summary>The software unit a block lies in, or null for the PLC software level.</summary>
        private static PlcUnitBase? UnitOfBlock(PlcBlock block)
        {
            return block.Parent is PlcBlockGroup group
                ? UnitOf<PlcBlockGroup>(group, g => g.Parent as PlcBlockGroup, g => g is PlcBlockSystemGroup)
                : null;
        }

        /// <summary>The software unit a PLC data type lies in, or null for the PLC software level.</summary>
        private static PlcUnitBase? UnitOfType(PlcType type)
        {
            return type.Parent is PlcTypeGroup group
                ? UnitOf<PlcTypeGroup>(group, g => g.Parent as PlcTypeGroup, g => g is PlcTypeSystemGroup)
                : null;
        }

        /// <summary>
        /// The export folder of a unit, '&lt;exportPath&gt;/Software units/&lt;unit&gt;', or
        /// <paramref name="exportPath"/> itself for the PLC software level. The unit name goes
        /// through FileNames.Safe, because TIA Portal allows names a folder cannot have.
        /// </summary>
        private static string UnitExportDirectory(PlcUnitBase? unit, string exportPath)
        {
            return unit == null
                ? exportPath
                : System.IO.Path.Combine(exportPath, UnitFolderName, FileNames.Safe(unit.Name));
        }

        /// <summary>
        /// The software units whose program is exported and imported with the PLC program: every
        /// unit except safety units, which TIA Portal generates itself and which Openness only
        /// lets a program read or update.
        /// </summary>
        private static IReadOnlyList<PlcUnitBase> GetProgramUnits(PlcSoftware software)
        {
            return GetUnits(software).Where(u => u is not PlcSafetyUnit).ToList();
        }

        /// <summary>
        /// Says in Skipped which safety units the PLC program export left out, so they do not just
        /// go missing from the tree. A unit list that cannot be read is logged, not fatal: the
        /// export itself has already succeeded.
        /// </summary>
        private void NoteSafetyUnits(GeneratedSourcesResult result, string softwarePath)
        {
            try
            {
                foreach (var unit in GetUnits(GetPlcSoftwareOrThrow(softwarePath)).OfType<PlcSafetyUnit>())
                {
                    result.Skipped.Add($"safety unit {unit.Name}: safety units are generated by TIA Portal and are not part of the PLC program export");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Could not list the safety units of '{Software}'", softwarePath);
            }
        }

        /// <summary>
        /// The names of the software units that the given group paths point into but the PLC
        /// software does not have yet. A name that belongs to a safety unit throws: those cannot
        /// be created or replaced from a tree.
        /// </summary>
        private static List<string> MissingUnits(PlcSoftware software, IEnumerable<string> groupPaths)
        {
            var wanted = groupPaths
                .Select(p => TrySplitUnitPath(p, out var unitName, out _) ? unitName : string.Empty)
                .Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (wanted.Count == 0)
            {
                return wanted;
            }

            var units = GetUnits(software);
            var missing = new List<string>();

            foreach (var name in wanted)
            {
                var existing = units.FirstOrDefault(u => u.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

                if (existing is PlcSafetyUnit)
                {
                    throw new PortalException(PortalErrorCode.InvalidParams,
                        $"'{name}' is a safety unit. Safety units are generated by TIA Portal; their files cannot be imported.");
                }

                if (existing == null)
                {
                    missing.Add(name);
                }
            }

            return missing;
        }

        /// <summary>Creates the named software units, which the import tree needs and the project lacks.</summary>
        private void CreateUnits(PlcSoftware software, IReadOnlyCollection<string> names)
        {
            if (names.Count == 0)
            {
                return;
            }

            var units = software.GetService<PlcUnitProvider>()?.UnitGroup?.Units
                ?? throw new PortalException(PortalErrorCode.NotSupported,
                    "This PLC software offers no software units, so the unit folders of the import tree cannot be imported.");

            foreach (var name in names)
            {
                EnsureValidName(name);

                units.Create(name);

                _logger?.LogInformation("Created software unit '{Unit}' for the import", name);
            }
        }

        /// <summary>True when the path points into a software unit that the PLC software does not have.</summary>
        private bool UnitIsMissing(string softwarePath, string groupPath)
        {
            return TrySplitUnitPath(groupPath, out _, out _)
                && MissingUnits(GetPlcSoftwareOrThrow(softwarePath), new[] { groupPath }).Count > 0;
        }

        /// <summary>Joins path parts with '/', leaving out empty ones.</summary>
        private static string JoinPath(params string[] parts)
        {
            return string.Join("/", parts.Where(p => p.Length > 0));
        }

        #endregion

        #region export units

        /// <summary>
        /// Writes the blocks and PLC data types of the software units whose name matches
        /// <paramref name="regexName"/> (empty: every unit) into the same tree and formats as
        /// <see cref="ExportPlcProgram"/>, below '&lt;exportPath&gt;/&lt;softwarePath&gt;/Software units/&lt;unit&gt;/'.
        /// The PLC software level and the tag tables are not part of it. Safety units are named in
        /// Skipped.
        /// </summary>
        /// <param name="regexName">Matches unit names, not object names.</param>
        public GeneratedSourcesResult ExportPlcSoftwareUnits(string softwarePath, string exportPath, string regexName = "")
        {
            var result = ExportProgramObjects(
                nameof(ExportPlcSoftwareUnits), softwarePath, exportPath, string.Empty,
                () => BlocksOfUnits(SelectUnitsByName(softwarePath, regexName)),
                () => TypesOfUnits(SelectUnitsByName(softwarePath, regexName)));

            NoteSafetyUnits(result, softwarePath);

            return result;
        }

        /// <summary>
        /// Like <see cref="ExportPlcSoftwareUnits"/>, for exactly one software unit.
        /// </summary>
        /// <param name="unitName">Name of the unit, as 'GetSoftwareUnits' lists it.</param>
        public GeneratedSourcesResult ExportPlcSoftwareUnit(string softwarePath, string exportPath, string unitName)
        {
            return ExportProgramObjects(
                nameof(ExportPlcSoftwareUnit), softwarePath, exportPath, string.Empty,
                () => BlocksOfUnits(new[] { SelectUnit(softwarePath, unitName) }),
                () => TypesOfUnits(new[] { SelectUnit(softwarePath, unitName) }));
        }

        private IReadOnlyList<PlcUnitBase> SelectUnitsByName(string softwarePath, string regexName)
        {
            RequireValidRegex(regexName);

            return GetProgramUnits(GetPlcSoftwareOrThrow(softwarePath))
                .Where(u => string.IsNullOrEmpty(regexName) || MatchesRegex(u.Name, regexName))
                .ToList();
        }

        private PlcUnitBase SelectUnit(string softwarePath, string unitName)
        {
            if (string.IsNullOrWhiteSpace(unitName))
            {
                throw new PortalException(PortalErrorCode.InvalidParams, "The software unit name is empty. Use 'GetSoftwareUnits' to list the units.");
            }

            var unit = GetUnits(GetPlcSoftwareOrThrow(softwarePath))
                .FirstOrDefault(u => u.Name.Equals(unitName, StringComparison.OrdinalIgnoreCase))
                ?? throw new PortalException(PortalErrorCode.NotFound,
                    $"Software unit '{unitName}' not found in '{softwarePath}'. Use 'GetSoftwareUnits' to list the available units.");

            return unit is PlcSafetyUnit
                ? throw new PortalException(PortalErrorCode.NotSupported,
                    $"'{unitName}' is a safety unit. Safety units are generated by TIA Portal and are not part of the PLC program export.")
                : unit;
        }

        private List<PlcBlock> BlocksOfUnits(IEnumerable<PlcUnitBase> units)
        {
            var blocks = new List<PlcBlock>();

            foreach (var unit in units)
            {
                if (unit.BlockGroup != null)
                {
                    GetBlocksRecursive(unit.BlockGroup, blocks);
                }
            }

            return blocks;
        }

        private List<PlcType> TypesOfUnits(IEnumerable<PlcUnitBase> units)
        {
            var types = new List<PlcType>();

            foreach (var unit in units)
            {
                if (unit.TypeGroup != null)
                {
                    GetTypesRecursive(unit.TypeGroup, types);
                }
            }

            return types;
        }

        #endregion

        #region describe units

        /// <summary>
        /// Describes the software units of one PLC software, or only the one named
        /// <paramref name="unitName"/> (empty: all). Counts are always filled; the object names
        /// only with <paramref name="includeContent"/>, the relations only with
        /// <paramref name="includeRelations"/>.
        /// </summary>
        public IReadOnlyList<SoftwareUnitInfo> GetSoftwareUnitInfos(
            string softwarePath, string unitName = "", bool includeContent = false, bool includeRelations = false)
        {
            _logger?.LogInformation("Getting software units of {SoftwarePath}", softwarePath);

            return GetUnits(GetPlcSoftwareOrThrow(softwarePath))
                .Where(u => unitName.Length == 0 || u.Name.Equals(unitName, StringComparison.OrdinalIgnoreCase))
                .Select(u => DescribeUnit(u, includeContent, includeRelations))
                .ToList();
        }

        private SoftwareUnitInfo DescribeUnit(PlcUnitBase unit, bool includeContent, bool includeRelations)
        {
            var blocks = new List<PlcBlock>();
            var types = new List<PlcType>();
            var tagTables = new List<PlcTagTable>();

            if (unit.BlockGroup != null)
            {
                GetBlocksRecursive(unit.BlockGroup, blocks);
            }

            if (unit.TypeGroup != null)
            {
                GetTypesRecursive(unit.TypeGroup, types);
            }

            if (unit.TagTableGroup != null)
            {
                WalkRecursive<PlcTagTableGroup, PlcTagTable>(
                    unit.TagTableGroup, tagTables, g => g.TagTables, g => g.Groups, t => t.Name);
            }

            return new SoftwareUnitInfo
            {
                Name = unit.Name,
                Kind = unit is PlcSafetyUnit ? "safety unit" : "unit",
                NamespacePreset = unit.NamespacePreset,
                Comment = Text(unit.Comment),
                Author = unit.Author,
                BlockCount = blocks.Count,
                TypeCount = types.Count,
                TagTableCount = tagTables.Count,
                Blocks = includeContent ? blocks.Select(GetBlockPath).ToList() : new List<string>(),
                Types = includeContent ? types.Select(GetTypePath).ToList() : new List<string>(),
                TagTables = includeContent ? tagTables.Select(t => GetTagTablePath(t)).ToList() : new List<string>(),
                Relations = includeRelations ? DescribeRelations(unit) : new List<SoftwareUnitRelationInfo>()
            };
        }

        private static List<SoftwareUnitRelationInfo> DescribeRelations(PlcUnitBase unit)
        {
            return unit.Relations
                .Select(r => new SoftwareUnitRelationInfo
                {
                    RelatedObject = r.RelatedObject ?? string.Empty,
                    RelationType = r.RelationType.ToString()
                })
                .ToList();
        }

        #endregion
    }

    /// <summary>One software unit (or safety unit) of a PLC software.</summary>
    public class SoftwareUnitInfo
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>'unit' or 'safety unit'.</summary>
        public string Kind { get; set; } = "unit";

        public string? NamespacePreset { get; set; }

        public string? Comment { get; set; }

        public string? Author { get; set; }

        public int BlockCount { get; set; }

        public int TypeCount { get; set; }

        public int TagTableCount { get; set; }

        /// <summary>Paths of the unit's blocks, usable as blockPath; empty unless the content was asked for.</summary>
        public List<string> Blocks { get; set; } = new List<string>();

        /// <summary>Paths of the unit's PLC data types, usable as typePath; empty unless the content was asked for.</summary>
        public List<string> Types { get; set; } = new List<string>();

        /// <summary>Paths of the unit's tag tables, usable as tagTablePath; empty unless the content was asked for.</summary>
        public List<string> TagTables { get; set; } = new List<string>();

        /// <summary>The relations to other units or objects; empty unless they were asked for.</summary>
        public List<SoftwareUnitRelationInfo> Relations { get; set; } = new List<SoftwareUnitRelationInfo>();
    }

    /// <summary>A relation of one software unit to another unit or object.</summary>
    public class SoftwareUnitRelationInfo
    {
        public string RelatedObject { get; set; } = string.Empty;

        /// <summary>'SoftwareUnit', 'NonUnitDB' or 'TODB'.</summary>
        public string RelationType { get; set; } = string.Empty;
    }
}
