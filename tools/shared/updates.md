# Desktop updates

The first installer with this feature must be installed manually. Source builds, unpacked previews and older releases have no automatic migration. Each installed editor checks its own repository on startup and every six hours until it finds an offer. A click starts the download. The next click requests normal project closure. Cancelling a save prompt cancels installation.

## Release checklist

1. Keep the existing public key in `editions/<Edition>/update.pub`. The installer build embeds this file. A missing key disables checks. The signing account holds the private key outside the repository in `%LOCALAPPDATA%\EditorReleaseKeys\<Edition>.dpapi`, protected by Windows for the current user. Protect the account and only sign trusted builds. The initial installer still needs a trusted distribution channel. These signatures do not provide Windows Authenticode or SmartScreen reputation.
2. Finish the version's section in `RELEASE_NOTES.md` first: the build takes the file along and **What's new** shows that section. Without one it shows the last release. Then build the product's own NSIS installer. Use increasing three-part versions. Stable accepts plain numbers and Dev accepts `-preview` or `-dev`, optionally followed by a numeric revision such as `-dev.2`. Changing the suffix alone does not advance the revision. Finish any EXE signing before generating the feed.
3. From the repository root run the matching command with the actual tag and installer path. Use PowerShell 7.4 or later.

```powershell
./tools/shared/update-feed.ps1 -Edition ExtronStudio -Tag v0.5.2-dev.2 -Setup ./build/Installer/Extron-GUI-Studio-Setup-0.5.2-dev.2.exe
./tools/shared/update-feed.ps1 -Edition Jilo -Tag v0.1.0-dev.1 -Setup ./build/Installer/Jilo-Setup-0.1.0-dev.1.exe
```

4. Set `EDITOR_TEST_FEED` to the absolute path of the generated `updates/<Edition>/dev.json` next to the installer and run the corresponding Editor.Tests.exe with `--updates` for a Dev build. This feeds the signed file and real installer bytes into the client locally. Run `./tools/shared/test-update.ps1 -MakeNSIS <path-to-makensis.exe>` for the separate installation and rollback fixture.
5. With the owner's release approval, publish the exact EXE under its version tag in the product repository. Verify the asset first. Then replace only the matching `dev.json` or `stable.json` asset under the fixed release tag `updates` in that same repository. Keep the feed release out of Latest. The client constructs the URL from the product repository and the signed tag. For instance Jilo reads `https://github.com/Jilo-App/jilo/releases/download/updates/dev.json`.
6. Test a real transition from the previous installed version in a disposable Windows profile. Verify a cancelled save, saved tabs, keyboard shortcuts, launch, installed version, uninstall and a failing upgrade. The helper backs up application files, shortcut files and uninstall metadata before invoking NSIS. Recovery after power loss or a crash on first launch is not covered.

## Key custody

Use `-Initialize` only once for a new edition. Both existing editions already have public keys. Before losing access to this Windows profile, export each key to a protected offline location with a strong password, for example `./tools/shared/update-feed.ps1 -Edition Jilo -BackupFile E:\offline\Jilo.pem`. Keep the password separately. The DPAPI files alone are not portable. Never upload private keys. If access is lost without a backup, existing clients cannot trust a replacement key without a fresh manual installation.

## Jilo download notice for the first release

Install this version once using Jilo Setup. For later releases, click the download icon beside the version at the bottom left of the Home page, keep working while Jilo downloads the installer, then click **Update** again to restart. Save your projects when prompted. **Cancel** keeps your work open. Builds launched from a ZIP or from source still require manual updates.
