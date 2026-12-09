# Installs the current Velopack layout, runs the relocation, then installs with the branded installer.
# The legacy Update.exe is never started with --uninstall.
$ErrorActionPreference = "Stop"
$setup = $args[0]
$installer = $args[1]
if (-not (Test-Path $setup) -or -not (Test-Path $installer)) {
  throw "usage: smoke-windows.ps1 <Setup.exe> <EliteLevel.Installer.exe>"
}

$local = [Environment]::GetFolderPath("LocalApplicationData")
$roaming = [Environment]::GetFolderPath("ApplicationData")
$programs = [Environment]::GetFolderPath("Programs")
$desktop = [Environment]::GetFolderPath("Desktop")
$legacy = Join-Path $local "Discfolio"
$destination = Join-Path $local "Programs\EliteLevelSoftware\Discfolio"
$legacyData = Join-Path $roaming "EliteLevel\Discfolio"
$newConfig = Join-Path $roaming "EliteLevelSoftware\Discfolio"
$logs = Join-Path $local "EliteLevelSoftware\Discfolio\Logs"
$menuFolder = Join-Path $programs "Elite Level Software"
$rootLink = Join-Path $programs "EliteLevel Discfolio.lnk"
$folderLink = Join-Path $menuFolder "EliteLevel Discfolio.lnk"
$desktopLink = Join-Path $desktop "EliteLevel Discfolio.lnk"
$custom = Join-Path ([IO.Path]::GetTempPath()) "elitelevel-smoke\EliteLevelSoftware\Discfolio"
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Discfolio"

function Remove-Tree([string]$path) {
  if (-not (Test-Path $path)) { return }
  for ($attempt = 0; $attempt -lt 8; $attempt++) {
    try {
      Remove-Item $path -Recurse -Force -ErrorAction Stop
      return
    } catch {
      Start-Sleep -Milliseconds 400
    }
  }
}

function Invoke-Native([string]$file, [string[]]$arguments) {
  $proc = Start-Process -FilePath $file -ArgumentList $arguments -PassThru -Wait
  if ($null -eq $proc.ExitCode -or $proc.ExitCode -ne 0) {
    throw "$file exited $($proc.ExitCode)"
  }
}

function Clear-Install {
  # Do not run %LocalAppData%\Discfolio\Update.exe --uninstall. Both installs share one registry key.
  Remove-Tree $legacy
  $update = Join-Path $destination "Update.exe"
  if (Test-Path $update) {
    Invoke-Native $update @("--uninstall", "--silent")
  }
  Remove-Tree $destination
  if (Test-Path $uninstallKey) { Remove-Item $uninstallKey -Recurse -Force }
  foreach ($link in @($rootLink, $folderLink, $desktopLink)) {
    if (Test-Path $link) { Remove-Item $link -Force }
  }
}

function Assert-Path([string]$path) {
  if (-not (Test-Path $path)) { throw "missing $path" }
}

function Assert-Gone([string]$path) {
  if (Test-Path $path) { throw "still present $path" }
}

try {
  Clear-Install

  Invoke-Native $setup @("--silent", "--installto", $legacy)
  Assert-Path (Join-Path $legacy "Update.exe")
  Assert-Path (Join-Path $legacy "current\Discfolio.exe")

  New-Item -ItemType Directory -Force (Join-Path $legacyData "cache") | Out-Null
  Set-Content -Path (Join-Path $legacyData "settings.json") -Value '{"Recent":[{"Title":"Kept"}]}'
  Set-Content -Path (Join-Path $legacyData "cache\art.bin") -Value "art"
  Set-Content -Path (Join-Path $legacyData "session.log") -Value "opened"

  $shell = New-Object -ComObject WScript.Shell
  $link = $shell.CreateShortcut($rootLink)
  $link.TargetPath = Join-Path $legacy "current\Discfolio.exe"
  $link.WorkingDirectory = Join-Path $legacy "current"
  $link.Save()

  $app = Join-Path $legacy "current\Discfolio.exe"
  $proc = Start-Process -FilePath $app -ArgumentList "--elitelevel-no-ui" -PassThru -Wait
  if ($proc.ExitCode -ne 0) { throw "relocation exited $($proc.ExitCode)" }

  $statePath = Join-Path $logs "install-relocation.json"
  $deadline = (Get-Date).AddMinutes(3)
  do {
    Start-Sleep -Seconds 2
    $ready = (Test-Path $statePath) -and ((Get-Content -Raw $statePath) -match '"phase"\s*:\s*"complete"') -and -not (Test-Path $legacy)
  } while (-not $ready -and (Get-Date) -lt $deadline)
  if (-not $ready) { throw "relocation did not finish" }

  Assert-Path (Join-Path $destination "Update.exe")
  Assert-Path (Join-Path $destination "current\Discfolio.exe")
  Assert-Gone $legacy
  Assert-Gone $rootLink
  Assert-Path $folderLink
  Assert-Path $desktopLink
  $kept = Get-Content -Raw (Join-Path $newConfig "settings.json")
  if ($kept -notmatch "Kept") { throw "settings were not migrated" }
  Assert-Path (Join-Path $local "EliteLevelSoftware\Discfolio\Cache\art.bin")
  Assert-Path (Join-Path $logs "session.log")
  Assert-Path (Join-Path $logs "install-relocation.log")
  if ((Get-Content -Raw (Join-Path $logs "install-relocation.log")) -notmatch "legacy Update.exe is not started") {
    throw "relocation log does not record that Update.exe was left alone"
  }
  Assert-Path (Join-Path $legacyData "settings.json")

  $reg = Get-ItemProperty $uninstallKey
  if ($reg.InstallLocation.TrimEnd('\') -ne $destination.TrimEnd('\')) { throw "InstallLocation is $($reg.InstallLocation)" }
  if ($reg.UninstallString -notlike "*$destination*Update.exe*") { throw "UninstallString is $($reg.UninstallString)" }
  if ($reg.Publisher -ne "Elite Level Software") { throw "Publisher is $($reg.Publisher)" }

  Invoke-Native (Join-Path $destination "Update.exe") @("--uninstall", "--silent")
  Assert-Gone $destination
  Assert-Gone $uninstallKey
  Assert-Gone $folderLink

  Invoke-Native $installer @("--silent")
  Assert-Path (Join-Path $destination "current\Discfolio.exe")
  Assert-Path $folderLink
  Assert-Path $desktopLink
  $reg = Get-ItemProperty $uninstallKey
  if ($reg.InstallLocation.TrimEnd('\') -ne $destination.TrimEnd('\')) { throw "installer registry is $($reg.InstallLocation)" }

  Invoke-Native (Join-Path $destination "Update.exe") @("--uninstall", "--silent")
  Assert-Gone $destination
  Assert-Gone $uninstallKey
  Assert-Gone $folderLink
  Assert-Gone $desktopLink

  # A custom location: Setup, the shortcut and the Installed apps entry all follow the chosen folder.
  Invoke-Native $installer @("--silent", "--install-dir", $custom)
  Assert-Path (Join-Path $custom "Update.exe")
  Assert-Path (Join-Path $custom "current\Discfolio.exe")
  Assert-Path $folderLink
  Assert-Gone $destination
  $reg = Get-ItemProperty $uninstallKey
  if ($reg.InstallLocation.TrimEnd('\') -ne $custom.TrimEnd('\')) { throw "custom registry is $($reg.InstallLocation)" }
  if ($shell.CreateShortcut($folderLink).TargetPath -ne (Join-Path $custom "current\Discfolio.exe")) { throw "the Start Menu shortcut does not point at the custom folder" }
  Assert-Gone (Join-Path (Split-Path $custom -Parent) ".setup-temp-Discfolio")

  Invoke-Native $installer @("--silent", "--install-dir", $custom)
  Assert-Path (Join-Path $custom "current\Discfolio.exe")

  Invoke-Native (Join-Path $custom "Update.exe") @("--uninstall", "--silent")
  Assert-Gone (Join-Path $custom "current")
  Assert-Gone $uninstallKey
  Assert-Gone $folderLink
}
finally {
  $customUpdate = Join-Path $custom "Update.exe"
  if (Test-Path $customUpdate) {
    try { Invoke-Native $customUpdate @("--uninstall", "--silent") } catch { }
  }
  Remove-Tree (Split-Path $custom -Parent)
  $update = Join-Path $destination "Update.exe"
  if (Test-Path $update) {
    try { Invoke-Native $update @("--uninstall", "--silent") } catch { }
  }
  Remove-Tree $legacy
  Remove-Tree $destination
  if (Test-Path $uninstallKey) { Remove-Item $uninstallKey -Recurse -Force -ErrorAction SilentlyContinue }
}
