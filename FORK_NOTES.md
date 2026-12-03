# ggInk fork — working notes

## What this is
- `gabrielfunkglop/ggInk` is a fork of **ppInk** (`pubpub-zz/ppInk`), itself derived from gInk.
  On-screen annotation tool for Windows (mouse / pen with pressure / touch).
- At clone time (2026-12-02) the fork was **identical to upstream** (0 ahead / 0 behind),
  version **1.9.100** (`src/Properties/AssemblyInfo.cs`). Root namespace is still `gInk`; exe is `ggInk.exe` (AssemblyName; the project file is still `ppInk.csproj`).

## Git setup
- Default branch: `master` (not `main`).
- `origin`   → https://github.com/gabrielfunkglop/ggInk.git (our fork, push here)
- `upstream` → https://github.com/pubpub-zz/ppInk.git (fetch-only in practice)
- Sync with upstream: `git fetch upstream && git merge upstream/master`
- Machine-specific notes (local paths, tools) go in `LOCAL_NOTES.md`, excluded via `.git/info/exclude` and never committed.

## Layout
| Path | What |
|---|---|
| `ppInk.sln`, `src/ppInk.csproj` | Old-style (non-SDK) C# WinForms project, .NET Framework **4.8**, C# 6+ syntax |
| `src/` | All source + embedded images/icons (`.png`, `.ico`, `.resx`) |
| `ppInk/` | **Runtime/distribution folder and build output** (`OutputPath=..\ppink\`). Holds third-party DLLs, ini configs, `lang/*.txt` translations, cliparts. The built `ggInk.exe` lands here (git-ignored). |
| `packages/` | NuGet (packages.config) — git-ignored, not restored; build uses the DLL copies in `ppInk/` instead |
| `extra_doc/` | Docs for a "simplified" variant |
| `changelog.txt`, `readme.md` | Upstream changelog and the (long) user manual |

## Code map (≈25k lines of C#)
- `Program.cs` — entry. Pre-loads local `microsoft.ink.dll` (workaround for the Win 24H2 Microsoft.Ink regression), **single-instance check** (2nd launch exits silently), config-folder prep (`-c <folder>`), creates `CallForm` + `Root`.
- `Root.cs` (~3k) — central app state: pens (`MaxPenCount=20`), tools, settings load/save from ini files, tray icon, hotkeys. Also `Tools`, `Filling`, `ClipArtData`, `globalRoot` helpers.
- `FormCollection.cs` (~8.4k, biggest) — the toolbar + ink collection overlay: tool handling, mouse/stylus events, shapes, text, snapshots, pages.
- `FormDisplay.cs` — transparent overlay that renders strokes.
- `FormOptions.cs` — options dialog (tabs for pens, hotkeys, video, etc.).
- `APIRest.cs` — embedded HTTP REST API (`HttpListener`), see `ppInk/httpRequests.md`.
- `Local.cs` — i18n loader for `ppInk/lang/*.txt`.
- `Hotkey.cs`, `HotkeyInputBox.cs` — global hotkeys.
- `PenModifyDlg`, `ColorPickerDlg` (Cyotek), `ArrowSelDlg`, `ImageLister` (cliparts), `zoomForm`, `CallForm` (floating launcher), `FormInput` (text entry).
- `Apng/` — animated PNG decoding for cliparts. `TinyJson.cs` — minimal JSON for the API.
- Deps: `Microsoft.Ink.dll` (Tablet PC ink), SharpDX + GameOverlay (Direct2D overlay), Cyotek ColorPicker.
- Commit message convention upstream: `FIX:`, `ENH:`, `NEW:`, `ROB:`, `DOC:`, `LANG:`, `REL:`.

## Building (verified 2026-12-02)
`dotnet msbuild` **fails** (MSB3822/3823: binary .resx resources need System.Resources.Extensions),
and the in-box .NET Framework MSBuild 4.0 fails (C# 5 compiler, no `$""`). Use **Visual Studio 2022 MSBuild**
(locate it with `vswhere -latest -find MSBuild\**\Bin\MSBuild.exe`):

```powershell
& "<VS install dir>\MSBuild\Current\Bin\MSBuild.exe" src\ppInk.csproj -nologo -v:m -p:Configuration=Release -p:Platform=x64 "-p:ReferencePath=$PWD\ppInk" -p:PostBuildEvent=
git checkout -- src/BuildTimestamp.cs
```
- Output: `ppInk\ggInk.exe`.
- `ReferencePath=ppInk` lets SharpDX/GameOverlay resolve from `ppInk\` since `packages\` is not restored.
- `PostBuildEvent=` skips `buildSimplifiedVersion.bat` (which rebuilds a "small" variant into `ppinks\`).
- The PreBuildEvent rewrites the tracked `src/BuildTimestamp.cs` on every build — revert it, don't commit it.
- Note: in `ppInk.sln`, solution config `Release|x64` maps to project `Debug|x64`; build the csproj directly for a real Release.

## Tests
`tests/ppInk.Tests` is a dependency-free console runner (no NuGet) for the form-independent modules:
`IniFile`, `Settings`, `HotkeyDetector`/`HotkeyMap`, `ToolState`, `UndoHistory`, `ShapeTool`,
`StrokeInfo`, and the click tools (`PolyLineTool`, `ClipArtTool`, `PatternLineTool`, `TextTool`). Build ppInk first, then:

```powershell
& "<VS install dir>\MSBuild\Current\Bin\MSBuild.exe" tests\ppInk.Tests\ppInk.Tests.csproj -nologo -v:m
tests\bin\ppInk.Tests.exe   # exit code 0 = all passed
```

## Installing
Run `install.cmd` (or `powershell -ExecutionPolicy Bypass -File install.ps1`) from the repo root. It builds
Release x64 (MSBuild found with vswhere, or `-MSBuild <path>`), closes a running ggInk/ppInk, copies `ppInk\` to
`%LOCALAPPDATA%\Programs\ggInk` and creates the Start Menu shortcut `ggInk`. Options: `-SkipBuild`, `-InstallDir`,
`-Desktop`, `-Launch`. Afterwards revert `src/BuildTimestamp.cs` (see Building).
- Portable app: config ini files live next to the exe. The installer keeps an existing `config.ini`/`pens.ini`/`hotkeys.ini`
  and appends keys added since (with their default values), so new options show up in an old config. It carries the
  ini files over once from an older `%LOCALAPPDATA%\Programs\ppInk` install and removes the old `ppInk` shortcut.
- Single-instance: a second launch exits silently, which is why the installer closes the running app first.
- Known upstream issue: Windows 24H2+ Microsoft.Ink regression → `ppInk\install_microsoft_ink_dll.bat` (admin).
