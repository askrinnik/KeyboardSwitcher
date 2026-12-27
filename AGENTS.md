# KeyboardSwitcher: rules for coding agents

Windows 11 tray application (C#, .NET 11, WPF). It detects text typed in the wrong keyboard layout (Russian/English),
corrects it and switches the layout.

## Sources of truth

| Topic | Place |
|---|---|
| What the program does | `doc/PRD.md` (Russian, approved). Requirement ids such as `FR-10` are stable |
| How it is built | `doc/architecture.md` |
| Data for language detection | `doc/dictionary-analysis.md` |
| What to do next | GitHub issues, one milestone per stage |

If the code and the PRD disagree, stop and ask the owner. Do not change the PRD on your own.

## Commands

Run from the repository root:

```shell
dotnet build src/KeyboardSwitcher.slnx
dotnet test --solution src/KeyboardSwitcher.slnx --no-build
dotnet format src/KeyboardSwitcher.slnx --no-restore
pwsh -NoProfile -File .claude/hooks/Test-Guard.ps1
```

## Project boundaries

| Project | Holds | May reference |
|---|---|---|
| `KeyboardSwitcher.Core` | Detection, rules, buffer, correction decisions, settings model. No Windows API, clock or file access | nothing |
| `KeyboardSwitcher.Windows` | Keyboard hook, input, layouts, focus, clipboard | Core |
| `KeyboardSwitcher.App` | WPF, tray icon, sounds, logging, telemetry, composition | Core, Windows |
| `KeyboardSwitcher.DictionaryBuilder` | Development tool that builds the data files | Core |

Unit tests of a project are in `<project>.Tests` next to it. `IntegrationTests` emulate input; `QualityTests` measure
detection against the PRD targets.

## Hard rules

- **Privacy (SEC-2, SEC-3):** never log, trace, store or show in an exception message any typed text, key codes,
  clipboard content or window titles.
- **No network (SEC-1):** the build bans network APIs. The only exceptions are the OpenTelemetry exporter package and the
  class `LoopbackConnections`, which gives it connections to this computer only. Telemetry is off by default.
- **The keyboard hook is fast (NFR-1, NFR-2):** no disk access, locks held by slow code, or allocation-heavy work.
- **When in doubt, do not change the user's text (AL-4).**
- **Punto Switcher:** do not use its data, sounds or code. Do not copy code of GPL projects.
- **Data files** go to `data/` with source, author and licence.
- **Repository files are public.** No private paths, user names or email addresses.

## Code

- Warnings are errors. Fix the cause; do not suppress a warning, skip a test or lower a threshold.
- Every behaviour change has a test. Name tests `Method_Condition_Result` and give the requirement id in a
  `[Trait("Requirement", "FR-10")]`.
- Input tests wait for a proof that a step is finished before the next one starts. Run a new or changed input test three
  times on CI before the merge.
- Comments explain why, not what. Code, comments, commits, issues and documents are in English; `doc/PRD.md` and
  `doc/user-guide.ru.md` are in Russian.
- `doc/user-guide.md` and `doc/user-guide.ru.md` have the same content. Change both together.
- Package versions are in `src/Directory.Packages.props`. Check licence and vulnerabilities before adding a package.
- Look up current APIs: `microsoft-learn` for .NET and Windows, `context7` for other libraries, `nuget` for packages.

## Workflow

1. Take the next open issue of the current milestone and create the branch `<n>-<slug>` from an up-to-date `main`.
2. Implement with tests, then run the commands above.
3. Commit and open a pull request by the skill `git-commit`.
4. Enable `gh pr merge --auto --squash`. GitHub merges after CI passes. Continue with the next issue.

Work without questions inside a stage, but stop and ask the owner when the stage is complete, the PRD or the
architecture must change, a quality target cannot be reached, a check in real applications is needed, or CI still fails
after three attempts.

The owner may push cosmetic changes directly to `main`. Agents do that only when the owner asks.

## Guard hooks

`.claude/hooks` checks Git commands, commits and protected files in Claude Code. If a hook blocks an action, fix the
cause; do not work around it, for example by editing a protected file from the shell.
