# UniSandbox

A developer tool for authors of Unity packages that must work in several Unity editor versions.
For each configured editor version it generates a throwaway Unity project, a *sandbox*, and points it
at the packages under development. It then checks, headlessly, that everything compiles in every
editor. It is a .NET command-line tool, and runs outside Unity.

- **`README.md` describes each command and the config file.** This file holds what a contributor
  needs beyond that: why the design is as it is, how to test it, and what experiments showed about
  Unity editors.
- **The tool is project-agnostic.** It never names a consumer: everything project-specific lives in
  one config file, `unisandbox.json`, in the consuming repo.
- **It runs on Linux only, so far.** On other OSes it says so and exits with code 1. See
  [Porting to Windows and macOS](#porting-to-windows-and-macos).

---

## Repository layout

| Path | Purpose |
| --- | --- |
| `UniSandbox.slnx` | The solution. |
| `Directory.Build.props` | Settings shared by every project: `Nullable`, `EnforceCodeStyleInBuild` and `EnableNETAnalyzers`. |
| `src/UniSandbox/` | The tool: a console app packed as a .NET tool, with the command name `unisandbox`. It targets `net10.0` with `RollForward=Major`, so it also runs on later .NET versions without a rebuild. |
| `tests/UniSandbox.Tests/` | NUnit tests. They reach the tool's `internal` types through `InternalsVisibleTo`. |
| `.github/workflows/release.yml` | Publishes the tool to nuget.org when a tag such as `v0.1.0` is pushed: it runs the tests, packs with the tag's version rather than the project file's `<Version>`, and pushes through nuget.org's trusted publishing, so no API key is stored. The trusted publishing policy names this file, so renaming it stops publishing. |
| `README.md` | The user documentation, the GitHub landing page, and the package's page on nuget.org, which is why its links to files in the repo are absolute URLs. See [Public docs](#public-docs-and-unity-trademarks). |
| `LICENSE.md` | The MIT licence. |
| `THIRD-PARTY-NOTICES.md` | The licence of each third-party library that ships in the tool package: System.CommandLine. Update it when one is added, removed or relicensed. |
| `AI-DECLARATION.md` | How AI was used to build the tool, in the [AI-DECLARATION.md](https://ai-declaration.md) format. Update it when that changes. Its `level` is also on the badge at the top of `README.md`. |

### Code

| File | Contents |
| --- | --- |
| `Program.cs` | The root command: creates the shared `--config` option and adds each command. |
| `ListCommand.cs`, `CreateCommand.cs`, `OpenCommand.cs`, `CheckCommand.cs` | One command each. |
| `CommandHelpers.cs` | What several commands share: loading the config, finding installs, selecting editors by major.minor version, deciding whether a sandbox can be refreshed now, the git warning, and showing a path relative to the current folder. |
| `SandboxBuilder.cs` | Prepares a sandbox (creates it if needed, sets its manifest, packs its snapshots) and runs its headless import, with its EditMode tests if asked, returning a `SandboxReport`. |
| `TestRun.cs` | Reads a test run's NUnit results file: the counts, and each failed test (`TestFailure`) with its message and the first stack frame that has a file. |
| `SandboxManifest.cs` | Edits a sandbox's `Packages/manifest.json` through `JsonNode`, keeping every entry the tool doesn't own. |
| `PackageSnapshot.cs` | Packs a package's snapshot, lists its assets without a `.meta`, and maps a path in the package cache back to the package's own folder. |
| `SandboxLock.cs` | Whether an editor has a sandbox open. |
| `EditorProcess.cs` | Runs an editor in batch mode, or launches it with its window. |
| `EditorLog.cs` | Reads an editor log: the package manager's error report, a compile failure, and compiler messages (`CompilerMessage`). |
| `EditorDiscovery.cs` | Finds the editors installed through the Hub. |
| `EditorInstall.cs` | An install's paths. Discovery fills in every one, so this is where each OS's folder layout lives. |
| `EditorCompiler.cs` | An editor's bundled compiler and .NET runtime, with their versions. |
| `BundledPackages.cs` | The package versions an editor bundles. |
| `UnityVersion.cs`, `UnityMajorMinor.cs`, `UnityReleaseType.cs` | Exact versions such as `6000.0.85f2`, and major.minor versions such as `6000.0`. Only the release types `a`, `b`, `f` and `p` parse, so a China build's `c1` suffix doesn't. |
| `ConfigFile.cs` | `unisandbox.json` as written. `Load` rewrites System.Text.Json's errors in the config's own terms, such as `Unknown key "editor".`, keeping their location. |
| `ResolvedConfig.cs` | The config resolved against the installed editors (`ConfiguredEditor`, `ConfiguredPackage`), with every problem in a list rather than thrown. |
| `UnityAssetNames.cs` | The file and folder names the editor ignores on import. |
| `Git.cs` | Whether git ignores a folder: `null` outside a repo, or without git. |

---

## Building and testing

```bash
dotnet build
dotnet test
dotnet run --project src/UniSandbox -- list
```

The unit tests never run an editor. Whatever needs one is checked by hand, as below, in a scratch
consumer folder outside this repo. Each editor run takes 8–35 seconds.

### The tool package

Pack it into a scratch folder and install it as a local tool in another, never in this repo. Give each
pack a throwaway pre-release version, and remove the package from the global NuGet cache afterwards.
NuGet caches a package by ID and version, so a repeated `0.1.0` silently installs the old build, and
a cached local `0.1.0` would shadow the real `0.1.0` from nuget.org.

```bash
# SCRATCH is a scratch folder, such as the session scratchpad
V=0.1.0-local.$(date +%s)
dotnet pack src/UniSandbox -p:Version=$V -o "$SCRATCH/nupkg"
cd "$SCRATCH/consumer"
dotnet new tool-manifest
dotnet tool install JakePerry.UniSandbox --add-source "$SCRATCH/nupkg" --version $V
dotnet unisandbox list
rm -rf ~/.nuget/packages/jakeperry.unisandbox
```

`unzip -l` on the `.nupkg` should show `README.md` and `THIRD-PARTY-NOTICES.md` at its root, and the
tool under `tools/net10.0/any/`.

### Discovery and the config

To test discovery against a fake Hub, point `HOME` and `XDG_CONFIG_HOME` at scratch folders and run
the built app (`src/UniSandbox/bin/Debug/net10.0/UniSandbox`) directly. `dotnet run` would restore
into the fake `HOME`.

To test the config, make a scratch consumer folder holding a `unisandbox.json` and a few package
folders, each with a `package.json`. Run the built app from a subfolder, which also tests the
upward search, and with `--config` for broken variants. For a package at the repo's root, use
`"packages": ["."]` with `"sandboxDir": "Sandboxes~"`.

### `create`

Give those packages an asmdef and a `.cs` file each; one should reference the other. Configure two
editors. In the primary sandbox, check:

- `Packages/manifest.json` and `packages-lock.json` (`"source": "local"`);
- the new `.meta` files in the package folders;
- `Library/ScriptAssemblies/`;
- the generated `.slnx` and `.csproj` files;
- `Logs/unisandbox-*.log`.

In the other sandbox, check:

- `Snapshots/*.tgz`, with `tar tzvf`;
- `"source": "local-tarball"` in `packages-lock.json`, and the package under `Library/PackageCache/`;
- that the package folders gained no files. Compare a `find -printf '%p %s %T@\n'` listing taken
  before and after;
- that a rerun says each package is unchanged, and keeps the same cache folder;
- that a `.cs` file added without a `.meta`, followed by `create <newer version>`, gives the warning.

Run it a second time to test the refresh path. To test the error report, remove `version` from a
`package.json`: the editor rejects it and exits with code 1.

### `open`

It opens editor windows on the user's screen, so ask first. Use a scratch config with its own
`sandboxDir`, passed with `--config`, so that `open` also has to create the sandbox. Then check:

- that the editor runs in its own session: `ps -o pid,sid,tty` shows its own PID as SID, and `?`;
- that a second `open`, `create`, and `open <newer version> --live` follow
  [the commands' rules](#rules-the-commands-follow);
- with `--live`: the lock file's `"source": "local"`, a `.csproj` per package defining
  `UNITY_<newer version>_OR_NEWER`, and a `diff -r` of the package folders against a copy;
- that a later plain `open` gives `"source": "local-tarball"` again.

`lsof -t <sandbox>/Temp/UnityLockfile` gives the editor's PID. **Close a test editor with
`kill -9`.** A plain `kill` (SIGTERM) runs its crash handler, which can open the Bug Reporter.

### `check`

Give a package a `Tests/` asmdef with the `UNITY_INCLUDE_TESTS` define constraint, so that
`Library/ScriptAssemblies/` should get its DLL in every sandbox. Then check:

- a clean run: every editor passes, with exit code 0;
- a syntax error in a package: every editor fails, with the error shown at the package's own path,
  and exit code 1;
- an error inside `#if UNITY_<newer version>_OR_NEWER`: only that editor fails;
- a new file without a `.meta`, with `check <newer version>` alone: that editor fails;
- a sandbox that's open: hold the lock with `flock` on its `Temp/UnityLockfile`, rather than opening
  an editor;
- a source generator that always throws: the primary shows the CS8785 warning, and `Results:` says
  `passed, with warnings; see above`, with exit code 0. Build it against a
  `Microsoft.CodeAnalysis.CSharp` no newer than the oldest editor's Roslyn, and give its DLL a
  `.meta` with the `RoslynAnalyzer` label and every platform turned off.

- a failing test, and one that throws: every editor fails, with each test's message at the
  package's own path, and exit code 1. An ignored test shows as skipped;
- `--no-tests`, and a config with `"runTests": false`: `tests not run`; that config with `--tests`
  runs them; both flags together are a usage error;
- a project with no tests: `passed, no tests`.

Run some of these from a subfolder, such as a package's `Runtime/`: each error's path should be
relative to it.

---

## Design

The decisions behind the tool. Discuss a change to any of them with the maintainer first: most
change what users get, and the config is part of the tool's public interface.

### Sandboxes

- **Generated on demand and gitignored,** at `<sandboxDir>/<major.minor>/`, `Sandboxes` by default.
  Nothing editable ever lives in a sandbox, so deleting one is always safe, and the tool never
  deletes one. Naming by major.minor version keeps a sandbox's path, and any IDE setting that points at it,
  across patch upgrades.
- **A thin shell.** The editor's own `-createProject` builds it, so its built-in module list suits
  that editor; the lists differ between editors. The tool then edits only `Packages/manifest.json`,
  and keeps every entry it doesn't own.
- **Both IDE packages,** `com.unity.ide.visualstudio` and `com.unity.ide.rider`, at the versions the
  editor bundles, so no network is needed.
  - `-createProject` adds no IDE package, and without one no IDE gets project files.
  - Each package generates project files only when its IDE is the user's chosen one, so they don't
    conflict. Together they cover VS Code, Visual Studio and Rider, as Unity's own templates do.
  - The accepted downside: they bring in `com.unity.test-framework` and NUnit, which could hide a
    package's undeclared dependency on them.
- **Every configured package is listed under `"testables"`,** so that its test assemblies compile in
  every editor, and an opened sandbox shows its tests in the Test Runner. Without it, a package's
  tests aren't compiled, even from a live folder.
- **Throwaway test files can go in a sandbox's own `Assets/` folder.** `Assembly-CSharp` references
  every auto-referenced assembly, so they're in scope of a package's source generator.

### The `.meta` problem: the primary and snapshots

A package referenced by a local `file:` folder path is mutable, so the editor writes `.meta` files into
it. Newer editors can serialise those files differently: they add new fields, and in particular they
rewrite the per-platform list in a DLL's `PluginImporter` section. **The goal is that only the oldest
supported editor's format is ever committed.**

- **The oldest configured editor's sandbox, the *primary*,** references each package folder
  **live**, e.g. `"file:../../../UnityPackage"`, relative to its `Packages/` folder. Edits show up
  immediately, and new files get their `.meta` in the oldest format.
- **Every other sandbox** references an **immutable snapshot** of each package: a `.tgz` the tool
  rebuilds before each run, referenced as `"file:../Snapshots/<name>.tgz"`. The editor extracts a
  tarball into the project's own package cache and treats it as immutable, so a newer editor can't
  write into the repo at all.
- **Bonuses:**
  - The other sandboxes test what users actually get: an immutable package, where a missing `.meta`
    shows as a warning, and analyzers load from the package cache, as from a git install.
  - Editors can run side by side, because only the primary writes to the repo.
- **Cost:** the other sandboxes don't update live. A refresh repacks their snapshots.
- **There's deliberately no config key to choose the primary.** A committed key is easy to commit by
  accident after a temporary switch, and it would affect everyone who clones the repo.
- **Instead, `open <version> --live` points a newer editor's sandbox at the live folders** for one
  session. It's for code behind a version gate, such as `#if UNITY_6000_5_OR_NEWER`, which needs
  that editor's defines in the IDE. A snapshot can't serve: its editor compiles its own copy under
  `Library/PackageCache/`, so edits made there are lost. `--live` warns every time that the editor
  may write `.meta` files in its own format, and the next refresh without it puts the snapshots back.
- **If a newer editor's `.meta` ever gets committed,** fix its contents but keep the GUID: asmdefs and
  analyzers are referenced by GUID.

### Snapshots

- **One set per sandbox,** in `<sandbox>/Snapshots/`. Refreshing one sandbox never changes a package
  under another editor that's open.
- **Contents:** every file in the package folder, as the primary sees it. Two exceptions: names
  starting with `.` (the editor ignores them, and this keeps out a `.git` folder), and the sandbox
  folder. `~` folders such as `Samples~` stay. Only files are packed, under npm's `package/` root.
- **Format:** ustar, so that the same files always give the same bytes. A path too long for ustar
  (about 255 characters) falls back to Pax: .NET's `TarWriter` names each Pax header after the
  process ID, so a Pax entry differs on every run. Every entry has npm's fixed modification time,
  1985-10-26 08:15 UTC, owner 0, and mode 644, or 755 for an executable file.
- **Replaced only when its bytes change.** It's written to `<name>.tgz.new`, then moved over the old
  file, or deleted if the two are identical. An unchanged snapshot keeps the editor's cache folder,
  so nothing is unpacked or recompiled.
- **Missing `.meta` files:** before packing, the tool lists each file and folder the editor would
  import that has no `.meta` file, and warns. The editor ignores such an asset in a snapshot, and
  `check` fails that editor.
- **Unused snapshots are deleted:** a refresh deletes every file in `Snapshots/` that isn't a
  configured package's snapshot.

### Rules the commands follow

- **Sandboxes are always refreshed oldest first,** whatever order the versions are given in, so that
  the primary's import writes any new `.meta` files before the other sandboxes' snapshots are
  packed.
- **A primary that fails before compiling,** such as on a package error, stops `create` and `check`:
  the same error would follow in every sandbox. A compile error or a failing test doesn't stop them,
  because the import still writes the `.meta` files.
- **Only `check` runs tests.** `create` and `open` only import. `check` runs the EditMode tests
  unless the config's `"runTests": false` or `--no-tests` turns them off; `--tests` turns them on
  whatever the config says.
- **An open sandbox is never touched.** `create` and `check` skip it, and `open` refuses it. The
  same goes for the primary while another sandbox is open with the live package folders: only one
  editor at a time may have them.
- **A skip doesn't change `create`'s exit code, but fails `check`,** so that `check`'s 0 always
  means every selected editor passed.
- **A refresh removes every `file:` dependency and `"testables"` name** that isn't a configured
  package, so a package dropped from the config leaves the sandbox.
- **The editor's own output is dropped.** Its logs, `<sandbox>/Logs/unisandbox-*.log`, hold all of
  it except the batch-mode abort message.

### How `check` decides

It passes or fails an editor only on what gives the same answer on every run: the exit code, the
log's compile errors (of any ID, so an analyzer's own errors count), the failed tests in the NUnit
results file, and the tool's own scan for missing `.meta` files in a snapshot. A test counts as long
as the consumer's tests are deterministic. Generator and analyzer failures (CS8784, CS8785, CS8032 and
AD0001) are shown, and the editor's result says `passed, with warnings`, but they don't fail it,
because the log shows one only in the primary, and only on a run that recompiles; see
[Compiling](#compiling). The reliable check is a consumer's test-harness package that uses what its
generator produces: a broken generator then shows up as a compile error.

### The config

- **Relative paths in it resolve from its own folder,** wherever the tool runs from.
- **Strict.** Keys are case-sensitive, and an unknown key is an error, so a typo can't pass silently.
- **Each major.minor version may appear only once,** an exact version's included, because sandbox
  folders are named by it.
- **Every problem is reported together,** then the tool exits with code 1. `list` first shows
  everything it could resolve, with `?` for the gaps; the other commands refuse to run.
- **A package folder may not contain the sandbox folder,** or the primary would import the sandboxes
  as part of the package. It may when a folder between them has a name the editor ignores, starting
  with `.` or ending with `~`.
- **Machine-specific settings,** such as the Hub's install location, are found automatically. There's
  no override.
- **`"runTests"` covers the tests `check` can run,** EditMode tests only for now. PlayMode tests would
  get a key of their own, so that its meaning never changes.

---

## Unity editor facts

Found by experiment on Linux, with 6000.0.85f2 and 6000.5.6f1 unless a section says otherwise. Other
versions may differ.

### Unity Hub

- **Editors** install to `~/Unity/Hub/Editor/<version>/Editor/Unity` by default.
- **Each version folder** holds `Editor/`, `metadata.hub.json` and `modules.json`. The metadata gives
  a product name such as `"Unity 6.0"` but not the full version, so the folder's name is the
  version. A folder without `Editor/Unity` is an incomplete install.
- **The Hub's config** is in `~/.config/unityhub/`, all lowercase, or under `$XDG_CONFIG_HOME` if
  that's set. The Hub's own strings, from `strings` on its binary in `/usr/lib/unityhub/`, describe
  these files:
  - `secondaryInstallPath.json`, the "editor install root override", is a JSON string. `""` means
    the default root.
  - `editors-v2.json` holds the "manually located editors": those added with the Hub's *Locate*
    button. Empty, it's `{"schema_version":"v2","data":[]}`.
  - `excludedEditorFolders.json` holds the "install folders hidden from the scan". Empty, it's
    `{"schema_version":"1","data":[]}`.

### Compilers

With `Data` = `<version>/Editor/Data`:

| Editor | `csc.dll` under `Data/` | Roslyn (informational version) | Runtime |
| --- | --- | --- | --- |
| 2023.2.22f1 | `DotNetSdkRoslyn/` | `4.3.1-3.22526.13+41a5af9…` | 6.0.21 |
| 6000.0.85f2 | `DotNetSdkRoslyn/` | `4.3.1-3.22526.13+41a5af9…` | 6.0.21 |
| 6000.5.6f1 | `DotNetSdk/sdk/8.0.318/Roslyn/bincore/` | `4.10.0-3.25064.8+85262f5…` | 8.0.21 |

- `unisandbox list --verbose` prints each editor's `csc.dll` and `dotnet` paths.
- The runtime is `Data/NetCoreRuntime/dotnet`. Its version is the folder name under
  `Data/NetCoreRuntime/shared/Microsoft.NETCore.App/`.
- 6000.5 also bundles a full SDK, whose host is `Data/DotNetSdk/dotnet` (8.0.21).
- `Microsoft.CodeAnalysis.CSharp.dll` sits beside `csc.dll`. Its informational version is the
  Roslyn version. `FileVersionInfo` reads it as `ProductVersion`, and returns nothing, without
  throwing, for a file that isn't an assembly.

### The Unity 6 manual

- ***Package types*** and ***Install a package from a local tarball file***:
  - a local tarball is extracted to the project's package cache and is immutable; a local folder is
    mutable;
  - `file:` paths may be absolute or relative to the project's `Packages/` folder, with forward
    slashes;
  - the tarball page names `npm pack` but doesn't describe the archive's layout;
  - in a git dependency, `?path=` comes before `#revision`.
- ***Reserved folder name reference:*** during import the editor ignores hidden folders, files and
  folders whose names start with `.` (except under `StreamingAssets`) or end with `~`, files and
  folders named `cvs`, and files with the extension `.tmp`.

### Headless runs

Every run used `-batchmode -nographics -quit -logFile <file>`.

- **Licensing works headlessly** with the Hub's sign-in: the editor starts its own
  `LicensingClient`. Every log says `[Licensing::Module] Error: Access token is unavailable; failed
  to update`, but the licence still resolves. That line is noise.
- **`-createProject <path>` works in one step.** It creates `Assets/` (empty),
  `Packages/manifest.json`, `packages-lock.json`, `ProjectSettings/`, `UserSettings/`, `Logs/` and
  `Library/`, with scripts compiled.
- **The manifest it writes is minimal:** `com.unity.multiplayer.center` and the built-in
  `com.unity.modules.*`. It has no IDE package, no `com.unity.test-framework`, no `com.unity.ugui`
  and no `com.unity.feature.development`. The module list differs between editors: compared with
  6000.0, 6000.5 adds `adaptiveperformance`, `physicscore2d` and `vectorgraphics`, and drops `vr`.
- **Each editor bundles certain package versions.** They're listed in
  `Data/Resources/PackageManager/Editor/manifest.json` (`version`, `minimumVersion` and
  `mustBeBundled`), and the `.tgz` files sit beside it. They differ by editor: 6000.0 bundles
  `com.unity.ide.visualstudio` 2.0.27, but 6000.5 bundles 2.0.26. So one pinned version wouldn't
  always be a bundled one.
- **A live `file:` folder package:**
  - a path relative to `Packages/` such as `file:../../probe` resolves;
  - the editor writes a `.meta` file for every file and subfolder, but not for the package root;
  - `packages-lock.json` records `"source": "local"`.
- **A tarball package:**
  - it **must** have npm's `package/` root folder. Without it, resolution fails with
    `An error occurred while resolving packages: Project has invalid dependencies:
    <name>: The file [/tmp/.tmp-…/package.json] cannot be found`;
  - ustar and Pax archives both work;
  - the editor unpacks it to `Library/PackageCache/<name>@<12 hex digits>/`, and the lock file
    records `"source": "local-tarball"`. The GUIDs come from the `.meta` files inside the archive,
    and the source folder is left untouched;
  - 6000.5 logs `Package '<name>' has been installed without a signature.`; that is informational;
  - an asset without a `.meta` file is skipped. The log says, several times: `Asset
    Packages/<name>/Runtime/Extra.cs has no meta file, but it's in an immutable folder. The asset
    will be ignored.`
- **A changed tarball at the same path is picked up when the editor next starts.** It unpacks to a
  new cache folder (the suffix changes, so it appears to be a hash of the contents), the old folder
  is removed, and the code recompiles. An untouched tarball keeps its cache folder, so snapshots
  don't need content-hashed names.
- **A `~` folder inside a live package is ignored.** With the package at the repo root and the
  sandboxes under `Sandboxes~/`, the editor wrote no `Sandboxes~.meta` and imported nothing from it.
  Every other file at the root, `unisandbox.json` included, gets a `.meta`.
- **A package resolution failure** exits with code 1 after about 3 seconds, and the log ends at the
  error. For a compile error, see [Compiling](#compiling).
- **Project files:** with `com.unity.ide.visualstudio` in the manifest, every headless start writes
  `<project folder>.slnx` (2.0.27 writes the new `.slnx` format) and a `.csproj` for each local
  package's assembly. That holds even with blank editor preferences, i.e. no external editor set
  (tested by pointing `XDG_DATA_HOME`, where the editor keeps its preferences, at a scratch folder).
  - Each `.csproj` lists the **live** package source by absolute path, so IDE edits land in the
    real package.
  - Registry and tarball packages get no `.csproj` by default.
  - The package's public `Microsoft.Unity.VisualStudio.Editor.ProjectGeneration` (`new
    ProjectGeneration().Sync()`, in the auto-referenced `Unity.VisualStudio.Editor` assembly) is
    available if generation ever needs forcing.
- **The IDE packages,** read from their sources:
  - **Project files come only from an IDE package.** The editor alone writes none, and a headless
    compile doesn't need them.
  - **Each generates only when it's the editor's current external code editor.**
    `com.unity.ide.visualstudio` handles Visual Studio and VS Code (`IsEnabled =>
    CodeEditor.CurrentEditor is VisualStudioEditor`), and `com.unity.ide.rider` handles Rider.
  - `com.unity.ide.visualstudio` depends on `com.unity.test-framework`, which brings
    `com.unity.ext.nunit`. `com.unity.ide.rider` depends on `com.unity.ext.nunit`.
  - Both are editor-only, and support Windows, macOS and Linux.

### Opening an editor

In batch mode, and with a window.

- **An open project is locked.** While a project is open, the editor holds an exclusive `flock` on
  `Temp/UnityLockfile` (`/proc/locks` shows `FLOCK ADVISORY WRITE`). The file stays behind after the
  editor exits, and after a failed batch-mode run, but unlocked. So only the lock tells. .NET's
  `FileShare.None` takes the same lock, so opening the file that way throws an `IOException`
  (`HResult` 11) while an editor has the project open.
- **Launching the editor directly, without the Hub,** works. Without the Hub's `-useHub` and
  `-hubIPC` arguments, the editor still connects to the `LicensingClient`, starting it if needed, and
  licenses.
- **The editor sends its own stdout and stderr to the `-logFile`.** With `-logFile`,
  `~/.config/unity3d/Editor.log` isn't written.
- **`GLib-GIO-CRITICAL … g_dbus_proxy_call_sync_internal` lines** fill an editor log with a window.
  Editors the Hub launches log them too, so they're noise.
- **Closing an editor:**
  - SIGTERM runs the editor's crash handler. Its log ends with a backtrace and `Exiting early due
    to double fault`, and the Bug Reporter may open;
  - SIGKILL doesn't, and the kernel releases the lock. The import workers and shader compilers exit
    within seconds.
- **The editor's Roslyn compiler server (`VBCSCompiler`) outlives it,** after a batch-mode run too,
  and exits on its own after about 10 minutes idle.
- **A log reused after a SIGKILL can contain NUL bytes,** so `grep` calls it binary. Use `grep -a`.
  .NET's `File.ReadLines` copes.

### Compiling

In batch mode, with 6000.0 using the live packages and 6000.5 the snapshots.

- **A compile error fails the run.** Both editors exit with code 1. The editor prints
  `Aborting batchmode due to failure:` and `Scripts have compiler errors.` on its own stdout, not
  in the log, and the log ends with `Scripts have compiler errors.`
- **The import finishes first:** a new file in the live package got its `.meta`, despite the error.
- **Each error is logged three times, and again on every run,** because a failed compile isn't
  cached. The format is `<path>(<line>,<column>): error CS1002: ; expected`:
  - for a live package, `<path>` is the file's absolute path in the repo;
  - for a snapshot, it's `Library/PackageCache/<name>@<suffix>/<path in the package>`, relative
    to the sandbox;
  - a diagnostic without a location starts the line, as in `warning CS8785: Generator
    'ThrowingGenerator' failed to generate source. …`.
- **Compilation shows in the log as Bee steps,** such as `[191/200 1s] Csc
  Library/Bee/artifacts/2400b0aE.dag/Example.Package.dll (+2 others)`.
- **The log doesn't reliably show warnings:**
  - an assembly that doesn't need recompiling logs nothing, so a rerun with no changes shows no
    warnings at all;
  - 6000.5 compiles a snapshot package with `-warn:0`, which turns off every warning, including a
    crashed generator's CS8785. It comes after the options from an `Assets/csc.rsp`, so one can't
    turn them back on;
  - 6000.5 has a build cache shared between projects: a new sandbox's first compile can be a
    `CacheHit`, which doesn't run the compiler.

  In the live primary, a generator that throws logs CS8785 once for each assembly it runs in, on a
  run that compiles them.
- **A package's tests compile only when it's listed under `"testables"`** in the manifest, for a
  live `file:` package as well as a snapshot. Without it, a `Tests/` assembly with the
  `UNITY_INCLUDE_TESTS` define constraint is imported but not compiled. `com.unity.test-framework`,
  which the IDE packages bring in, provides the test runner assemblies and NUnit.

### Running tests

In batch mode, with `-runTests -testPlatform EditMode -testResults <file>`, in sandboxes made by
the tool; 6000.0 with the live packages and 6000.5 with the snapshots.

- **Unity 6 includes the test framework** as a built-in package: `com.unity.test-framework` 1.6.0 in
  6000.0 and 1.7.0 in 6000.5, with `"source": "builtin"` in `packages-lock.json`.
- **Leave out `-quit`.** A `-runTests` run imports and compiles the project, runs the tests, then exits
  by itself. With `-quit`, the editor exits after the import, without running any tests or writing
  results.
- **The exit code is 0 when every test passes, or there are none, and 2 when one fails.** The log's
  last test line says so: `Test run completed. Exiting with code 2 (Failed). One or more tests
  failed.`, or `… (Ok). No tests were executed.`
- **A compile error ends the run as it ends an import:** exit code 1, the log ending with `Scripts
  have compiler errors.`, and no results file.
- **The results file is NUnit 3 XML.** `<test-run>` has `total`, `passed`, `failed` and `skipped`
  counts; an ignored test counts as `skipped`. Each `<test-case>` has a `fullname` and a `result`,
  and a failed one has a `<failure>` with a `<message>`, its lines indented two spaces, and a
  `<stack-trace>`.
- **A stack frame names a file as `in <path>:<line>`:** the absolute path for a live package, and
  `./Library/PackageCache/<name>@<suffix>/<path in the package>` for a snapshot. A frame without a
  file ends `in <hexadecimal ID>:0`.
- **Only the configured packages' tests run:** a package's tests are found only when it's listed
  under `"testables"`, and Unity's own packages aren't.
- **`-nographics` works** for EditMode tests.
- **It costs little:** about a second more than a plain import when nothing recompiles (7 seconds
  against 6 in 6000.0).

---

## Porting to Windows and macOS

Only Linux has been checked; everything here is unverified.

- **Where the Hub installs editors and keeps its config.** Strings in the Hub's Linux binary include
  `PROGRAMFILES`, `/Applications/Unity/Hub/Editor`, and the error "HOME (macOS/Linux) or
  APPDATA/USERPROFILE (Windows) is unset". So on Windows the default root is probably
  `%PROGRAMFILES%\Unity\Hub\Editor\`, with the Hub's config under `%APPDATA%`, and on macOS it's
  probably `/Applications/Unity/Hub/Editor`.
- **The layout inside an install:** probably `Editor\Unity.exe` and `dotnet.exe` on Windows; the app
  bundle's path to `Data/` on macOS; and on both, the name of the `unityaot-<os>` folder.
- **The Linux-only code:** `EditorDiscovery` (the roots, the config path, the executable and the
  `Data` folder), `EditorCompiler` (the `dotnet` file name), `EditorProcess.TryLaunch` (it uses
  `setsid`), the methods marked `[SupportedOSPlatform("linux")]` in `CommandHelpers` and
  `ListCommand`, and each command's `OperatingSystem.IsLinux()` check.
- **Also check** whether the editor locks `Temp/UnityLockfile` in a way that `SandboxLock` detects,
  and whether its log has the same lines as on Linux.

## Unverified

When an item is settled, move the answer into the sections above, and remove it here.

1. A headless player build needs a build script inside the project. The tool could drop one into
   each sandbox's `Assets/`.
2. The Hub's other editor lists, which discovery ignores, because no sample entry has been seen:
   - the format of an entry in `editors-v2.json` (the Locate list) and in
     `excludedEditorFolders.json`. To get a sample, Locate an editor or hide a folder in the Hub;
   - the format of a non-empty `secondaryInstallPath.json`;
   - whether the Hub still scans the default root once a secondary root is set. UniSandbox scans
     both.
3. Whether an editor that's already open notices a changed tarball.

---

## Public docs and Unity trademarks

The *Guidelines for Using Unity Trademarks* (unity.com/legal/branding-trademarks, v4.2) apply to
everything published: the README, the nuget.org listing, the GitHub repo description and the tool's
own help text.

- **Describing the tool is allowed**, e.g. "compatible with Unity software", provided that:
  - the statement is true and accurate;
  - Unity trademarks are no more prominent than UniSandbox's own name;
  - nothing suggests an affiliation with, or endorsement, sponsorship or approval by, Unity.
- **Use "Unity" only as an adjective, and unaltered:** "Unity editor", "Unity packages",
  "Unity software". Never abbreviated or possessive, so published text says neither "UPM" nor
  "Unity's". Never part of a compound name.
- **No Unity logos.**
- **Published materials carry the trademark notice.** The README's, which lists each Unity mark it
  uses:

  > UniSandbox is not sponsored by or affiliated with Unity Technologies or its affiliates. Unity and
  > Unity Hub are trademarks or registered trademarks of Unity Technologies or its affiliates in the
  > U.S. and elsewhere.

The README is user documentation, kept brief. It describes only what's built; add usage to it as
features land.

---

## Conventions

### Code

- **Formatting:** `.editorconfig` at the repo root is the authority, and
  `dotnet_sort_system_directives_first = false` is deliberate. Where it says nothing, match the
  surrounding code. Line endings are LF everywhere, enforced by `.gitattributes`.
- **Encoding:** UTF-8 without a BOM. `dotnet new` templates add one, so strip it.
- **Namespaces:** block-scoped, not file-scoped. Everything is in `UniSandbox`, and the tests are in
  `UniSandbox.Tests`.
- **Types and `new`:** explicit types rather than `var`, with target-typed `new()`.
- **Fields:** instance fields are `m_camelCase`.
- **Visibility:** every type is `internal`, so there's no public API, and no XML doc comments. Test
  fixtures are `internal sealed`; NUnit finds them.
- **Commands:** each lives in a static `<Name>Command` class whose `Create(configOption)` returns the
  `Command`. The action is a nested method of `Create`. The shared `--config` option is created
  once in `Program.cs` and passed in, and code that several commands share goes in
  `CommandHelpers`.
- **A helper that serves only one method is a nested method** (a local function), declared at the
  bottom of that method, after its last statement. Make it `static`, and pass values in as
  parameters rather than capturing locals: a captured local is read when the nested method runs, so
  changing it before or after the call silently changes what the method sees. A helper meant for
  several callers is a private method from the start.
- **OS-specific code** is marked `[SupportedOSPlatform("linux")]`. Callers check
  `OperatingSystem.IsLinux()` first, and analyzer CA1416 enforces it. The analyzer doesn't carry
  that check into lambdas, so a lambda that touches a Linux-only type warns even after the check.
  Use a loop there instead.
- **Tests:** named `Method_Behaviour`. One `[TestCase]` per input, rather than loops inside a test.
- **JSON:** System.Text.Json, through a source-generated `JsonSerializerContext` whose
  `[JsonSourceGenerationOptions]` holds the options. Give an optional key a nullable type, and apply
  its default after loading: the generated code assigns every `init` property, so a missing key
  overwrites a property initializer with `null`.

### Comments

- **Comments are rare.** Well-named code is the primary documentation.
- **Write an inline comment only when the code** is hard for a competent reader to follow, does
  something important a reader wouldn't expect, such as an ordering constraint, or works around a
  bug or limitation. Such a comment explains *why*, never *what*. For a workaround, say, in the
  present tense, what breaks if the code is "simplified".
- **Describe the code as it is now.** No "used to…" or "previously…", no commented-out code, no
  `// TODO`, and no file headers or licence banners. History belongs in source control.
- **Tool directives,** such as `#pragma warning`, aren't comments for these rules. Use them as needed.

### Existing code

- **Don't restyle existing code just to fit these rules.** Code you write or rewrite follows them;
  code you only touch keeps its style.
- **Don't delete or trim a comment just because these rules wouldn't call for it.** When a change
  makes a comment wrong, correct it, or remove only the wrong part. Comments on deleted code go with
  it.

### Command-line text

The tool's public surface is its help text, its output and its exit codes. The trademark rules in
[Public docs](#public-docs-and-unity-trademarks) apply to all of it.

- **Progress and results go to stdout; errors, warnings and config problems go to stderr.**
- **A message about one sandbox starts with its major.minor version,** as in `6000.0: importing
  packages`. A warning adds `warning:` after it, as in `6000.5: warning: …`. A warning about no
  particular sandbox starts with `Warning:`.
- **Each sandbox's messages start after a blank line.** Detail lines under a message are indented
  four spaces, and the items under a heading such as `Problems:` or `Results:`, two. A long list
  stops at a limit, with `and N more`.
- **A message gives its reason after ", because",** as in `skipped, because its sandbox is open in
  an editor`, and says what to do when there's a fix: `Delete it, then try again.` A failure ends
  with `Its log: <path>`, or `Its results: <path>` for failed tests.
- **A path is shown relative to the current folder,** so that a terminal can open it, with any
  location after it as `(line,column)` or `(line)`, counted from 1:
  `Runtime/Greeting.cs(5,48): error CS1002`.
  Two exceptions: a log's path is shown in full, and `list`'s tables show paths relative to the
  config's folder, as the config gives them.
- **The exit code is 0 for success and 1 for any failure.** There are no others.
- **Help descriptions are full sentences.** An argument's description gives an example, such as
  `6000.5`, and says what happens without it.

### The repository

- **No temporary files in the repository.** Probes, logs, scripts, notes, scratch consumers and the
  sandboxes they generate belong in a scratch folder outside it, such as the session scratchpad.
- **Commit messages:** a short imperative or noun subject, with no prefixes, scopes or trailers.
