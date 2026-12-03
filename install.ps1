<#
.SYNOPSIS
    Builds ggInk and installs it for the current user (no admin rights needed).

.DESCRIPTION
    1. Builds src\ppInk.csproj (Release, x64) with Visual Studio's MSBuild; the output lands in ppInk\.
    2. Closes a running ggInk (or an older ppInk).
    3. Copies ppInk\ to the install folder. Your config.ini, pens.ini and hotkeys.ini are kept; options
       added since your config.ini was written are appended to it with their default values.
       Settings from an older ppInk install (%LOCALAPPDATA%\Programs\ppInk) are carried over once.
    4. Creates a Start Menu shortcut "ggInk" and removes the old "ppInk" one.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File install.ps1
    powershell -ExecutionPolicy Bypass -File install.ps1 -Launch -Desktop
    powershell -ExecutionPolicy Bypass -File install.ps1 -SkipBuild -InstallDir D:\Tools\ggInk
#>
[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\ggInk'),
    [string]$MSBuild,          # path to MSBuild.exe; found with vswhere when omitted
    [switch]$SkipBuild,        # install the last build in ppInk\ as is
    [switch]$Desktop,          # also put a shortcut on the desktop
    [switch]$Launch            # start ggInk when done
)

$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$dist = Join-Path $repo 'ppInk'
$userIni = 'config.ini', 'pens.ini', 'hotkeys.ini'

function Find-MSBuild {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $found = & $vswhere -latest -prerelease -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found) { return $found }
    }
    $cmd = Get-Command MSBuild.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw "MSBuild not found. Install Visual Studio (or Build Tools) with the .NET desktop workload, or pass -MSBuild <path to MSBuild.exe>."
}

# Appends to $target the "Key = value" lines of $source whose key $target does not have yet,
# with the comment lines just above them, so options added in a new version appear in an old config.
function Merge-IniKeys([string]$source, [string]$target) {
    $keyOf = { param($l) if ($l -match '^\s*([^#;=\s][^=]*?)\s*=') { $matches[1].ToUpperInvariant() } }
    $have = @{}
    foreach ($l in [IO.File]::ReadAllLines($target)) { $k = & $keyOf $l; if ($k) { $have[$k] = $true } }
    $add = New-Object System.Collections.Generic.List[string]
    $comments = New-Object System.Collections.Generic.List[string]
    foreach ($l in [IO.File]::ReadAllLines($source)) {
        if ($l -match '^\s*[#;]') { $comments.Add($l); continue }
        $k = & $keyOf $l
        if ($k -and -not $have.ContainsKey($k)) {
            $add.AddRange($comments); $add.Add($l); $have[$k] = $true
            Write-Host "  + $($l.Trim())"
        }
        $comments.Clear()
    }
    if ($add.Count) {
        $text = [IO.File]::ReadAllText($target)
        if ($text.Length -and -not $text.EndsWith("`n")) { $text += "`r`n" }
        $text += "`r`n" + ($add -join "`r`n") + "`r`n"
        [IO.File]::WriteAllText($target, $text, (New-Object Text.UTF8Encoding($false)))
    }
}

# ---- 1. build ----------------------------------------------------------------------------------
if (-not $SkipBuild) {
    if (-not $MSBuild) { $MSBuild = Find-MSBuild }
    Write-Host "Building with $MSBuild"
    & $MSBuild (Join-Path $repo 'src\ppInk.csproj') -nologo -v:m -p:Configuration=Release -p:Platform=x64 "-p:ReferencePath=$dist" -p:PostBuildEvent=
    if ($LASTEXITCODE -ne 0) { throw "Build failed (MSBuild exit code $LASTEXITCODE)." }
}
if (-not (Test-Path (Join-Path $dist 'ggInk.exe'))) { throw "No ggInk.exe in $($dist): build first (run without -SkipBuild)." }

# ---- 2. close the running app -------------------------------------------------------------------
$running = Get-Process ggInk, ppInk -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Closing the running $($running[0].Name) (unsaved drawings are lost)"
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
}

# ---- 3. copy files --------------------------------------------------------------------------------
$oldInstall = Join-Path $env:LOCALAPPDATA 'Programs\ppInk'
New-Item -ItemType Directory -Force $InstallDir | Out-Null
foreach ($ini in $userIni) {
    $dst = Join-Path $InstallDir $ini
    $old = Join-Path $oldInstall $ini
    if (-not (Test-Path $dst) -and (Test-Path $old)) {
        Copy-Item $old $dst
        Write-Host "Carried over $ini from the old ppInk install"
    }
}

Write-Host "Installing to $InstallDir"
$distFull = (Resolve-Path $dist).Path.TrimEnd('\')
foreach ($f in Get-ChildItem $dist -Recurse -File) {
    $rel = $f.FullName.Substring($distFull.Length + 1)
    $dst = Join-Path $InstallDir $rel
    if (($userIni -contains $rel) -and (Test-Path $dst)) {
        Merge-IniKeys $f.FullName $dst       # keep the user's values, add the new keys
        continue
    }
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    # a just-closed ggInk can hold its DLLs for a moment after the process is gone: retry briefly
    for ($try = 1; ; $try++) {
        try { Copy-Item $f.FullName $dst -Force; break }
        catch { if ($try -ge 10) { throw }; Start-Sleep -Milliseconds 500 }
    }
}
# the executable used to be called ppInk.exe
Remove-Item (Join-Path $InstallDir 'ppInk.exe'), (Join-Path $InstallDir 'ppInk.exe.config'), (Join-Path $InstallDir 'ppInk.pdb') -ErrorAction SilentlyContinue

# ---- 4. shortcuts -----------------------------------------------------------------------------------
$exe = Join-Path $InstallDir 'ggInk.exe'
$shell = New-Object -ComObject WScript.Shell
$startMenu = [Environment]::GetFolderPath('Programs')
$places = @($startMenu)
if ($Desktop) { $places += [Environment]::GetFolderPath('Desktop') }
foreach ($dir in $places) {
    $lnk = $shell.CreateShortcut((Join-Path $dir 'ggInk.lnk'))
    $lnk.TargetPath = $exe
    $lnk.WorkingDirectory = $InstallDir
    $lnk.Description = 'ggInk - draw on the screen'
    $lnk.Save()
}
Remove-Item (Join-Path $startMenu 'ppInk.lnk') -ErrorAction SilentlyContinue

Write-Host "ggInk installed: $exe"
if ((Test-Path $oldInstall) -and ($oldInstall -ne $InstallDir)) {
    Write-Host "The old ppInk folder is still at $oldInstall; delete it once ggInk works for you."
}
if ($Launch) { Start-Process $exe -WorkingDirectory $InstallDir }
