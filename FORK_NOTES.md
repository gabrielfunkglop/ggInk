# ggInk fork — working notes

## What this is
- `gabrielfunkglop/ggInk` is a fork of **ppInk** (`pubpub-zz/ppInk`), itself derived from gInk.
  On-screen annotation tool for Windows (mouse / pen with pressure / touch).
- At clone time (2026-12-02) the fork was **identical to upstream** (0 ahead / 0 behind),
  version **1.9.100** (`src/Properties/AssemblyInfo.cs`). Root namespace is still `gInk`; exe is `ggInk.exe` (AssemblyName; the project file is still `ppInk.csproj`).

## What ggInk changes from ppInk
- **Look:** dark theme, redrawn toolbar, tray and pen icons, hover and pressed states, group dividers.
- **Toolbar:** save, open and page buttons grouped in a "More" (…) menu (Options > Toolbar, or `Toolbar_MoreMenu`).
- **Options:** split into tabs, resizable, scrolls at small sizes; toolbar buttons are picked with tiles.
- **Floating button:** right-click menu for size, opacity, position lock, edge snapping (`Window_POS`).
- **Drawing:** overlay redraw rate (`Redraw_Fps`); measures while drawing are off by default; moving a single
  stroke follows the magnet (Ctrl+Shift suspends it, as for lines).
- **Text and tags:** the default colours chosen in Options are used and saved (`Text_Default_Color`,
  `Number_Default_Color`, as A,R,G,B; A = 0 means the pen's colour). Upstream has the pickers only.
- **Pages:** each page has its own undo; a page that can not be saved is not cleared.
- **REST:** `/Options` opens the Options window.
- **Languages:** every file is complete. Lines under "added for ggInk" are machine translated and not yet
  checked by native speakers.
- **Install:** `install.cmd` / `install.ps1`; the program is `ggInk.exe`.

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
- `Root.cs` (~1.4k) — central app state: pens (`MaxPenCount=20`), tray icon, hotkey registration. Also `Tools`, `Filling`, `ClipArtData`, `globalRoot` helpers.
- `Settings.cs`, `RootSettings.cs`, `IniFile.cs` — every ini key is declared once in `RootSettings.cs`, for both reading and
  saving. Saving only rewrites lines that exist, so a new key must also be added to `ppInk/config.ini` and `ppInk/defaults.ini`.
- `FormCollection.cs` (~6.1k, biggest) — the toolbar + ink collection overlay: tool handling, mouse/stylus events, snapshots.
  Its other parts: `.Commands` (one method per action), `.Strokes` (creating strokes), `.Transform` (nearest stroke, magnet,
  scale, rotate), `.Measure`, `.Video` (OBS, FFmpeg), `.Files` (strokes files).
- `AppCommands.cs` — the actions shared by toolbar, hotkeys and REST API.
- `HotkeyMap.cs` — table of all named hotkeys, and the press / long-press detector.
- `ToolState.cs` — selected tool, filling, and the temporary Alt command.
- `ShapeTools.cs`, `ClickTools.cs` — line/rect/oval/arrow; polyline, clip art, patterns, text and tags.
- `InkDocument.cs` — undo history, pages, autosave.
- `StrokeInfo.cs` — typed access to the data attached to a stroke.
- `Theme.cs`, `ToolbarIcons.cs`, `OptionsUI.cs` — dark theme, icon fitting, animated option controls.
- `FormDisplay.cs` — transparent overlay that renders strokes.
- `FormOptions.cs` — options dialog (tabs for pens, hotkeys, video, etc.).
- `APIRest.cs` — embedded HTTP REST API (`HttpListener`), see `ppInk/httpRequests.md`.
- `Local.cs` — i18n loader for `ppInk/lang/*.txt`. A new caption needs a field here and a line in `en-us.txt`
  (also embedded in the exe); the other languages fall back to English.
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
`StrokeInfo`, `InkDocument` (pages), the click tools (`PolyLineTool`, `ClipArtTool`, `PatternLineTool`, `TextTool`),
and the shipped ini and language files. GitHub Actions runs them on every push. Build ppInk first, then:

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
- Releases: pushing a tag `v*` makes GitHub Actions build a zip and attach it to a **draft** release.
  Before publishing one, check the licence of Segoe Fluent Icons (Microsoft): `tools/make_art.py` draws the toolbar
  images from that font. Microsoft's Fluent UI System Icons (MIT) would be a replacement. Also set a ggInk version
  in `AssemblyInfo.cs`, which still says upstream's 1.9.100.
- Known upstream issue: Windows 24H2+ Microsoft.Ink regression → `ppInk\install_microsoft_ink_dll.bat` (admin).
