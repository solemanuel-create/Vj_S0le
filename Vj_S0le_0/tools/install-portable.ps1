param(
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA "Programs\Vj_S0le_0"),
    [switch]$NoDesktopShortcut
)

$ErrorActionPreference = "Stop"
$packageDirectory = $PSScriptRoot
$executableName = "Vj_S0le_0.exe"
$sourceExecutable = Join-Path $packageDirectory $executableName
if (-not (Test-Path -LiteralPath $sourceExecutable -PathType Leaf)) {
    throw "Vj_S0le_0.exe was not found. Extract the complete ZIP before installing."
}

$installPath = [IO.Path]::GetFullPath($InstallDirectory)
$dataPath = Join-Path $env:LOCALAPPDATA "Vj_S0le_0"
New-Item -ItemType Directory -Path $installPath -Force | Out-Null
New-Item -ItemType Directory -Path $dataPath -Force | Out-Null

Get-ChildItem -LiteralPath $packageDirectory -Force |
    Where-Object { $_.Name -ne (Split-Path -Leaf $PSCommandPath) } |
    Copy-Item -Destination $installPath -Recurse -Force

if (-not $NoDesktopShortcut) {
    $desktopPath = [Environment]::GetFolderPath("Desktop")
    $shortcutPath = Join-Path $desktopPath "Vj S0le 0.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = Join-Path $installPath $executableName
    $shortcut.Arguments = "--data-dir `"$dataPath`""
    $shortcut.WorkingDirectory = $installPath
    $shortcut.IconLocation = Join-Path $installPath $executableName
    $shortcut.Save()
}

Write-Host "Installed to: $installPath"
Write-Host "Projects and logs: $dataPath"
if (-not $NoDesktopShortcut) { Write-Host "Desktop shortcut created." }
