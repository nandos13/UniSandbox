[![NuGet](https://img.shields.io/nuget/v/JakePerry.UniSandbox)](https://www.nuget.org/packages/JakePerry.UniSandbox)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/nandos13/UniSandbox/blob/main/LICENSE.md)
![Platform: Linux](https://img.shields.io/badge/platform-Linux-lightgrey)
[![AI-DECLARATION: copilot](https://img.shields.io/badge/䷼%20AI--DECLARATION-copilot-fee2e2?labelColor=fee2e2)](https://ai-declaration.md)

# UniSandbox

UniSandbox is a .NET command-line tool for authors of Unity packages. It checks that the packages you're developing compile in every Unity editor version you support, without a hand-maintained project for each version.

## How it works

- For each Unity editor version you list, UniSandbox generates a throwaway *sandbox* project, created by that editor itself. Sandboxes live in a gitignored folder in your repository and hold nothing you edit, so deleting one is always safe.
- The oldest editor version's sandbox references your package folders directly. Your edits show up immediately, and new `.meta` files are written in the oldest format.
- Every newer editor version's sandbox uses an immutable snapshot of each package, a `.tgz` archive rebuilt before each run. A newer editor therefore never writes `.meta` files into your repository, and it sees your packages the way your users do: read-only.
- A headless compile of each sandbox checks that everything builds, reading the result from the editor log.

## Installation

UniSandbox is a .NET tool. Install it as a local tool in your repository, so that everyone who clones the repository gets the same version. At your repository's root, run:

```bash
dotnet new tool-manifest
dotnet tool install JakePerry.UniSandbox
```

- Skip the first command if your repository already has a tool manifest, `dotnet-tools.json` or `.config/dotnet-tools.json`.
- Commit the manifest. After cloning the repository, run `dotnet tool restore` once, to install the version it names.
- Run UniSandbox as `dotnet unisandbox`, from anywhere in your repository.
- To move to a newer version, run `dotnet tool update JakePerry.UniSandbox`, and commit the manifest.

## Configuration

UniSandbox reads a `unisandbox.json` file, usually at your repository's root. It looks in the current folder, then in each parent folder.

```jsonc
{
  "editors": ["6000.0", "6000.5"],              // major.minor versions, or exact versions such as "6000.0.85f2"
  "packages": ["UnityPackage", "TestHarness"],  // package folders, relative to this file
  "sandboxDir": "Sandboxes",                    // optional; this is the default
  "runTests": true                              // optional; this is the default
}
```

- A major.minor version, such as `6000.0`, uses the newest installed Unity editor of that version. An exact version, such as `6000.0.85f2`, pins one.
- Comments and trailing commas are allowed.
- Add the sandbox folder to your `.gitignore`. UniSandbox warns you if git doesn't ignore it.
- If a package folder contains the sandbox folder, as with a package at your repository's root, end the sandbox folder's name with `~`, such as `Sandboxes~`, so that Unity editors ignore it.
- `"runTests": false` makes `check` only compile, unless you run it with `--tests`.

## Usage

Run each command as `dotnet unisandbox <command>`. Where a command takes versions, give the major.minor versions of editors in your config, such as `6000.5`. Every command accepts `--config <path>` to use a specific config file.

### `list [--all] [--verbose]`

Shows the configured Unity editors and packages, and reports any problem with the config. Without a config file, or with `--all`, it lists every Unity editor installed through Unity Hub. With `--verbose`, it also shows each editor's folder and compiler paths.

### `create [version…]`

Creates each sandbox, or refreshes it if it exists, and imports your packages into it. Without any versions, it covers every editor in your config, oldest first.

- It warns you about any file in your packages that has no `.meta` file, because a newer editor ignores such a file in its snapshot.
- Your packages' test assemblies are compiled too.
- It shows any compile errors, each once, at the path of the file in your package.
- It skips a sandbox that's open in a Unity editor.

### `open [version] [--live]`

Refreshes a sandbox, creating it if needed, and opens it in its Unity editor. Without a version, it opens the oldest editor's sandbox. It won't open a sandbox that's already open.

- With `--live`, a newer editor's sandbox uses your package folders directly instead of snapshots, so you can edit code that only that version compiles. That editor may write `.meta` files in its own format, so check for `.meta` changes before you commit. The next `open` or `create` without `--live` puts the snapshots back.
- Only one sandbox that uses your package folders can be open at a time.

### `check [version…] [--tests | --no-tests]`

Does what `create` does, runs your packages' EditMode tests in each sandbox, then shows whether each sandbox passed. It exits with code 0 only if every one did.

- A sandbox fails if your code doesn't compile in it, if a test fails, or if its snapshot has a file without a `.meta` file.
- It shows each failed test with its message, at the path of the file in your package.
- The tests run in the same Unity editor launch that compiles your code, so they add little more than their own running time. PlayMode tests aren't run.
- With `--no-tests`, it only compiles. With `--tests`, it runs the tests even if your config sets `"runTests": false`.
- A sandbox that's open in a Unity editor can't be checked, so the check doesn't pass. Name the other versions to check just those.
- It also shows any source generator or analyzer that failed, but doesn't fail the check for it, because the Unity editor logs these only when it recompiles. To catch a broken generator, use what it generates in code that must compile, such as a test package.

### In your IDE

Each sandbox includes the IDE integration packages bundled with its Unity editor, so your IDE gets project files. To work on your packages, open the solution in the oldest editor's sandbox, such as `Sandboxes/6000.0/6000.0.slnx`: its projects use your package folders directly. For code that only a newer editor compiles, run `open <version> --live`, then open the solution in that editor's sandbox.

## Requirements

- The .NET 10 SDK, or later.
- Linux. Windows and macOS support is planned.
- Unity editors installed through Unity Hub. UniSandbox has been tested with Unity editor versions 6000.0 and 6000.5.

## AI Declaration

This repository follows the [AI-DECLARATION.md](https://ai-declaration.md) convention. See [AI-DECLARATION.md](https://github.com/nandos13/UniSandbox/blob/main/AI-DECLARATION.md) for the models used and how AI was involved.

## License

UniSandbox is released under the [MIT License](https://github.com/nandos13/UniSandbox/blob/main/LICENSE.md). It includes third-party software, listed in [THIRD-PARTY-NOTICES.md](https://github.com/nandos13/UniSandbox/blob/main/THIRD-PARTY-NOTICES.md).

## Trademarks

UniSandbox is not sponsored by or affiliated with Unity Technologies or its affiliates. Unity and Unity Hub are trademarks or registered trademarks of Unity Technologies or its affiliates in the U.S. and elsewhere.
