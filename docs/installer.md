# Installing and updating Discfolio

A release of EliteLevel Discfolio contains one installer for each system, `SHA256SUMS.txt`, and the source archives GitHub attaches to a release. It does not contain a Velopack `*-full.nupkg` or a `releases.*.json` file. Those feed files are how Discfolio 0.6.2 finds an update, so the first release of this layout can still carry them once. That step is the bridge below. Later releases do not.

Velopack still does the install, the shortcuts, the Installed apps entry, and the uninstall. Discfolio decides when to look for a release, checks the published digest, and starts the installer. The Velopack sources are not forked. If a fork is ever required, it should be a private EliteLevelSoftware fork that keeps the upstream history, with the changes on a branch named `elitelevel`.

## Why the update is the installer

Velopack's GitHub source reads `releases.<channel>.json` from the files attached to a release, then downloads the full package named there. Putting those files on the release page would break the one-installer rule. Hosting them on a separate updates release would also mean the file the app applies is not the file a person downloads, so `SHA256SUMS.txt` would not cover it.

The installer on the release is already a complete package:

- Windows: Elite Level Installer. It embeds Velopack's `Setup.exe` and runs it with `--installto` and `--silent`. Just me, the default, installs to `%LocalAppData%\Programs\EliteLevelSoftware\Discfolio` and does not need an administrator. All users installs to `%ProgramFiles%\EliteLevelSoftware\Discfolio` and asks for an administrator. `vpk pack` cannot store that directory (velopack/velopack#1119). `--packAuthors "Elite Level Software"` and `--shortcuts StartMenu,Desktop` put the shortcut in `Start Menu\Programs\Elite Level Software\`.
- macOS: the package Velopack builds, renamed `Discfolio-<version>-macOS-AppleSilicon.pkg`. Installer.app offers Just me and All users. Just me is the default and installs for the current user with no administrator. All users installs for the computer. A silent update uses `installer -pkg … -target CurrentUserHomeDirectory`, or `-target /` when the running app is already outside the home directory.
- Linux: the AppImage Velopack builds. The update replaces that file in place and starts it again.

Silent Setup does not start the app, so Elite Level Installer starts `current\Discfolio.exe` after Setup exits. On an upgrade, Setup replaces the existing directory for the same pack id `Discfolio`. It does not run `Update.exe --uninstall`.

The app calls `VelopackApp.Build().Run()` first so Setup's install and uninstall hooks exit cleanly. Automatic apply of a local package is off. The check in Settings is the only thing that downloads an update.

## Windows installer

`src/EliteLevel.Installer` is the window. Another app can reuse it by replacing `installer.json` (app name, pack id, publisher, company folder, main executable) and embedding that app's `Setup.exe` at publish time with `/p:SetupExe=`.

The window uses Design System v3. `Themes/EliteLevel.Theme.axaml` is that theme, copied as generated. Discfolio's own window is not reskinned here. The installer footer is the version and the credit, read from the assembly:

`Discfolio v<version> · by Elite Level Software`

`--silent` installs without the window, for the current user. `--all-users` selects All users. `--install-dir "<folder>"` installs into that exact folder instead of the default. `--relaunch` starts the app. `--wait-pid <id>` waits for that process to leave before Setup replaces its files.

## Choosing where to install

The window shows the install location under Just me and All users. Change location opens a folder picker. The chosen folder is a root: the app goes in `<chosen>\EliteLevelSoftware\<App>`, for example `D:\Apps\EliteLevelSoftware\Discfolio`. If the chosen folder is already named `EliteLevelSoftware`, the app goes directly inside it. Putting the app in its own subfolder means the chosen folder never mixes with other files, and uninstalling only ever removes that subfolder. Use default restores the standard location.

Before Setup starts, the installer compares the free space on the chosen drive with about 1.4 times the size of the installer, and stops with a message that names the drive and points to Change location. If Velopack Setup itself reports a full drive, the same pointer is added and the window offers Try again. A custom location also keeps Setup's scratch files in `<chosen>\EliteLevelSoftware\.setup-temp-<App>` until the install ends, so a full system drive does not stop an install to another drive. The installer program itself still unpacks a small runtime to `%TEMP%` first.

Velopack does the rest from the chosen folder. `Update.exe` and `current` sit there, the Start Menu folder Elite Level Software and the Desktop shortcut point at it, and the Installed apps entry records it as `InstallLocation`, so Uninstall works from Installed apps. Settings, cache and logs do not move. They stay in the Folders below.

An update runs the installer for the release with `--silent --relaunch`. When the running app is outside the default folders, the update adds `--install-dir` with that folder, so it is replaced in place and stays on its drive. The check at the top of this section runs again for the update.

## Folders

`EliteLevel.Paths` returns Config, Cache, Logs, and Documents for one company and one application. Discfolio uses company `EliteLevelSoftware` and application `Discfolio`.

| | Config | Cache | Logs | Documents |
|---|---|---|---|---|
| Windows | `%AppData%\EliteLevelSoftware\Discfolio` | `%LocalAppData%\EliteLevelSoftware\Discfolio\Cache` | `%LocalAppData%\EliteLevelSoftware\Discfolio\Logs` | `Documents\EliteLevelSoftware\Discfolio` |
| macOS | `~/Library/Application Support/EliteLevelSoftware/Discfolio` | `~/Library/Caches/EliteLevelSoftware/Discfolio` | `~/Library/Logs/EliteLevelSoftware/Discfolio` | `~/Documents/EliteLevelSoftware/Discfolio` |
| Linux | `$XDG_CONFIG_HOME` or `~/.config/EliteLevelSoftware/Discfolio` | `$XDG_CACHE_HOME` or `~/.cache/EliteLevelSoftware/Discfolio` | `$XDG_DATA_HOME` or `~/.local/share/EliteLevelSoftware/Discfolio/logs` | `~/Documents/EliteLevelSoftware/Discfolio` |

The program files are separate from these folders. On Windows they live in `%LocalAppData%\Programs\EliteLevelSoftware\Discfolio`.

The first launch copies settings, the library cache, and logs out of `%AppData%\EliteLevel\Discfolio` (on macOS and Linux, the same `EliteLevel/Discfolio` folder under the roaming data directory). The copy writes a marker in the new folder. After three successful launches from the new location, that old folder is deleted. Each of those launches is counted in the logs folder, and the removal is written to `install-relocation.log`. A launch that is still running from `%LocalAppData%\Discfolio` does not count.

## Moving an existing Windows install

Discfolio 0.6.2 is installed in `%LocalAppData%\Discfolio`. A normal Velopack update stays in that folder. After this build is running there, the next ordinary start moves it:

1. Copy the folder, including `Update.exe`, `current`, and `packages`, to `%LocalAppData%\Programs\EliteLevelSoftware\Discfolio`. A partial copy is simply copied again.
2. Point the Desktop shortcut at the new `current\Discfolio.exe`. Move a Start Menu shortcut that sits directly in Programs into `Programs\Elite Level Software\`.
3. Rewrite the existing Installed apps key `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Discfolio` so InstallLocation, DisplayIcon, UninstallString, and QuietUninstallString refer to the new folder. The key is not removed. The new UninstallString names the new `Update.exe`. That string is not executed during the move.
4. Start the new `Discfolio.exe`. The old folder is still there.
5. After that process is running, delete `%LocalAppData%\Discfolio` and only that directory. The log and the phase file are `%LocalAppData%\EliteLevelSoftware\Discfolio\Logs\install-relocation.log` and `install-relocation.json`.

The old `Update.exe --uninstall` is never run. Both copies share one Installed apps key, so an uninstall from the old updater would remove the key and could delete whichever directory the key currently names.

If the process is interrupted, the next start repeats the unfinished step. The old folder is deleted only after the phase is `copied` or `launched`, the new `Update.exe` and `current\Discfolio.exe` exist, and the running process is the new one.

## The bridge

Discfolio 0.6.2 only looks at `releases.win-x64-stable.json` (or the prerelease and the other system names) on this repository. Velopack 1.2.161 reads the first page of releases, ten of them, and merges every feed file it finds. A release with no feed file is skipped.

`.github/workflows/velopack-bridge.yml` is manual. Run it once against the tag of the first release that contains this build, after `SHA256SUMS.txt` is attached. It packs with Velopack 1.2.161 and uploads only the full package and `releases.*.json` for Windows, Linux, and macOS. It does not upload another installer and it does not run an uninstall.

People on 0.6.2 then install this build into `%LocalAppData%\Discfolio`. The next start moves that install as above. From then on, the app downloads the installer from later releases and checks `SHA256SUMS.txt`.

The feed stays visible only while that release is among the ten most recently published. After ten newer releases, a 0.6.2 install no longer sees it and has to be updated by downloading the installer. Do not delete the feed files from the bridge release before that. This limit is part of the plan.

## What is still open

- The macOS package is unsigned, so Gatekeeper asks before it opens.
- Elite Level Installer is a self-contained app with Setup embedded in it, so the Windows download is larger than Setup alone.
- All users on Windows still registers the uninstall entry for the account that approved the administrator prompt, because that is the entry Velopack writes.
