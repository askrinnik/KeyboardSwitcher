# How to make a release

`eng/Build-Release.ps1` builds both variants, packs them and checks the archives. The owner publishes the release.

You need Windows x64, PowerShell 7.4 or later, the .NET SDK of `global.json` and, for the draft, the GitHub CLI.

## Steps

The example is for version 0.1.0.

1. Choose the version: three numbers, for example `0.1.0`. No file holds it. The script gets it as a parameter, and the
   tag records it.
2. Take the up-to-date `main` without local changes, and check that CI is green for this commit:

   ```shell
   git switch main
   git pull --ff-only
   git status --short
   gh run list --branch main --limit 3
   ```

3. Create the tag `vX.Y.Z`:

   ```shell
   git tag -a v0.1.0 -m "KeyboardSwitcher 0.1.0"
   ```

4. Build the release:

   ```shell
   pwsh -NoProfile -File eng/Build-Release.ps1 -Version 0.1.0
   ```

   The result is in `artifacts/release/0.1.0`: two archives and `SHA256SUMS.txt`. `-OutputPath` chooses another folder.
   If something is wrong, the script writes the problem, ends with exit code 1 and leaves no archives. Do not publish a
   build with the warning about uncommitted changes.

5. Test the archives by hand, see [What is checked](#what-is-checked).
6. Push the tag and create the draft:

   ```shell
   git push origin v0.1.0
   gh release create v0.1.0 --draft --verify-tag --title "KeyboardSwitcher 0.1.0" --notes-file <file with the notes> artifacts/release/0.1.0/KeyboardSwitcher-0.1.0-win-x64-framework-dependent.zip artifacts/release/0.1.0/KeyboardSwitcher-0.1.0-win-x64-self-contained.zip artifacts/release/0.1.0/SHA256SUMS.txt
   ```

   Add `--prerelease` for a test version. The notes say which archive to take, what changed and that the program is not
   signed.
7. The owner reads the draft on GitHub and publishes it. Until then only people with write access see it.

If a test fails before step 6, delete the local tag with `git tag -d v0.1.0`, fix the problem and start again. Do not move
a tag of a published release: make a new version.

## What is checked

The script checks the content of both archives: the expected files and no others, the version, the kind of .NET that each
variant asks for, and that no path of the computer is in a file.

CI does more for every pull request and every commit on `main`. `ReleaseTests` in `KeyboardSwitcher.IntegrationTests` runs
the script with a test version, unpacks both archives and starts each program. It checks that:

- the keyboard hook works, the tray icon is there, and `ghbdtn` and a space become `привет ` in a test window;
- the log names the version, and the program ends without an error;
- a second start from the same folder keeps the settings file;
- the framework-dependent program uses the installed .NET, and does not start without it;
- the self-contained program uses the .NET of its own folder, in an environment that hides the installed .NET.

CI does not test the files of the release itself, but files that the same script makes from the same commit. Do not run
these tests on a computer that you use: they type and click.

The owner checks by hand, if possible on another computer:

1. Download or copy the archives, and compare their sums with `SHA256SUMS.txt`.
2. Unpack each one to a new folder where you can write, and start the program. See what SmartScreen says.
3. Look at the first line of the log in `logs`: it shows the version, here `0.1.0.0`.
4. Start the self-contained variant on a computer on which .NET was never installed (acceptance criterion 15 of the PRD).
   CI only hides its .NET.
5. Type in the programs that you use every day, and look at the tray icon, the menu and the settings.

## Archives

| Archive | Needs | Holds |
|---|---|---|
| `KeyboardSwitcher-<version>-win-x64-framework-dependent.zip` | .NET Desktop Runtime 11 for x64 | The program and its packages |
| `KeyboardSwitcher-<version>-win-x64-self-contained.zip` | Nothing | The same and .NET with WPF and Windows Forms |

Each archive has one folder, `KeyboardSwitcher`, with:

- `KeyboardSwitcher.exe`, the libraries and the two configuration files of .NET;
- `data`: the language data, the sounds and their licences;
- `ru`: the Russian texts;
- `LICENSE`: the licence of KeyboardSwitcher;
- `THIRD-PARTY-NOTICES.txt`: the shipped packages with their licences and notices, in the self-contained archive also
  those of .NET.

There are no symbols, logs or settings. The program creates `settings.json` and `logs` in its folder at the first start.

`SHA256SUMS.txt` lets a user check a download: compare it with the output of `Get-FileHash <archive>`.

## Good to know

- **The programs are not signed.** Windows SmartScreen can warn at the first start of a downloaded program. The user can
  choose "More info" and then "Run anyway". The release notes must say this.
- **Security updates of .NET:** a self-contained archive has the .NET of its build. When .NET gets a security update,
  update the SDK and make a new release (DEP-4). The framework-dependent variant uses the updated .NET of the computer.
- **Version of a development build:** a build without the script has version `0.0.0.0` in the log and the telemetry and
  `0.0.0-dev` with the commit in the file properties. A release has the version and the commit there.
- **Licences:** the script reads the licence of every shipped package. It stops at a licence other than MIT or
  Apache-2.0, so check a new one and then extend the script. Some files of .NET have other licences, see the
  [list of Microsoft](https://github.com/dotnet/core/blob/main/license-information-windows.md). `eng/notices` has the
  licence notices of the WPF and Windows Forms sources, which their package leaves out. Compare both with a new
  version of .NET.
- **Lock files:** the script restores in locked mode. If it says that a lock file is out of date, run
  `dotnet restore src/KeyboardSwitcher.slnx --force-evaluate` and commit the changes through a pull request.
- **ReadyToRun, trimming and a single file are not used.** WPF does not support trimming, and the program reads its data
  from its own folder.
