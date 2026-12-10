using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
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
            var current = group;

            while (current != null)
            {
                if (isSystemRoot(current))
                {
                    return (current as IEngineeringObject)?.Parent is PlcUnitBase unit
                        ? UnitPathPrefix(unit.Name)
                        : string.Empty;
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

            return string.Empty;
        }

        /// <summary>Joins path parts with '/', leaving out empty ones.</summary>
        private static string JoinPath(params string[] parts)
        {
            return string.Join("/", parts.Where(p => p.Length > 0));
        }

        #endregion
    }
}
