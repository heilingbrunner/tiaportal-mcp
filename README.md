# TIA-Portal MCP-Server

A MCP server which connects to Siemens TIA Portal.

## Resources

- [TIA Portal Openness API Overview](https://docs.tia.siemens.cloud/r/en-us/v21/tia-portal-openness-api-for-automation-of-engineering-workflows/tia-portal-openness-api)
- [TIA Portal Openness API Documentation](https://docs.tia.siemens.cloud/r/en-us/v21/tia-portal-openness-api-for-automation-of-engineering-workflows)
- [TIA Portal Openness API for automation of engineering workflows](https://docs.tia.siemens.cloud/r/en-us/v21/tia-portal-openness-api-for-automation-of-engineering-workflows)
- [TIA Portal Openness API for automation of engineering workflows - Export/Import Documentation](https://docs.tia.siemens.cloud/r/en-us/v21/tia-portal-openness-api-for-automation-of-engineering-workflows/export/import)

## Features

- Connect to a TIA Portal instance
- Browse and interact with TIA Portal projects
- Perform basic project operations from within VS Code
- Read the full PLC software: program blocks, PLC data types, tags and constants, watch and
  force tables, external source files, and cross references
- Optionally create, rename, delete, move and import project objects (see [Write mode](#write-mode))

## Command Line Arguments

| Argument                  | Description                                                                               |
| ------------------------- | ----------------------------------------------------------------------------------------- |
| `--tia-major-version <n>` | TIA Portal major version to bind against. Default `21`.                                   |
| `--project-path <file>`   | Preset for the `path` argument of `OpenProject` / `OpenTiaProject`. See below.            |
| `--software-path <path>`  | Preset for the `softwarePath` tool argument, e.g. `PLC_1`. See below.                     |
| `--export-path <path>`    | Preset for the `exportPath` tool argument. See below.                                     |
| `--logging <1\|2\|3>`     | `1` stderr, `2` debug output, `3` Windows event log. Omit for no logging.                 |
| `--doctor`                | Print the environment report and exit without starting the MCP server.                    |
| `--keep-structure`        | Flag: preset for the `keepStructure` argument of `TiaInit` (written to `tia.json`).       |
| `--with-dependencies`     | Flag: preset for the `withDependencies` argument of `GetSourceBlock` and `GetSourceType`. |
| `--allow-write`           | Register the project-mutating tools. Omitted by default; see below.                       |
| `--preserve-path`         | Deprecated name of `--keep-structure`, still accepted; `--doctor` shows when it is used.  |
| `--force-presets`         | Deprecated, no effect: every preset is binding now. `--doctor` shows when it is used.     |

## Presetting tool arguments

`softwarePath` and `exportPath` appear in many tools, `path` (the project file) in
`OpenProject` and `OpenTiaProject`. Set them once in the `args`
of the MCP server entry in your client's JSON configuration and the model no longer has to pass them:

```json
"args": ["--project-path", "D:\\Projects\\Plant\\Plant.ap21", "--software-path", "PLC_1", "--export-path", "D:\\Export"]
```

- Which option becomes which argument (tools and prompts alike; a test checks this for every tool and prompt):

  | Option                | Argument           | Used by                                                                      |
  | --------------------- | ------------------ | ---------------------------------------------------------------------------- |
  | `--project-path`      | `path`             | `OpenProject`, `OpenTiaProject`, `TiaConnect`, `TiaInit`                     |
  | `--software-path`     | `softwarePath`     | every tool and prompt with a PLC software path                               |
  | `--export-path`       | `exportPath`       | every export / pull tool, `GetExportFormats`, `TiaPush*`, `TiaInit`          |
  | `--export-path`       | `importPath`       | `OverwritePlcProgram`, `ImportHardware`, `PreviewImport`, `ImportWatchTable` |
  | `--keep-structure`    | `keepStructure`    | `TiaInit`                                                                    |
  | `--with-dependencies` | `withDependencies` | `GetSourceBlock`, `GetSourceType`                                            |

  `--tia-major-version`, `--logging`, `--doctor` and `--allow-write` configure the server itself and are not tool
  arguments; `--preserve-path` and `--force-presets` are deprecated.
- **Every preset is binding.** A preset argument is removed from `tools/list` and from the prompt arguments, and a
  call that still sends it is overwritten with the preset. The model can neither forget nor change what your
  configuration sets, so it cannot write into another folder (for example an invented staging folder next to the
  export folder) or open another project. `OpenProject` can only open the `--project-path` project.
- `importPath` (`OverwritePlcProgram`, `ImportHardware`, `PreviewImport`, `ImportWatchTable`) follows
  `--export-path`: a push reads the tree a pull wrote.
- Without a preset nothing changes: the argument stays required and the model supplies it.
- `GetState` lists the binding values in `Presets` (and the names in `ForcedPresets`, kept for older clients).
- A single `--software-path` pins every call to that PLC, so it only fits a project with one PLC. For several PLCs
  leave `--software-path` out and the model passes `softwarePath` per call.
- `--force-presets` (earlier opt-in for exactly this) is deprecated and has no effect any more; it is still accepted so
  existing configurations keep working, and `--doctor` lists it as `--force-presets (deprecated, ...) = used`.
- `exportPath` / `importPath` is the base directory shared by all PLCs. Every export and folder-based
  import works below `<exportPath>/<softwarePath>/`, e.g. `D:\Export\Group1\PLC_1\Program blocks\...`,
  `...\PLC data types\...`, `...\PLC tags\...` and `...\Watch and force tables\...` (the folder names of the
  project tree in the interface language of TIA Portal); each `/` in `softwarePath` is a folder level. Imports that
  take the full path of a single file are unaffected.
- Prompts (slash commands) use the presets too: an argument with a preset is not listed and is filled in. In a slash
  command, type only the arguments that are still listed.
- This fixes the arguments you can configure, it is not a sandbox: the `filePath` / `sourcePath` of the single-file
  tools, `newProjectPath` of `SaveAsProject` and the names inside `blockPath` are not restricted.

## Write mode

The server is read-only unless it is started with `--allow-write`.

- Without the flag the 51 project-mutating tools are **not registered at all**, so they never
  appear in `tools/list`. A model cannot call what it cannot see, and the tool list stays small.
- With the flag they are registered and annotated `destructiveHint: true`, so a client can still
  prompt before each call.
- `GetState` and the `--doctor` report both expose `AllowWrite`, so a client can tell whether the
  tools are missing by configuration rather than by version.
- Write operations change the project **in memory only**. Every write response says so and names
  the tool that persists it: `SaveProject`, or `SaveSession` when a multiuser local session is open.

Export tools are intentionally *not* gated. `ExportBlock`, `ExportTagTable`, `ExportWatchTable`
and friends only write files on the machine running the server; they never modify the project.
They are annotated `destructiveHint: true` because they can overwrite files on disk.

To enable write mode, add the argument to your client configuration, for example
`"args": ["--allow-write"]`.

## Tools

Read-only tools (71) are always available.

| Area                          | Tools                                                                                                                                                                                                                                            |
| ----------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Portal and state              | `GetPortals`, `Connect`, `Disconnect`, `GetState`, `Doctor`                                                                                                                                                                                      |
| Project and session           | `GetProject`, `OpenProject`, `SaveProject`, `SaveAsProject`, `CloseProject`                                                                                                                                                                      |
| Devices                       | `GetProjectTree`, `GetDevices`, `GetDeviceInfo`, `GetDeviceItemInfo`                                                                                                                                                                             |
| PLC software                  | `GetSoftwareInfo`, `GetSoftwareTree`, `CompilePlcSoftware`, `CompileCodeBlock`, `ExportOpcUaXml`                                                                                                                                                 |
| Blocks                        | `GetBlocks`, `GetBlockInfo`, `GetBlocksWithHierarchy`, `ExportBlock` (one block), `ExportBlocks` (by regex); format from `tia.json`                                                                                                              |
| Types                         | `GetTypes`, `GetTypeInfo`, `ExportType` (one type), `ExportTypes` (by regex); format from `tia.json`                                                                                                                                             |
| Tags and constants            | `GetTagTables`, `GetTagTableInfo`, `GetTags`, `GetTagInfo`, `GetConstants`, `ExportTagTable` (one table), `ExportTagTables` (by regex); always XML                                                                                               |
| Watch and force tables        | `GetWatchTables`, `GetWatchTableInfo`, `GetForceTables`, `ExportWatchTable` (one table), `ExportWatchTables` (by regex), `ExportForceTable`; always XML                                                                                          |
| External sources              | `GetExternalSources`, `GetExternalSourceInfo`                                                                                                                                                                                                    |
| Read source inline            | `GetXmlBlock`, `GetXmlType`, `GetSourceBlock`, `GetSourceType`, `GetDocumentsBlock`, `GetDocumentsType`                                                                                                                                          |
| Cross references              | `GetCrossReferences`                                                                                                                                                                                                                             |
| Libraries                     | `GetOpenLibraries`, `GetReferencedLibraries`                                                                                                                                                                                                     |
| Multiuser                     | `GetMarkedObjects`, `CheckIsUpToDate`                                                                                                                                                                                                            |
| Understand and read (comfort) | `GetPlcSummary`, `ResolveObjectPath`, `WhereUsed`, `FindInCode`, `GetBlockInterface`, `PreviewImport`, `OpenTiaProject`                                                                                                                          |
| Whole PLC program             | `ExportPlcProgram` (format per object type from `tia.json`, see below), `GetExportFormats`                                                                                                                                                       |
| Git-like connect and pull     | `TiaInit`, `TiaConnect`, `TiaPull`, `TiaPullBlocks`, `TiaPullTypes`, `TiaPullTagTables`, `TiaPullBlock`, `TiaPullType`, `TiaPullTagTable`, `TiaPullWatchTables`, `TiaPullWatchTable`, `TiaPullForceTable`, `TiaPullSoftwareUnits`, `TiaPullSoftwareUnit`, `TiaStatus`, `TiaDisconnect`, `TiaSave`, `TiaCompile`, `TiaTree`, `TiaFind` (see "`tia` porcelain commands" below) |

Write tools (40) require `--allow-write`.

| Area                  | Tools                                                                                                                            |
| --------------------- | -------------------------------------------------------------------------------------------------------------------------------- |
| Block and type groups | `CreateBlockGroup`, `DeleteBlockGroup`, `CreateTypeGroup`, `DeleteTypeGroup`                                                     |
| Blocks and types      | `DeleteBlock`, `RenameBlock`, `DeleteType`, `RenameType`, `CreateFB`, `CreateInstanceDB`                                         |
| Copy and move         | `CopyBlock`, `MoveBlock`, `CopyType`, `MoveType`                                                                                 |
| Tag tables            | `CreateTagTable`, `DeleteTagTable`, `RenameTagTable`, `CreateTagTableGroup`, `DeleteTagTableGroup`                               |
| Tags and constants    | `CreateTag`, `UpdateTag`, `DeleteTag`, `CreateUserConstant`, `UpdateUserConstant`, `DeleteUserConstant`                          |
| Watch tables          | `CreateWatchTable`, `RenameWatchTable`, `DeleteWatchTable`, `CreateWatchTableGroup`, `DeleteWatchTableGroup`, `ImportWatchTable` |
| External sources      | `CreateExternalSourceFromFile`, `DeleteExternalSource`, `CreateExternalSourceGroup`, `DeleteExternalSourceGroup`                 |
| Whole PLC program     | `OverwritePlcProgram`, `ImportPlcProgramChanges` (sources, XML and SIMATIC SD documents, preview by default, see below)          |
| Git-like push         | `TiaPush`, `TiaPushPreview` (see "`tia` porcelain commands" below)                                                               |
| Hardware (AML)        | `ExportHardware`, `TiaPullHardware`; with `--allow-write` also `ImportHardware`, `TiaPushHardware`                               |
| Multiuser             | `CommitChanges` (commits the local session to the server and closes the session)                                                 |

`GetSoftwareTree` accepts a `sections` argument - any comma separated subset of
`blocks,types,tags,watch,sources,units`, default `all` - to keep the output small on a large PLC.
`GetCrossReferences` accepts `maxDepth` (1-3, default 1) for the same reason.

Paths used by these tools are **root-relative**: `1_Tests/FC_Block_1`, not
`Program blocks/1_Tests/FC_Block_1`. Use `GetProjectTree` and `GetSoftwareTree` to discover them.

### `tia.json`: the export formats of TIA Portal

TIA Portal exports each kind of object in the format set under **Options > Settings > Version control interface >
Export formats**: SIMATIC SD documents (`.s7dcl`, `.s7res`), SimaticML (`.xml`) or a source file. Openness cannot
read that setting (the settings tree it offers has no export formats), so the server keeps the formats in a plain,
visible file at the root of the export folder:

```
<exportPath>/tia.json
```

It is one file for all PLCs below `<exportPath>`, because the setting is global. It is meant to be kept and committed
together with the export, so everyone who works with the folder uses the same formats.

**You normally do not write it.** `tia init` sets it up (see "`tia` porcelain commands"). The first time a tool needs it
and it does not exist, the server creates it with the defaults TIA Portal offers for a new workspace:


```json
{
  "args": {
    ...
  },
  "version-control-interface": {
    "code-blocks-LAD": "SIMATIC SD(.s7dcl, .s7res)",
    "code-blocks-FBD": "SIMATIC SD(.s7dcl, .s7res)",
    "code-blocks-SCL": "SIMATIC SD(.s7dcl, .s7res)",
    "code-blocks-STL": ".awl",
    "code-blocks-LAD-STL": ".xml",
    "code-blocks-GRAPH": ".xml",
    "data-blocks": "SIMATIC SD(.s7dcl, .s7res)",
    "safety-data-blocks-F-DBs": "SIMATIC SD(.s7dcl, .s7res)",
    "plc-data-types": "SIMATIC SD(.s7dcl, .s7res)",
    "plc-tables": ".xml",
    "f-compliant-plc-data-types-UDT": "SIMATIC SD(.s7dcl, .s7res)",
    "technology-objects": ".xml"
  }
}
```

The file can also carry an optional `args` section for other programs that work with the same TIA Portal project.
Its keys follow the server arguments `--project-path`, `--software-path`, `--export-path` and `--keep-structure`
(`"keep-structure": "true"` and `"with-ui": "true"` are written only when checked; `tia init` renames an
old `"preserve-path"` key to `"keep-structure"`, `"with-user-interface"` to `"with-ui"` and `"project"` to `"project-path"`, and keeps their values). **The server does not
read it**; only `tia init` writes it (the automatic creation does not) and every tool keeps it as it is:

```json
{
  "args": {
    "project-path": "C:\\Projects\\Plant\\Plant.ap21",
    "software-path": "PLC_1",
    "export-path": "C:\\Projects\\Plant\\export"
  },
  "version-control-interface": {
    "code-blocks-LAD": "SIMATIC SD(.s7dcl, .s7res)"
  }
}
```

All keys use hyphens instead of spaces. A file with the old spaced keys (`version control interface`,
`code blocks-LAD`, ...) is not read any more: rename the keys.

Available file formats per object type; the first one listed is the default of a new file:

| Key                              | Available formats                            |
| -------------------------------- | -------------------------------------------- |
| `code-blocks-LAD`                | `SIMATIC SD(.s7dcl, .s7res)`, `.xml`         |
| `code-blocks-FBD`                | `SIMATIC SD(.s7dcl, .s7res)`, `.xml`         |
| `code-blocks-SCL`                | `SIMATIC SD(.s7dcl, .s7res)`, `.scl`, `.xml` |
| `code-blocks-STL`                | `.awl`, `.xml`                               |
| `code-blocks-LAD-STL`            | `.xml`                                       |
| `code-blocks-GRAPH`              | `.xml`                                       |
| `data-blocks`                    | `SIMATIC SD(.s7dcl, .s7res)`, `.db`, `.xml`  |
| `safety-data-blocks-F-DBs`       | `SIMATIC SD(.s7dcl, .s7res)`, `.xml`         |
| `plc-data-types`                 | `SIMATIC SD(.s7dcl, .s7res)`, `.udt`, `.xml` |
| `plc-tables`                     | `.xml`                                       |
| `f-compliant-plc-data-types-UDT` | `SIMATIC SD(.s7dcl, .s7res)`, `.xml`         |
| `technology-objects`             | `.xml`                                       |

**Fixed format.** `code-blocks-GRAPH`, `plc-tables` and `technology-objects` offer only `.xml`, so their export file
format is fixed. `code-blocks-GRAPH` is read (a missing key also exports `.xml`), while `plc-tables` and
`technology-objects` are listed only so the file names every object type; no tool reads them.

**Check a created file.** The server cannot see your TIA Portal settings, so the defaults may differ from yours. The
response of `ExportPlcProgram` (`Notes` and the message) and of `GetExportFormats` (`Created`, `Hint`) says when the
file was just created and asks you to compare it with the dialog above. Correct it by hand if it differs. The file
only tells the server what to write; it does not change the setting in TIA Portal. An existing file is never
overwritten.

Each key names an object type, the value is the text TIA Portal shows for it:

| Value                         | Written as                                                 | Fits                                                 |
| ----------------------------- | ---------------------------------------------------------- | ---------------------------------------------------- |
| `SIMATIC SD(.s7dcl, .s7res)`  | documents, `.s7dcl` and `.s7res` (blocks V20+, types V21+) | every block and PLC data type except STL blocks      |
| `.xml`                        | SimaticML, `.xml`                                          | every block and PLC data type                        |
| `.awl`, `.scl`, `.db`, `.udt` | external source, the same extension                        | STL, SCL, data blocks, PLC data types (not LAD, FBD) |

| Key                                                          | Controls                                                 |
| ------------------------------------------------------------ | -------------------------------------------------------- |
| `code-blocks-LAD`, `-FBD`, `-SCL`, `-STL`                    | blocks of that language                                  |
| `data-blocks`                                                | data blocks                                              |
| `plc-data-types`                                             | PLC data types                                           |
| `safety-data-blocks-F-DBs`, `f-compliant-plc-data-types-UDT` | listed as TIA Portal shows them; not read separately yet |

Rules:
- Keys and values are not case sensitive. Other keys are kept and shown but have no effect, so a longer file from a
  copy does not break anything.
- If the file has no entry for an object type that occurs in the PLC, holds a value that is not one of the formats
  above, or is not valid JSON, `ExportPlcProgram` fails **before it writes anything** and names the file and the key.
- A LAD or FBD block that contains STL networks cannot be written as SIMATIC SD: TIA Portal refuses it with "Blocks with
  the programming language STL cannot be exported ... to SIMATIC SD". The server tries the format of `code-blocks-LAD` /
  `code-blocks-FBD` first and, when TIA Portal refuses it for that reason, uses `code-blocks-LAD-STL` (`.xml`; a file
  without the key behaves the same) and names the block in `Notes`. Any other value of that key makes such a block fail
  with a row that names the key. Other SIMATIC SD errors stay in `Failed`.
- GRAPH blocks use `code-blocks-GRAPH`; a file written before that key existed exports them as `.xml`, and `tia init`
  adds the key. A block of any other language without an entry is skipped and listed in `Skipped`. A source format for
  a block that has no source form (LAD as `.awl`) is skipped with a reason.

Who reads it: `ExportPlcProgram` decides the format of every object from it. `GetExportFormats(exportPath)` shows what
the file says and which export tool writes each object type. `ExportBlock`, `ExportBlocks`, `ExportType` and
`ExportTypes` read it too, so one tool per object kind writes every format. `ExportTagTable`, `ExportTagTables`, `ExportWatchTable`, `ExportWatchTables` and `ExportForceTable` do not,
because tag, watch and force tables are always XML. `tia.json` lists `plc-tables` and `technology-objects` (`.xml`) so the file names every object type, but no tool reads them: tag tables are always XML and there is no export tool for technology objects; a file without them behaves the same. The import tools do not read it.

### Whole PLC program: `ExportPlcProgram`, `OverwritePlcProgram` and `ImportPlcProgramChanges`

These tools move all blocks and PLC data types of a PLC software in one call. `ExportPlcProgram` writes each
object in the format that [`tia.json`](#tiajson-the-export-formats-of-tia-portal) gives for its object type; the file
is created with defaults when it is missing, so check it.

SIMATIC SD documents need a project that is prepared for that format: TIA Portal refuses an object with "needs
preparation for the format of Simatic SD" until you select it and run **Tools > Prepare for Simatic SD**. Openness
has no call for that step, so `ExportPlcProgram` cannot do it. Such an object is listed in `Failures` with the
message of TIA Portal, and the export goes on with the others; an export that finished with warnings is named in
`Notes`.

Blocks of a language that has no entry in the settings are skipped and listed in `Skipped`; read them with `GetXmlBlock`. `OverwritePlcProgram` and `ImportPlcProgramChanges` still import only sources and
XML, so the files of a SIMATIC SD folder are not imported by them.

- Layout: `<exportPath>/<softwarePath>/Program blocks/<groups>/` and `.../PLC data types/<groups>/`, one file per
  object, always mirroring the project groups. `ExportBlocks`, `ExportTypes` and `ExportTagTables` write slices of this
  tree, `ExportBlock`, `ExportType` and `ExportTagTable` single objects of it.
- `ExportPlcProgram(softwarePath, exportPath)` only writes files. `OverwritePlcProgram(softwarePath,
  importPath, regexName, keepOnError, dryRun)` changes the project and needs `--allow-write`. Blocks and types of the same name in the open project are **replaced** by the file content.
  The tool description tells the agent so.
- Prefer `ImportPlcProgramChanges` for edited files; use `OverwritePlcProgram` only to replace the whole tree (first
  import, restore, a folder without git). The name and the description of the whole-tree tool say so, so an agent does
  not pick it for a vague "import" request.
- Both tools **preview by default** (the parameter `dryRun` is `true`): nothing is imported, and `Planned` lists every
  object with `create` or `overwrite` (the action is derived from the file name). The tool descriptions and
  prompts tell the agent to show that list to you. Exception: for a plain import request the `ImportPlcProgramChanges`
  prompt and description tell the agent to call it with `dryRun=false` right away, because the dialog below is the
  preview and the confirmation in one; it lists every file to import.
- A real run (`dryRun=false`) is confirmed by **you, through the server**: it shows a confirmation dialog in the
  client (MCP elicitation) listing what would be imported and how many objects are overwritten, and imports only
  when you tick the "Yes, import" checkbox and submit. The agent cannot answer it for you, and submitting without the
  tick, declining or cancelling imports nothing. A
  client without elicitation support is refused with a message saying so; it can still run the preview.
- Saving is not guarded by the server: the agent is told to call `SaveProject` (`SaveSession` in a local session)
  only after you say "save project", which depends on the agent following that instruction.
  Clients can still prompt before every call, because the tools carry `destructiveHint`.
- Import puts each file into the group its folder implies; the group must already exist. An `.xml` file counts
  only below the `Program blocks` folder.
- `ImportPlcProgramChanges(softwarePath, exportPath, regexName, keepOnError, dryRun)` takes only the files git
  reports as changed since the last commit below `<exportPath>/<softwarePath>/`: modified, staged and new files.
  Deleted files cannot be imported and are listed in `Deleted`; files with an open merge conflict go to `Ignored`.
  It needs git on `PATH` and an export folder inside a git repository, and takes the `--export-path` and
  `--software-path` presets. Suggested flow: `ExportPlcProgram`, commit the export as baseline, edit files,
  `ImportPlcProgramChanges` (the dialog lists the files; tick "Yes, import" and submit), `SaveProject`, commit.
- Objects may need each other across the two formats (a LAD block calling an SCL block, an instance data block of
  a LAD function block). Import therefore works in rounds: it retries what failed as long as the last round
  imported something. The response reports `Rounds`, and what never succeeded in `Failures` with its last error.
- To export only some objects use `ExportBlocks`, `ExportTypes` or `ExportTagTables` (optional regular expression), or
  `ExportBlock`, `ExportType` or `ExportTagTable` for exactly one object. There are no per-format export or import tools
  any more; the format is the one in `tia.json`.
- `softwarePath` and `exportPath` take the presets from `--software-path` and `--export-path` like every other
  export.

## `tia` porcelain commands: connect, pull and push

Short tools for the chat that work like the git commands they are named after. They sit on top of the tools above:
`connect` attaches to TIA Portal and opens the project, `pull` brings TIA Portal into the export folder, `push`
brings the changed files of that folder into TIA Portal.
Type the command in the chat, e.g. `tia pull blocks ".+HMI"`, or pick the tool or the prompt of the same name.

| You say                      | Tool                 | Same as                                                                     |
| ---------------------------- | -------------------- | --------------------------------------------------------------------------- |
| `tia init`                   | `TiaInit`            | sets up `<exportPath>/tia.json`                                             |
| `tia connect <project>`      | `TiaConnect`         | `OpenTiaProject`                                                            |
| `tia pull`                   | `TiaPull`            | `ExportPlcProgram`                                                          |
| `tia pull blocks [rx]`       | `TiaPullBlocks`      | `ExportBlocks`, optionally by regex                                         |
| `tia pull types [rx]`        | `TiaPullTypes`       | `ExportTypes`, optionally by regex                                          |
| `tia pull tagtables [rx]`    | `TiaPullTagTables`   | `ExportTagTables`, optionally by regex                                      |
| `tia pull block <path>`      | `TiaPullBlock`       | `ExportBlock`, exactly one block by its full path                           |
| `tia pull type <path>`       | `TiaPullType`        | `ExportType`, exactly one PLC data type by its full path                    |
| `tia pull tagtable <path>`   | `TiaPullTagTable`    | `ExportTagTable`, exactly one tag table by its path                         |
| `tia pull watchtables [rx]`  | `TiaPullWatchTables` | `ExportWatchTables`, optionally by regex                                    |
| `tia pull watchtable <path>` | `TiaPullWatchTable`  | `ExportWatchTable`, exactly one watch table by its path                     |
| `tia pull forcetable <path>` | `TiaPullForceTable`  | `ExportForceTable`, the force table of the PLC                              |
| `tia pull softwareunits [rx]` | `TiaPullSoftwareUnits` | `ExportPlcSoftwareUnits`, the blocks and types of all units, optionally by unit-name regex |
| `tia pull softwareunit <name>` | `TiaPullSoftwareUnit` | `ExportPlcSoftwareUnit`, exactly one software unit by its name |
| `tia push`                   | `TiaPush`            | `ImportPlcProgramChanges` with `dryRun=false`                               |
| `tia push preview`           | `TiaPushPreview`     | `ImportPlcProgramChanges` with `dryRun=true`                                |
| `tia pull hardware`          | `TiaPullHardware`    | `ExportHardware` (device of the PLC as `Hardware/<device>.aml`)             |
| `tia push hardware`          | `TiaPushHardware`    | `ImportHardware` with `dryRun=false` (`--allow-write`, confirmation dialog) |
| `tia status`                 | `TiaStatus`          | `GetState`, connection, open project and write mode                         |
| `tia disconnect`             | `TiaDisconnect`      | `Disconnect`, the project stays open                                        |
| `tia save`                   | `TiaSave`            | `SaveProject`                                                               |
| `tia compile [block]`        | `TiaCompile`         | `CompilePlcSoftware`, or `CompileCodeBlock` when a block path is given      |
| `tia tree [sections]`        | `TiaTree`            | `GetSoftwareTree`                                                           |
| `tia find <text>`            | `TiaFind`            | `FindInCode`, a regular expression on the source text                       |

- `TiaInit` sets up [`tia.json`](#tiajson-the-export-formats-of-tia-portal): it opens a dialog in which you check or
  enter the `args` (`project-path`, `software-path`, `export-path`, `keep-structure`, `with-ui`), starting with the values of the call or
  of the `--project-path`, `--software-path`, `--export-path` and `--keep-structure` presets (the old parameter name `preservePath` still works), and writes the file into the export path. A missing
  file is created with the export formats TIA Portal offers for a new workspace; an existing file is only completed
  (missing keys are added) and never overwritten, so a value you wrote is kept. Cancel the dialog and nothing is
  written. A client without dialogs uses the arguments and presets as they are. It does not touch the project and needs
  no `--allow-write`. Check the export formats against the dialog of TIA Portal afterwards.
- `TiaConnect` connects to the running TIA Portal (or starts one), opens the `.apXX` project or `.alsXX` session
  and returns the PLC software paths to use as `softwarePath`. `path` takes the preset of `--project-path`; pass
  `portalId` when several instances run. It closes the project that is open first, unless it is the one asked for.
- The pull tools write the tree of `ExportPlcProgram`, each object in the format of `<exportPath>/tia.json`, so a pull
  of blocks and a pull of the whole program land in the same folders. `TiaPullTagTables` writes one XML file per tag
  table below `<exportPath>/<softwarePath>/PLC tags/<groups>/`, `TiaPullWatchTables` one per watch table below the watch and force tables folder; both have one format only.
- The optional regular expression (`regexName`) selects objects by name, e.g. `.+HMI`. `TiaPullBlocks` writes no
  types and `TiaPullTypes` no blocks.
- The push tools are the import tools under another name and need `--allow-write`. `TiaPush` shows the same
  confirmation dialog ("Yes, import") and `TiaPushPreview` imports nothing. They read only the files git reports as
  changed, and not the tag or watch tables; there is no tool that imports tag tables.
- `softwarePath` and `exportPath` take the presets from `--software-path` and `--export-path`.

## Example Prompts using natural language

Example prompts using natural language with preset parameters in json config file.

```json
{
    "servers": {
      "tia-mcp-server": {
        "type": "stdio",
        "command": "E:\\Labor\\GitHub\\tiaportal-mcp\\src\\TiaMcpServer\\bin\\Debug\\net48\\TiaMcpServer.exe",
        "args": [
          "--tia-major-version", "21",
          "--project-path", "<path-to-project>\\<project-name>.(ap21|als21)",
          "--software-path", "<software-path>",
          "--export-path", "${workspaceFolder}\\export",
          "--allow-write"
        ],
        "env": {}
      }
    }
}
```

Prompts:

- 'open tia project'
- 'export all types to sources'
- 'export all blocks as sources'
- 'export blocks as sources, which match regex name pattern ".+HMI_.+"'
- 'export all tags'
- 'import modified type sources'
- 'get project tree and save output to project-tree.txt'
- 'get software tree and save output to software-tree.txt'
- 'export watch tables'
- 'export force tables'
- 'export opc ua'
- 'save project'
- 'compile project'
- 'close project'
- 'show doctor diagnostics for tia'

Prompts using the `tia` commands (see "`tia` porcelain commands" above; with the presets from the json config
file `softwarePath` and `exportPath` can be left out):

- 'tia init'
- 'tia connect'
- 'tia pull'
- 'tia pull blocks'
- 'tia pull blocks ".+HMI_.+"'
- 'tia pull types'
- 'tia pull tagtables'
- 'tia pull watchtables'
- 'tia pull block Group1/Subgroup/FB_Motor'
- 'tia pull type Group1/Udt_Drive'
- 'tia pull tagtable TagGroup1/Table1'
- 'tia pull watchtable WatchGroup1/WatchTable_1'
- 'tia pull forcetable ForceTable'
- 'tia push preview'
- 'tia push'
- 'save project'

## Prompts using slash commands

Every tool has a prompt of the same name that you can start as a slash command, for example
`/mcp__tia-mcp-server__OpenProject D:\Siemens\Test\TestProject1_V21.ap21`. The part after `mcp__` is
the server name from your MCP configuration. Claude Code shows the prompt description and the
argument names, matches the typed values to the arguments by position and requires every argument
without a default. A prompt only sends text to the model, which then calls the tool.

A value with spaces goes in **double quotes**, for example a PC based PLC software or an export
folder:

```
/mcp__tia-mcp-server__ExportBlocks "PC-System_1/Software PLC_1" "D:\My Export"
```

Claude Code itself splits the text at every space and drops the words beyond the last argument. The
server joins the pieces of a quoted value again, so the value reaches the tool unchanged; `""`
passes an empty value. All typed words together must not exceed the number of arguments of the
prompt, so a prompt with few arguments (for example `GetSoftwareInfo`, which only has
`softwarePath`) cannot take a value of several words: write a normal request instead of the slash
command.

## Requirements

- __.net Framework 4.8__ installed
- __Siemens TIA Portal V21__ installed and running on your machine
- Check if under `Environment Variables/User variable for user <name>` the variable `TiaPortalLocation` is set to `C:\Program Files\Siemens\Automation\Portal V21`
- User must be in Windows User Group `Siemens TIA Openness`

### Diagnose the environment

Run the server with `--doctor` to check all of the above without starting the MCP server:

```text
> TiaMcpServer.exe --doctor
Diagnose:
├─ Connected = False
├─ Project: No project open
├─ Active Version: V21
├─ Installed TIA Portal versions:
│  └─ V21: C:\Program Files\Siemens\Automation\Portal V21
│     ├─ Engineering: OK
│     └─ Portal:      OK
├─ User in 'Siemens TIA Openness' user group: True
└─ Write mode (--allow-write): disabled, read-only tools only
```

The report ends with the command line options and their values. The deprecated `--preserve-path` is listed as
`--preserve-path (deprecated, use --keep-structure) = used` when a configuration still passes it (otherwise `not used`),
so you know which configurations to update.

The same report is available to MCP clients through the `Doctor` tool, which additionally returns
the findings as structured content. Both are read-only: they never connect to TIA Portal, open a
project, or change user group membership.

## TIA-Portal Versions

- __V21__ is the default version.
- Previous versions are also supported, but must use the `--tia-major-version` argument to specify the version.
- SIMATIC SD documents (.s7dcl/.s7res), the format `tia.json` selects for an object type, need TIA Portal V20 or
  newer for blocks (`ExportBlock`, `ExportBlocks`, `ExportPlcProgram`).
- The same for PLC data types - `ExportType`, `ExportTypes` - requires TIA Portal **V21** or newer:
  Openness only added `PlcType.ExportAsDocuments` and `PlcTypeComposition.ImportFromDocuments`
  in V21.

## SIMATIC Source Documents

A source document is the readable, git-diffable form of an object: `<Name>.s7dcl` holds the
declaration and body as SCL/LAD/STL text, the optional `<Name>.s7res` holds comments and
language resources. Every other export in this server writes SimaticML XML instead, which
diffs poorly.

The file names come from TIA Portal, not from this server: an export response lists the files
that were actually written, and a batch import discovers a document set by base name rather
than assuming one extension. Tag tables and watch tables have no document API in Openness V21
and remain XML-only.

The export mirrors the project tree below the system folder - `Program
blocks` for blocks, `PLC data types` for types - using the folder name as TIA Portal reports it
in the current interface language. `OverwritePlcProgram` and `ImportPlcProgramChanges` read
that tree back, so an export can be fed straight back in.

A PLC data type name is unique across the whole PLC, not just within its group. Importing a
name that already exists into a *different* group therefore fails with "an object with the name
... already exists in the plc", even with `importOption: Override`; point `groupPath` at the
group the type already lives in to replace it.

## Known Limitations

- As of 2025-09-02: Importing Ladder (LAD) blocks from SIMATIC SD documents requires the companion `.s7res` file to contain en-US tags for all items; otherwise import may fail. This is a known limitation/bug in TIA Portal Openness.
 - `ExportBlock` requires a fully qualified `blockPath` like `Group/Subgroup/Name`. If only a name is provided, the tool fails with "Block not found"; use `GetBlocks` to find the path.

### Limits imposed by the Openness API itself

These are not gaps in this server - the underlying API offers no operation for them.

- __No move or copy for blocks and types.__ `CopyBlock`, `MoveBlock`, `CopyType` and `MoveType`
  are composed from export, import and (for a move) deleting the source once the import
  succeeds. Two consequences are visible: the object must be consistent, because TIA Portal
  refuses to export an inconsistent one, and its block number travels with it, so importing
  into the same PLC can hit a number collision. Renaming during a copy is not offered - it
  would mean rewriting the exported XML.
- __No generic "create block".__ Only `CreateFB` and `CreateInstanceDB` exist; every other kind
  of block has to arrive through `OverwritePlcProgram` or `ImportPlcProgramChanges`.
  For an empty SCL FB, pass `language: "SCL"` and `autoNumber: true`. The server generates a
  temporary source in the target PLC or software unit and uses the unit's namespace preset.
  Other languages use direct creation, which TIA Portal V21 may restrict to ProDiag.
  For `CreateInstanceDB`, include the FB namespace in `instanceOfName` (for example `Line.Motor.FB_Drive`).
- __Read-only objects.__ System constants cannot be created or changed, the force table cannot
  be created or deleted (the system owns one per PLC), the default tag table cannot be deleted,
  and the system groups (`Program blocks`, `PLC data types`, `PLC tags`, ...) cannot be renamed
  or deleted. These all fail with a `NotSupported` message rather than an opaque Openness error.
- __No cross references__ for watch tables, force tables or external sources; `GetCrossReferences`
  reports `NotSupported` for them.
- __Watch table entries__ cannot be created or deleted through this server yet. The Openness
  composition holding them exposes only a comment-row creator, so adding a real entry needs an
  untyped creation call whose required attribute names must first be read from the live API.
- __Safety programs.__ F-blocks and safety tags reject most edits, sometimes requiring the safety
  password. The server does not pre-guess Siemens' rules: the underlying error is passed through
  with its original message.
- __Know-how protected__ blocks and types are rejected before any edit, with a message asking you
  to remove the protection in TIA Portal first.

## Testing

- See `tests/TiaMcpServer.Test/README.md` for environment prerequisites and test asset setup.
- Standard command: `dotnet test` (run from the repo root).
- Test execution policy: offer to run tests, but only execute after explicit user confirmation. Details in `AGENTS.md`.

## Contributing

- See `agents.md` for guidance on working with agentic assistants and the test execution policy (offer to run tests only with explicit user confirmation).

## Error Handling

- The Portal layer throws `PortalException` with a short message and `PortalErrorCode`
  (`NotFound`, `InvalidParams`, `InvalidState`, `ExportFailed`, `ImportFailed`, `CreateFailed`,
  `DeleteFailed`, `RenameFailed`, `NotSupported`, `WriteDisabled`), and attaches `softwarePath`, `blockPath`, `exportPath` in `Exception.Data` while preserving `InnerException` on export failures.
- The MCP layer rethrows these as `McpException`. Since SDK 2.x, an `McpException` thrown from a tool is returned to the client as a `CallToolResult` with `isError: true` and the message as text content, rather than as a JSON-RPC error, so the model can read the reason and self-correct. For `ExportFailed` the message includes a concise reason from the underlying error; for `NotFound` it may suggest likely full block paths if a bare name was provided.
- Consistency required: TIA Portal never exports inconsistent blocks/types. Single export returns `InvalidParams` with a message to compile first. Bulk export skips inconsistent items and returns them in an `Inconsistent` list alongside `Items`.
- Standardization: Exception context metadata is attached in a single catch per portal method right before rethrow, not at inline throw sites. See `docs/error-model.md`.
- Since 0.2.0 this is implemented once, in the `Operation.Run` helper, which every portal method
  added for tags, watch tables, external sources, cross references and the write operations
  routes through. The older export/import methods still carry their hand-written equivalent of
  the same block; migrating them is tracked in `TODO.md`.
- `Operation.Run` also serializes all Openness calls behind a lock. Openness objects are not
  thread-safe and the MCP SDK may dispatch tool calls concurrently; with write tools enabled an
  unsynchronized race could corrupt project state rather than merely return stale data.

## MCP Protocol

- Built on the [ModelContextProtocol](https://www.nuget.org/packages/ModelContextProtocol) .NET SDK **2.2.0**.
- Protocol revisions negotiated during `initialize`: `2024-11-05`, `2025-03-26`, `2025-06-18`, `2025-11-25` (the SDK picks the highest the client also supports).
- Every tool advertises a human-readable `title` and behaviour annotations (`readOnlyHint`, `destructiveHint`, `idempotentHint`, `openWorldHint`).
- 27 read tools and all 37 write tools publish an `outputSchema` and return `structuredContent`.
- Long-running export/import tools report progress via `notifications/progress` when the client supplies a `progressToken`.
- Tool failures are returned as tool results with `isError: true` (not JSON-RPC errors), so the model can read the message and retry.
- Pull, push, hardware and compile tools return a `Report`: the complete result as markdown tables (counts, every skipped object, every failure, every message). The server instructions ask the client to show it to the user verbatim instead of summarizing it.

## Transports

- Supported today: `stdio`
  - Program wires `AddMcpServer().WithStdioServerTransport()`.
  - For stdio, logs must go to stderr to avoid corrupting JSON-RPC.
- Available via SDK: `stream` (custom streams)
  - The SDK exposes `WithStreamServerTransport(Stream input, Stream output)` which can be used to host over TCP sockets or other streams.
  - Not wired in this repo yet.
- HTTP/Streamable HTTP: not implemented yet
  - `ModelContextProtocol` 2.2.0 ships its Streamable HTTP server transport in `ModelContextProtocol.AspNetCore`, which targets .NET 8+.
  - This server targets `net48` (required by TIA Openness), so Streamable HTTP cannot be hosted from this process.
  - A separate .NET 8+ proxy process would be required to expose this server over HTTP.

## Client configuration

The server runs locally over `stdio`, so every client starts `TiaMcpServer.exe` itself. Use the
absolute path of the executable (`<path-to>` below) and double the backslashes in JSON. All
arguments from [Command Line Arguments](#command-line-arguments) go into `args`; the presets
(`--project-path`, `--software-path`, `--export-path`, ...) and `--allow-write` are optional.

### GitHub Copilot (VS Code)

- Workspace file `.vscode/mcp.json` (or `MCP: Open User Configuration` for all workspaces). The
  root key is `servers`. Example with the VS Code extension
  [TIA-Portal MCP-Server](https://marketplace.visualstudio.com/items?itemName=JHeilingbrunner.vscode-tiaportal-mcp)
  and TIA-Portal V21:

  ```json
  {
    "servers": {
      "tia-mcp-server": {
        "type": "stdio",
        "command": "c:\\Users\\<user>\\.vscode\\extensions\\jheilingbrunner.vscode-tiaportal-mcp-<version>\\srv\\net48\\TiaMcpServer.exe",
        "args": [
          "--tia-major-version", "21",
          "--project-path", "D:\\Projects\\Plant\\Plant.ap21",
          "--software-path", "PLC_1",
          "--export-path", "${workspaceFolder}\\export",
          "--allow-write"
        ],
        "env": {}
      }
    }
  }
  ```

  Then switch Copilot Chat to *Agent* mode and enable the server's tools in the tools picker.

### Claude Code

- Project scope, file `.mcp.json` in the repository root (checked in, shared with the team). The
  root key is `mcpServers`:

  ```json
  {
    "mcpServers": {
      "tia-mcp-server": {
        "type": "stdio",
        "command": "<path-to>\\TiaMcpServer.exe",
        "args": [
          "--tia-major-version", "21",
          "--project-path", "D:\\Projects\\Plant\\Plant.ap21",
          "--software-path", "PLC_1",
          "--export-path", "${CLAUDE_PROJECT_DIR}\\export",
          "--allow-write"
        ],
        "env": {}
      }
    }
  }
  ```

  `${CLAUDE_PROJECT_DIR}` is expanded by Claude Code to the project root; use an absolute path if
  your Claude Code version does not.

- The same from the command line (`--scope user` for all projects, `--scope project` writes
  `.mcp.json`, `--scope local` is the default and private). Everything after `--` is the command:

  ```powershell
  claude mcp add tia-mcp-server --scope project -- "<path-to>\TiaMcpServer.exe" --tia-major-version 21 --project-path "D:\Projects\Plant\Plant.ap21" --software-path PLC_1 --export-path "D:\Export" --keep-structure --with-dependencies
  ```

  Check it with `claude mcp list` or `/mcp` inside Claude Code.

### Gemini CLI

- `~/.gemini/settings.json` (user) or `.gemini/settings.json` in the project (project scope). The
  root key is `mcpServers`:

  ```json
  {
    "mcpServers": {
      "tia-mcp-server": {
        "command": "<path-to>\\TiaMcpServer.exe",
        "args": [
          "--tia-major-version", "21",
          "--project-path", "D:\\Projects\\Plant\\Plant.ap21",
          "--software-path", "PLC_1",
          "--export-path", "D:\\Export"
        ],
        "env": {},
        "timeout": 120000
      }
    }
  }
  ```

  `timeout` is in milliseconds; raise it for long exports or compiles. Check it with `/mcp` inside
  Gemini CLI. Do not set `"trust": true` together with `--allow-write`, because that skips the
  confirmation prompt for the project-changing tools.

### Claude Desktop

- Create/Edit to add/remove server to `C:\Users\<user>\AppData\Roaming\Claude\claude_desktop_config.json`:

  ```json
  {
    "mcpServers": {
      "vscode-tiaportal-mcp": {
        "command": "<path-to>\\TiaMcpServer.exe",
        "args": [],
        "env": {}
      }
    }
  }
  ```
