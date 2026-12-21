# CLAUDE.md

## What this is

**ggInk**: Gabriel's fork (`gabrielfunkglop/ggInk`) of **ppInk** (`pubpub-zz/ppInk`, itself from gInk), an
on-screen annotation tool for Windows (mouse, pen with pressure, touch). C# WinForms, .NET Framework 4.8.
Read **`FORK_NOTES.md`** first: it has the layout, code map and build details. `LOCAL_NOTES.md` has
this machine's paths and is git-excluded; never commit it.

## Build

`dotnet msbuild` and the in-box .NET Framework MSBuild both fail. Use VS 2022 MSBuild (path in `LOCAL_NOTES.md`):

```powershell
& "F:\Visual Studio\Community\MSBuild\Current\Bin\MSBuild.exe" src\ppInk.csproj -nologo -v:m -p:Configuration=Release -p:Platform=x64 "-p:ReferencePath=$PWD\ppInk" -p:PostBuildEvent=
git checkout -- src/BuildTimestamp.cs
```

Output: `ppInk\ggInk.exe`. Always revert `src/BuildTimestamp.cs` after a build. Install with `install.ps1` / `install.cmd`.
Tests live in `tests/ppInk.Tests`; GitHub Actions (`.github/workflows/build.yml`) builds and runs them on Windows.

## Code map (short; full version in FORK_NOTES.md)

- `src/Root.cs`: app state, pens, settings (ini), tray, hotkeys
- `src/FormCollection.cs` (~6.1k lines) and `FormCollection.*.cs`: toolbar and ink overlay, tools, input events
- `src/FormDisplay.cs`: stroke rendering overlay; `src/FormOptions.cs`: options dialog
- `src/APIRest.cs`: local HTTP API (`ppInk/httpRequests.md`)
- `ppInk/`: runtime folder and build output (DLLs, ini, `lang/*.txt`)

## Git

- Default branch is **`master`**, not `main`. `origin` = the fork (push here), `upstream` = pubpub-zz/ppInk (fetch only).
- Commit prefixes follow upstream: `FIX:`, `ENH:`, `NEW:`, `ROB:`, `DOC:`, `LANG:`, `REL:`, plus `REF:`/`UI:` used in the fork.
- `readme.md` and `changelog.txt` are upstream's. Fork-specific docs go in `FORK_NOTES.md`.
