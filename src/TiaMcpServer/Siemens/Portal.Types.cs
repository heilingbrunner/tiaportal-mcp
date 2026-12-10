using Microsoft.Extensions.Logging;
using Siemens.Engineering;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Hmi;
using Siemens.Engineering.HmiUnified;
using Siemens.Engineering.Multiuser;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks.Interface;
using Siemens.Engineering.SW.Types;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        #region types

        public PlcType? GetType(string softwarePath, string typePath)
        {
            _logger?.LogInformation($"Getting type by path: {typePath}");

            if (IsProjectNull())
            {
                return null;
            }

            var softwareContainer = GetSoftwareContainer(softwarePath);
            if (softwareContainer?.Software is PlcSoftware plcSoftware)
            {
                var typeGroup = plcSoftware?.TypeGroup;

                if (typeGroup != null)
                {
                    var path = typePath.Contains("/") ? typePath.Substring(0, typePath.LastIndexOf("/")) : string.Empty;
                    var regexName = typePath.Contains("/") ? typePath.Substring(typePath.LastIndexOf("/") + 1) : typePath;

                    PlcType? type = null;

                    var group = GetPlcTypeGroupByPath(softwarePath, path);
                    if (group is not null)
                    {
                        if (regexName.IndexOfAny(_regexChars) >= 0)
                        {
                            try
                            {
                                var regex = new Regex(regexName, RegexOptions.IgnoreCase);
                                type = group.Types.FirstOrDefault(t => regex.IsMatch(t.Name)) as PlcType;
                            }
                            catch (Exception)
                            {
                                // Invalid regex, return null
                                return null;
                            }
                        }
                        else
                        {
                            type = group.Types.FirstOrDefault(t => t.Name.Equals(regexName, StringComparison.OrdinalIgnoreCase));
                        }

                        return type;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Root-relative path of a PLC data type, the GetBlockPath counterpart.
        /// </summary>
        public string GetTypePath(PlcType type)
        {
            if (type == null)
            {
                return string.Empty;
            }

            if (type.Parent is PlcTypeGroup parentGroup)
            {
                var groupPath = GetPlcTypeGroupPath(parentGroup, includeSystemRoot: false);
                var unitPrefix = UnitPrefixOf<PlcTypeGroup>(parentGroup, g => g.Parent as PlcTypeGroup, g => g is PlcTypeSystemGroup);

                return JoinPath(unitPrefix, groupPath, type.Name);
            }

            return type.Name;
        }

        public List<PlcType> GetTypes(string softwarePath, string regexName = "")
        {
            _logger?.LogInformation("Getting types...");

            if (IsProjectNull())
            {
                return [];
            }

            var list = new List<PlcType>();

            try
            {
                var softwareContainer = GetSoftwareContainer(softwarePath);
                if (softwareContainer?.Software is PlcSoftware plcSoftware)
                {
                    var group = plcSoftware?.TypeGroup;

                    if (group != null)
                    {
                        GetTypesRecursive(group, list, regexName);
                    }

                    // The types of the software units follow; GetTypePath prefixes their paths.
                    foreach (var unit in GetProgramUnits(plcSoftware))
                    {
                        if (unit.TypeGroup != null)
                        {
                            GetTypesRecursive(unit.TypeGroup, list, regexName);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Console.WriteLine($"Error getting user defined types: {ex.Message}");
            }

            return list;
        }

        public PlcType? ExportXmlType(string softwarePath, string typePath, string exportPath, bool keepStructure = false)
        {
            _logger?.LogInformation($"Exporting type by path: {typePath}");

            try
            {
                if (IsProjectNull())
                {
                    throw new PortalException(PortalErrorCode.InvalidState, "No project is open in TIA Portal");
                }

                var type = GetType(softwarePath, typePath);

                if (type == null)
                {
                    throw new PortalException(PortalErrorCode.NotFound, "Type not found");
                }

                // TIA Portal never exports inconsistent types
                if (!type.IsConsistent)
                {
                    throw new PortalException(PortalErrorCode.InvalidState, "Type is inconsistent; TIA Portal does not export inconsistent types.");
                }

                exportPath = ResolveSoftwareRoot(exportPath, softwarePath);

                if (keepStructure)
                {
                    exportPath = Path.Combine(TypeSourceDirectory(type, exportPath, keepStructure: true), $"{FileNames.Safe(type.Name)}.xml");
                }
                else
                {
                    exportPath = Path.Combine(exportPath, $"{FileNames.Safe(type.Name)}.xml");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(exportPath)!);

                if (File.Exists(exportPath))
                {
                    File.Delete(exportPath);
                }

                type.Export(new FileInfo(exportPath), ExportOptions.None);

                return type;
            }
            catch (Exception ex)
            {
                var pex = ex as PortalException ?? new PortalException(PortalErrorCode.ExportFailed, "Export failed", null, ex);

                if (!pex.Data.Contains("softwarePath")) pex.Data["softwarePath"] = softwarePath;
                if (!pex.Data.Contains("typePath")) pex.Data["typePath"] = typePath;
                if (!pex.Data.Contains("exportPath")) pex.Data["exportPath"] = exportPath;

                _logger?.LogError(pex, "ExportXmlType failed for {SoftwarePath} {TypePath} -> {ExportPath}", softwarePath, typePath, exportPath);
                throw pex;
            }
        }

        #endregion

        #region get...by path

        private PlcTypeGroup? GetPlcTypeGroupByPath(string softwarePath, string groupPath)
        {
            if (_project == null)
            {
                return null;
            }

            if (GetSoftwareContainer(softwarePath)?.Software is not PlcSoftware plcSoftware)
            {
                return null;
            }

            // A path may start with 'Software units/<unit>', which switches to that unit's types.
            var (root, rest) = ResolveTypeRoot(plcSoftware, groupPath);

            return root == null
                ? null
                : WalkGroups<PlcTypeGroup>(root, rest, TypeSubgroups, g => g.Name);
        }

        /// <param name="includeSystemRoot">See GetPlcBlockGroupPath.</param>
        private string GetPlcTypeGroupPath(PlcTypeGroup group, bool includeSystemRoot = true)
        {
            return BuildGroupPath<PlcTypeGroup>(
                group,
                g => g.Parent as PlcTypeGroup,
                g => g.Name,
                g => g is PlcTypeSystemGroup,
                includeSystemRoot);
        }

        #endregion

        #region get recursive ...

        private bool GetTypesRecursive(PlcTypeGroup group, List<PlcType> list, string regexName = "")
        {
            var before = list.Count;

            WalkRecursive<PlcTypeGroup, PlcType>(group, list, g => g.Types, TypeSubgroups, t => t.Name, regexName);

            return list.Count > before;
        }

        #endregion

        #region groups

        public PlcTypeUserGroup CreateTypeGroup(string softwarePath, string parentGroupPath, string name)
        {
            return Operation.Run(_logger, nameof(CreateTypeGroup), PortalErrorCode.CreateFailed,
                () =>
                {
                    EnsureValidName(name);

                    var parent = GetPlcTypeGroupByPath(softwarePath, parentGroupPath)
                        ?? throw new PortalException(PortalErrorCode.NotFound,
                            $"Type group not found at '{parentGroupPath}'.");

                    return parent.Groups.Create(name);
                },
                ("softwarePath", softwarePath), ("parentGroupPath", parentGroupPath), ("name", name));
        }

        public bool DeleteTypeGroup(string softwarePath, string groupPath)
        {
            return Operation.Run(_logger, nameof(DeleteTypeGroup), PortalErrorCode.DeleteFailed,
                () =>
                {
                    EnsureUserGroup(GetPlcTypeGroupByPath(softwarePath, groupPath), groupPath).Delete();
                    return true;
                },
                ("softwarePath", softwarePath), ("groupPath", groupPath));
        }

        #endregion

        #region types (delete, rename)

        public bool DeleteType(string softwarePath, string typePath)
        {
            return Operation.Run(_logger, nameof(DeleteType), PortalErrorCode.DeleteFailed,
                () =>
                {
                    var type = GetType(softwarePath, typePath)
                        ?? throw new PortalException(PortalErrorCode.NotFound,
                            $"Type not found at '{typePath}'. Use 'GetTypes' to list the available types.");

                    EnsureNotKnowHowProtected(type);
                    type.Delete();

                    return true;
                },
                ("softwarePath", softwarePath), ("typePath", typePath));
        }

        public bool RenameType(string softwarePath, string typePath, string newName)
        {
            return Operation.Run(_logger, nameof(RenameType), PortalErrorCode.RenameFailed,
                () =>
                {
                    EnsureValidName(newName);

                    var type = GetType(softwarePath, typePath)
                        ?? throw new PortalException(PortalErrorCode.NotFound,
                            $"Type not found at '{typePath}'. Use 'GetTypes' to list the available types.");

                    EnsureNotKnowHowProtected(type);
                    type.Name = newName;

                    return true;
                },
                ("softwarePath", softwarePath), ("typePath", typePath), ("newName", newName));
        }

        #endregion

        #region types

        public PlcType CopyType(string softwarePath, string typePath, string targetGroupPath, bool overwrite = false)
        {
            return Operation.Run(_logger, nameof(CopyType), PortalErrorCode.ImportFailed,
                () => TransferType(softwarePath, typePath, targetGroupPath, overwrite, false),
                ("softwarePath", softwarePath), ("typePath", typePath), ("targetGroupPath", targetGroupPath));
        }

        public PlcType MoveType(string softwarePath, string typePath, string targetGroupPath, bool overwrite = false)
        {
            return Operation.Run(_logger, nameof(MoveType), PortalErrorCode.ImportFailed,
                () => TransferType(softwarePath, typePath, targetGroupPath, overwrite, true),
                ("softwarePath", softwarePath), ("typePath", typePath), ("targetGroupPath", targetGroupPath));
        }

        private PlcType TransferType(string softwarePath, string typePath, string targetGroupPath, bool overwrite, bool deleteSource)
        {
            var source = GetType(softwarePath, typePath)
                ?? throw new PortalException(PortalErrorCode.NotFound,
                    $"Type not found at '{typePath}'. Use 'GetTypes' to list the available types.");

            EnsureNotKnowHowProtected(source);
            EnsureConsistent(source);

            var sourceGroupPath = source.Parent is PlcTypeGroup sourceGroup
                ? GetPlcTypeGroupPath(sourceGroup, false)
                : string.Empty;

            EnsureDifferentGroup(sourceGroupPath, targetGroupPath, source.Name);

            var targetGroup = GetPlcTypeGroupByPath(softwarePath, targetGroupPath)
                ?? throw new PortalException(PortalErrorCode.NotFound,
                    $"Type group not found at '{targetGroupPath}'. Use 'GetSoftwareTree' to discover valid group paths.");

            var name = source.Name;
            var directory = CreateTempExportDirectory();

            try
            {
                var file = new FileInfo(Path.Combine(directory, FileNames.Safe(name) + ".xml"));

                source.Export(file, ExportOptions.None);
                targetGroup.Types.Import(file, overwrite ? ImportOptions.Override : ImportOptions.None);

                if (deleteSource)
                {
                    source.Delete();
                }
            }
            finally
            {
                DeleteTempExportDirectory(directory);
            }

            return targetGroup.Types.Find(name)
                ?? throw new PortalException(PortalErrorCode.ImportFailed,
                    $"Type '{name}' was imported into '{targetGroupPath}' but could not be found afterwards.");
        }

        #endregion
    }
}
