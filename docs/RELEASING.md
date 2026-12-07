# Releasing EliteLevel Discfolio

The tag workflow builds the app, packs it with Velopack 1.2.161, and publishes a GitHub release. Do the steps below on `main` after the version you want is merged.

1. Set `<Version>` in `Directory.Build.props` to `X.Y.Z`.
2. Add a `CHANGELOG.md` section headed `## X.Y.Z`. That section is the What's new text. The Windows pack also stores it in the nupkg used only by the bridge workflow.
3. Commit those changes.
4. Tag `vX.Y.Z` and push the tag.

```text
git tag vX.Y.Z
git push origin vX.Y.Z
```

Pushing the tag starts `.github/workflows/release.yml`. It tests, builds the installers, and creates the GitHub release with `GITHUB_TOKEN`. After the installers are uploaded, the workflow writes `SHA256SUMS.txt` from their digests, attaches it, and fills the Checksums block in the release notes.

A prerelease tag has a hyphen after the version, for example `v0.4.0-beta.1`. The changelog heading must be `## 0.4.0-beta.1`. That tag is uploaded as a GitHub pre-release. Any other `v*` tag is stable. The in-app check uses the latest stable release unless Settings selects prerelease.

## What a release contains

The files a person downloads are:

- `Discfolio-<version>-Windows-Setup.exe`
- `Discfolio-<version>-macOS-AppleSilicon.pkg`
- `Discfolio-<version>-Linux-x64.AppImage`
- `SHA256SUMS.txt`

`<version>` is the tag without the leading `v`, for example `0.6.2`. GitHub also attaches the source zip and tarball. The release does not contain `*-full.nupkg`, `releases.*.json`, a portable zip, or a delta package.

Windows is Elite Level Installer. `vpk pack` builds Velopack's `Setup.exe` with `--packAuthors "Elite Level Software"` and `--shortcuts StartMenu,Desktop`. The installer embeds that Setup and is the file on the release. Just me, the default, installs to `%LocalAppData%\Programs\EliteLevelSoftware\Discfolio` with no administrator. All users installs to `%ProgramFiles%\EliteLevelSoftware\Discfolio`. The macOS file is the package Velopack builds, renamed, then adjusted so Installer.app offers Just me and All users. Just me does not need an administrator. The Linux file is the AppImage Velopack builds, renamed. Linux is best-effort and does not fail the workflow. macOS is required. The hosted runner has no Apple Developer identity, so the package is unsigned.

`SHA256SUMS.txt` lists the installers that were uploaded, under the names above. It is written from the GitHub asset digests. It does not list itself or the source archives.

The release notes start with a download link for each system, then What's new from the changelog, then a collapsed Checksums block.

CI on a pull request builds the branded installer on Windows and runs the install and relocation smoke tests. It also packs the Linux AppImage and does not upload it. The macOS pack runs only from a workflow dispatch.

## The one bridge release

Discfolio 0.6.2 can only update from `releases.<channel>.json` and a full nupkg on this repository. Velopack 1.2.161 looks at the first ten releases. After this layout is tagged and `SHA256SUMS.txt` is attached, run `.github/workflows/velopack-bridge.yml` once for that tag. It uploads only the full package and the releases index for Windows, Linux, and macOS.

People on 0.6.2 then install this build into `%LocalAppData%\Discfolio`. The next start moves that folder. Later tags do not run the bridge, and their releases must not contain the feed files. The details and the ten-release limit are in [installer.md](installer.md).

## Updates

The installed app reads the public GitHub releases for `EliteLevelSoftware/EliteLevelDiscfolio`. It downloads the installer for this system and checks `SHA256SUMS.txt`. Users do not need a token.

A private repository is an override. Set the update source in Settings, and provide a token with the `DISCFOLIO_UPDATE_TOKEN` environment variable or with `UpdateToken` in the user settings file. Neither value is part of the build.
