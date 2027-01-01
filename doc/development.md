# Developer guide

For a new developer of KeyboardSwitcher. Run all commands from the root of the repository, if the text does not name
another folder.

| Question | Document |
|---|---|
| What must the program do? | [PRD.md](PRD.md), in Russian. The ids such as FR-10 are stable |
| How is it built, and why? | [architecture.md](architecture.md) |
| Which test proves which requirement? | [test-cases.md](test-cases.md) |
| How good and how fast is it? | [quality.md](quality.md) |
| How is a release made? | [release.md](release.md) |

## What you need

- Windows 11 x64.
- The .NET SDK 11. [global.json](../global.json) has the lowest version.
- PowerShell 7 (`pwsh`) for the guard hooks.
- Optional: Docker for the Aspire Dashboard.

You do not need administrator rights.

## The code

```text
KeyboardSwitcher.App --> KeyboardSwitcher.Windows --> KeyboardSwitcher.Core
```

`Core` decides, `Windows` works with the keyboard and the layouts, `App` has the interface and connects the parts. Start
with [Projects](architecture.md#projects) and [Path of a key press](architecture.md#path-of-a-key-press). Tests of a
project are next to it in `<project>.Tests`. The rules for the code are in [AGENTS.md](../AGENTS.md#code). They apply to
people too.

## Build and start

```shell
dotnet build src/KeyboardSwitcher.slnx
dotnet run --project src/KeyboardSwitcher.App
```

- Warnings are errors. Fix the cause and do not suppress the warning. The few rules that do not fit the tests are turned
  off in [.editorconfig](../.editorconfig), each with its reason.
- Only one KeyboardSwitcher can run. If one runs already, the second start only opens its settings. To end it,
  right-click the tray icon and choose "Exit". A running program also locks its files, and then the build fails.
- The settings and the log of this build are in `src/KeyboardSwitcher.App/bin/Debug/net11.0-windows`. A build does not
  delete them. For the first start again, exit the program and delete `settings.json` and `statistics.json`
  there.
- Before a commit, format the code: `dotnet format src/KeyboardSwitcher.slnx --no-restore`.
- Package versions are in `src/Directory.Packages.props`. After a change, commit the new `packages.lock.json` files too,
  because CI refuses old ones.

## Tests

| Kind | Projects | What it does to your computer |
|---|---|---|
| Unit | `Core.Tests`, `Windows.Tests`, `App.Tests`, `DictionaryBuilder.Tests` | Nothing. No window opens, no sound plays |
| Quality | `QualityTests` | Nothing, but it needs some seconds of processor time |
| Input | `IntegrationTests` | Takes the keyboard, the mouse and the clipboard. Off by default |

```shell
dotnet build src/KeyboardSwitcher.slnx
dotnet test --solution src/KeyboardSwitcher.slnx --no-build
```

To run a part, name a project and a filter:

```shell
dotnet test --project src/KeyboardSwitcher.Core.Tests --no-build --filter-class "*WordRuleTests"
dotnet test --project src/KeyboardSwitcher.Core.Tests --no-build --filter-trait "Requirement=FR-10"
```

### A new test

1. Name it `Method_Condition_Result`.
2. Give it the requirement: `[Trait("Requirement", "FR-10")]`.
3. Run `TestCaseListTests`. If the class is new for the requirement, it fails and shows the new text for
   [test-cases.md](test-cases.md). Copy it.

The tests of the interface draw into pictures and not on the screen. Some of them save their pictures in the folder
`pictures` of the test output, for example `src/KeyboardSwitcher.App.Tests/bin/Debug/net11.0-windows/pictures`. Look at
them after a change of a window.

### Input tests

GitHub Actions runs them for each pull request. To run them on your computer:

1. Unlock the desktop and end KeyboardSwitcher.
2. Check the layouts. English (United States) and Russian must be installed. The tests with an exact list of layouts fail
   if there are others.
3. Run the commands. Do not use the computer for some minutes.

```powershell
$env:KEYBOARDSWITCHER_INPUT_TESTS = 'true'
dotnet test --project src/KeyboardSwitcher.IntegrationTests --no-build
Remove-Item Env:KEYBOARDSWITCHER_INPUT_TESTS
```

GitHub Actions runs them on three computers, one part on each. To run only one part, use this test command, with the same
variable:

```powershell
dotnet test --project src/KeyboardSwitcher.IntegrationTests --no-build --filter-trait "Part=1"
```

The parts are 1, 2 and 3 and take about the same time. Each input test has the trait `Part` on its method or its class.
Without the variable, a filter for a part finds no test.

A new input test:

- has `Explicit = true`, the trait `Category` with the value `Input` and one `Part`. `PartTests` checks this;
- waits for a proof that a step is finished before the next step. A fixed pause is not a proof;
- runs three times on CI before the merge.

### Checks by hand

The automatic tests cannot show how real applications behave. The steps are in
[compatibility-checks.md](compatibility-checks.md), with the
[checked programs](compatibility-checks.md#checked-programs) and the [open checks](compatibility-checks.md#open-checks).

## Measure the quality

The normal test run already compares the detection with the targets of the PRD in
`src/KeyboardSwitcher.QualityTests/thresholds.json`. To see the numbers:

```shell
dotnet build src/KeyboardSwitcher.slnx -c Release
dotnet run --project src/KeyboardSwitcher.QualityTests -c Release --no-build -- -showliveoutput
```

Add `-class "*TechnicalTextTests"` for one report. In GitHub Actions the reports are on the summary page of the run.
[quality.md](quality.md#how-to-repeat) has the results and the commands for latency and memory.

If you change the detection:

- tune it only with the part `tuning` of the test data. The part `final` is for the check at the end;
- never lower a threshold;
- write the new numbers to [quality.md](quality.md).

## Change the data

`KeyboardSwitcher.DictionaryBuilder` makes the files in `data/`. [data/README.md](../data/README.md) has the sources,
authors and licences. Never add data without them.

| Change | Edit | Then run |
|---|---|---|
| Technical terms | `data/technical-terms.ru.txt`, `data/technical-terms.en.txt`: one word in a line, in lower case | `dotnet run --project src/KeyboardSwitcher.DictionaryBuilder` |
| Sources of the dictionaries | `LanguageSources.cs`, with the address and the SHA-256 | The same command |
| Sounds | `SoundSynthesizer.cs` | `dotnet run --project src/KeyboardSwitcher.DictionaryBuilder -- --sounds` |
| Program icon | `AppIcon.cs` | `dotnet run --project src/KeyboardSwitcher.DictionaryBuilder -- --icon` |

1. Edit the source and run the command. The first command loads its sources from the Internet and keeps them in the
   temporary folder.
2. Read its output. It names the terms that are not used because they are the keys of a frequent word of the other
   language.
3. Build and run all tests. They compare the sounds and the icon with their source and measure the quality again.
4. Commit the source together with the new files.

`--data <folder>` writes to another folder, so that you can compare the files first. For the dictionaries this folder
must have the two files with the terms.

The tray icon and the icons of the menu are not in `data/`: the program draws the first one in `TrayIconPicture.cs`, and
`InterfaceIcons.cs` names characters of the icon fonts of Windows.

## Find a problem

### Log

The log is in the folder `logs` next to the program, one file for each day. It is on by default. The section
"Diagnostics" of the settings changes its level. It has starts, corrections with their result and time, problems and
errors. It never has typed text, key codes, clipboard content or window titles (SEC-3), and new entries must keep this
rule. All entries are in `src/KeyboardSwitcher.App/Logging/LogMessages.cs`.

If you want to know why a word was corrected or not, write a unit test with `WordCorrector` and the shipped data, like in
`Correction/ShippedDataTests.cs` of `Core.Tests`. The log does not tell about single words on purpose.

A breakpoint in the hook stops the keyboard of the whole computer, and Windows then removes the hook. Prefer a unit test.

### Telemetry with the Aspire Dashboard

1. Start Docker, then the [dashboard](https://aspire.dev/dashboard/standalone/):

   ```powershell
   docker run --rm -d --name aspire-dashboard -p 127.0.0.1:18888:18888 -p 127.0.0.1:4317:18889 mcr.microsoft.com/aspire/dashboard:latest
   ```

2. Show the log of the container and copy the token for the login:

   ```powershell
   docker logs aspire-dashboard
   ```

3. Open `http://localhost:18888` and log in.
4. In the settings of KeyboardSwitcher, open the section "Diagnostics" and turn on "Send telemetry to a program on this
   computer". The address `http://localhost:4317` is the default.
5. Type something. The traces come after some seconds, the metrics once a minute.
6. At the end, turn telemetry off and stop the dashboard:

   ```powershell
   docker stop aspire-dashboard
   ```

The port 4317 goes to the port 18889 of the container, because the program sends OTLP over gRPC. With `127.0.0.1` other
computers cannot open the dashboard. The names of the traces and metrics are in section 9 of the PRD.

## Common changes

### Add the profile of a program

A profile tells the mode of a known program (FR-41).

1. Find the name of the process without `.exe`, for example in the list of running programs of the section "Programs".
2. Add it in `src/KeyboardSwitcher.Core/Settings/BuiltInProfiles.cs`, to `DevelopmentEnvironments` or to `Terminals`. A
   terminal also gets the mark "This is a terminal" and does not use the hotkey for the selected text.
3. Add the name that people know to `src/KeyboardSwitcher.App/SettingsPages/ProgramTitles.cs`. A test fails without it.
4. Add the name to the test data in `Settings/ApplicationProfilesTests.cs` of `Core.Tests`, and run the tests.
5. Check the program by hand and write the result to [compatibility-checks.md](compatibility-checks.md#results).

If a program only needs another way to enter text, try the options in the section "Programs" first.

### Add a text of the interface

1. Add the English text to `src/KeyboardSwitcher.App/Texts/InterfaceTexts.resx` and the Russian one with the same name to
   `InterfaceTexts.ru.resx`.
2. Add a member with this name to `InterfaceTexts.cs`: `public string MenuExit => Get();`. A text with a placeholder such
   as `{0}` is a method there.
3. Use the member in the view model or the view. Do not write a text directly into XAML or code.
4. Run `InterfaceTextsTests`. It compares the names, the placeholders and the members.

Look at the pictures of the view tests: Russian texts are often longer.

### Add a setting

1. Add it to the model in `src/KeyboardSwitcher.Core/Settings` with its default and its limits.
2. Add it to `SettingsDocument`, `SettingsReader` and `SettingsWriter` in `src/KeyboardSwitcher.App/Settings`. A wrong
   value in the file must cost only itself (CFG-2).
3. Add it to its section in `SettingsPages`, and make it work without a restart (FR-84).
4. If it is a new part of `AppSettings`, add its name to `Logging/ChangedSettings.cs`. The log then tells that this part
   changed, without its value.

## Workflow

1. Take an issue of the current milestone and make the branch `<n>-<slug>` from an up-to-date `main`.
2. Make the change with its tests and documents.
3. Build, run the tests and `dotnet format`.
4. Commit and open a pull request. The format of the messages is in
   [the skill git-commit](../.claude/skills/git-commit/SKILL.md).
5. The merge needs the green checks `build-test` and `input-tests`.

If the code and the PRD disagree, ask the owner of the repository. The repository is public, so no file may have a
private path, a user name or an email address.

### Guard hooks

`.claude/hooks` has rules for Claude Code. Your own shell and editor do not run them. They

- refuse a commit with keys, private paths or email addresses, and a commit of code that does not build, is not formatted
  or fails a test;
- refuse `--no-verify` and a merge that does not wait for CI;
- ask the owner before a change of the PRD, the hooks, the CI files or the quality thresholds, and before a skipped test
  or a suppressed warning.

After a change of the hooks, run their tests. CI runs them too:

```shell
pwsh -NoProfile -File .claude/hooks/Test-Guard.ps1
```
