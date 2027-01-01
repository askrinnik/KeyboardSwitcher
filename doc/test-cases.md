# Test cases

Requirement ids refer to [PRD.md](PRD.md) (TST-5). A unit test compares this file with the PRD, with the tests and with
the steps of [compatibility-checks.md](compatibility-checks.md), so a wrong row fails the build in CI.

## How to read the list

Each requirement of the PRD has one row. To see the test cases of a requirement, run them by their trait. This example
is for FR-10 in one test project:

```shell
dotnet test --project src/KeyboardSwitcher.Core.Tests --no-build --filter-trait "Requirement=FR-10"
```

| Word | Meaning |
|---|---|
| Unit | Tests without input into other programs. CI runs them for each pull request |
| Input | Tests with emulated keys in a real window. CI runs them for each pull request |
| Quality | Measurements of the detection with a limit or a report. CI runs them for each pull request |
| On demand | Long measurements that only a developer starts. CI does not run them |
| By hand | Steps of [compatibility-checks.md](compatibility-checks.md) for this requirement. A step here is not yet a proof |
| Open | This part has no proof |

Which steps were done and in which programs is only in [Checked programs](compatibility-checks.md#checked-programs),
[Open checks](compatibility-checks.md#open-checks) and [Results](compatibility-checks.md#results).

The list names the test classes and not every test. A test shows that the checked cases work. It does not show that there
are no other errors.

## How to change the list

- **New test:** give it the trait `Requirement`. If its class is new for the requirement, `TestCaseListTests` fails and
  shows the new text for the column "Automatic tests". Copy it.
- **New requirement in the PRD:** add a row. Write what the tests check and what stays open.
- **Manual check done:** write the result to [compatibility-checks.md](compatibility-checks.md#results). If an acceptance
  criterion waits for it, change its state here. No test does this.

## Acceptance criteria

Section 12 of the PRD. "Proven" means: by the named proofs, with the limits above.

| Criterion | What must work | Proof | State |
|---|---|---|---|
| 1 | `ghbdtn` and `руддщ` with a space are corrected | `ProgramTests.Type_WrongWordInsideAText_ChangesOnlyTheWordAndKeepsTheCursor`; steps B1, B4 | Proven |
| 2 | `Pause` undoes and repeats | `ProgramTests.Hotkeys_AfterACorrection_UndoItBringItBackAndConvertTheSelection`; step B2 | Proven |
| 3 | `Shift+Pause` and the restored clipboard | The same test, `SelectionTests`; steps B6, B7 | Proven by the input tests. The steps were done with the earlier hotkey `Ctrl+Pause` |
| 4 | Another layout: no correction, grey icon, `Pause` works | `CorrectionEngineTests.ProcessKey_ForeignLayout_OnlyPauseWorks`, `TrayIconLookTests.From_ForeignLayout_IsGreyAlsoBeforeTheEngineKnows`; step S8 | Proven. Step S8 was done by hand, there is no input test |
| 5 | Turned off: grey icon, then coloured again | `TrayIconTimeTests.Show_LayoutFieldOrSettingChanges_FollowsInTime`, `TrayIconLookTests`; step K11 | Proven |
| 6 | A program with the mode "Manual only": grey icon, and coloured after the return | `CorrectionEngineTests.Obstacles_ChangesOfTheFocus_AreReportedOnce`, `TrayIconLookTests.From_OneObstacle_IsGreyAndTheTooltipNamesIt`; step S9 | Proven. Step S9 was done by hand, there is no input test |
| 7 | Fast typing loses and moves nothing | `ProgramTests.Type_FastIntoTheProgram_LosesAndReordersNothing`, `ReplacementTests.Type_FastDuringTheReplacement_LosesAndReordersNothing`; steps B3, K2 | Proven |
| 8 | The program folder can be moved with its settings | `ProgramTests` run a copy of the build output in a new folder with its own settings, `ReleaseTests` the unpacked archives; `AutostartTests.CorrectPath_FolderWasMoved_WritesTheNewPath` | Proven for another folder, which is what the criterion asks for. A move with the settings to another computer was not recorded |
| 9 | The quality targets and NFR-1 are measured | `DetectionQualityTests`, `ProgramTests.Type_ThousandsOfKeys_TheProgramReportsAFastHook`; numbers in [quality.md](quality.md) | Proven |
| 10 | All automatic tests pass | The CI run of the commit | To check for each release: the run of its commit must be green |
| 11 | The rule `VS` | `ProgramTests.Type_WordsWithRules_FollowTheRules` | Proven |
| 12 | "Do not correct" keeps two capitals | The same test, `CorrectionEngineTests.ProcessKey_DoNotCorrectRule_KeepsTheTwoCapitals` | Proven |
| 13 | `Pause` works after a screenshot | `ProgramTests.Type_AutomaticCorrectionIsOff_OnlyPauseCorrectsAlsoAfterPrintScreen`, `ReplacementTests.Pause_AfterAScreenshot_CorrectsTheWordBeforeIt`; step K4 | Proven |
| 14 | Two different sounds | `SoundEffectsTests.Play_EachReport_HasTheSoundOfItsKindOnlyIfTheTextChanged`; step K9 | Proven |
| 15 | The self-contained package starts without .NET | `ReleaseTests` hide the installed .NET from the program; a start by hand on a computer without .NET | Proven. The version of the start by hand was not noted |
| 16 | Telemetry is visible in the Aspire Dashboard; turned off, there is no connection | `ProgramTests.Run_WithTelemetry_SendsAllKindsOfItAndNothingThatWasTyped`, `ProgramTests.Run_WithoutTelemetry_HasNoConnectionAndNoPort`; the dashboard [by hand](quality.md#telemetry-in-the-aspire-dashboard) | Proven, the dashboard also with a physical keyboard |
| 17 | Enter in a program with the mark "This is a terminal" | `SwitcherProgramTests.Programs_MarkedAsTerminal_AppliesAtOnceAndAfterARestart`; steps D7, D9 | Partly. Step D7 was done in a built-in terminal. Step D9, with another terminal that the user marks, was not possible |
| 18 | `IEnumerable` stays, `ПРивет` is corrected | `ProgramTests.Type_WordsWithRules_FollowTheRules` with English words, `ShippedDataTests`; step O2 | Proven |
| 19 | A second start opens the settings | `SecondStartTests.Start_ProgramRuns_BringsItsSettingsToTheFrontAndEnds`; step S4 | Proven |
| 20 | Without the collection the statistics file is not created or changed | `SwitcherProgramTests.Statistics_Off_NoFileIsCreatedOrChanged` | Proven with emulated parts of Windows |
| 21 | The collection changes the numbers, and they survive a restart | `SwitcherProgramTests.Statistics_TurnedOnWhileRunning_CountsSurviveARestartUntilTheyAreDeleted`, `StatisticsSectionTests` | Proven with emulated parts of Windows |
| 22 | After the deletion the numbers are zero and there is no file or copy | The same test, `StatisticsStoreTests.Delete_FileAndCopies_LeavesOnlyOtherFiles`, `StatisticsSectionTests` | Proven with emulated parts of Windows |

## Requirements without an automatic test

| Requirement | Why there is no test | Other proof |
|---|---|---|
| DEP-4 | It is a rule for the maintenance and not a behaviour of the program | Follow [release.md](release.md) when .NET gets a security update |
| CI-1 | It is a setting of GitHub Actions | `ci.yml` runs for each pull request to `main` and each push to `main` |
| CI-2 | It is a setting of the repository on GitHub | The branch protection of `main` requires `build-test` and `input-tests`. The owner may push directly |
| CI-3 | It is a setting of GitHub Actions | The jobs `input-tests-part` and `input-tests` in `ci.yml` |
| CI-5 | Only a real version tag shows it | `release.yml`. Open until the first tag that starts it. See [release.md](release.md) |
| TST-1 | It is a rule about the tests themselves | The rows of FR-1 to FR-24, FR-50 to FR-68, AL-1 to AL-6 and CFG-1 to CFG-2 have unit tests |
| TST-4 | People do it by hand | [Checked programs](compatibility-checks.md#checked-programs) and [Open checks](compatibility-checks.md#open-checks) |

## Requirements with automatic tests

### Layouts

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-1 | The user can choose any installed layout that types the language, and the choice is saved | Unit: `FocusTrackerTests`, `LayoutReaderTests`, `LayoutSettingsTests`, `LayoutSystemTests`, `LayoutsAndHotkeysViewTests`, `SettingsStoreTests`, `WorkingLayoutsSectionTests` | - |
| FR-2 | The first start chooses a layout only if there is no doubt, otherwise the user is asked | Unit: `LayoutReaderTests`, `ProblemModelTests`, `SwitcherProgramTests`, `WorkingLayoutsSectionTests` | - |
| FR-3 | A correction and its undo go only to the two working layouts | Unit: `ReplacerTests`, `WorkingLayoutsTests` | - |
| FR-4 | The key tables come from Windows, also with dead keys, AltGr and Caps Lock. The tests read the real layouts of the computer | Unit: `CorrectionEngineTests`, `KeySenderTests`, `KeyTableReaderTests`, `KeyTranslatorTests`, `KeyboardLayoutTests`, `LayoutReaderTests`, `LayoutSystemTests`, `WorkingLayoutsTests` | - |
| FR-5 | In another layout nothing is corrected, and the hotkeys choose the more probable reading. The automatic tests only pretend that another layout is on | Unit: `CorrectionEngineTests`, `InputBufferTests`, `KeyboardLayoutTests`, `LanguageDetectorTests`, `LayoutReaderTests`, `LayoutSystemTests`, `SelectionConversionTests`, `WordCorrectorTests` | S8 |
| FR-6 | A removed layout is noticed, correction and the hotkeys stop, and a message tells it | Unit: `AllWindowsTests`, `CorrectionEngineTests`, `FocusTrackerTests`, `LayoutReaderTests`, `LayoutSettingsTests`, `LayoutsAndHotkeysViewTests`, `ProblemMessageTests`, `ProblemModelTests`, `SettingsWindowOpenerTests`, `SwitcherProgramTests`, `TrayIconLookTests`, `WorkingLayoutsSectionTests`<br>Input: `MessageFocusTests` | - |

### Automatic correction

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-10 | A word is corrected inside only with high confidence, otherwise at its end | Unit: `CorrectionEngineTests`, `LanguageDetectorTests`, `WordCorrectorTests`, `WordListTests`, `WordRuleSetTests`, `WorkingLayoutsTests`<br>Input: `ProgramTests`<br>Quality: `QualityMeasurementTests` | K1 |
| FR-11 | The layout follows the corrected word, also if a program is slow or ignores the request | Unit: `CorrectionEngineTests`, `HeldKeysTests`, `LayoutSwitcherTests`, `ReplacementSystemTests`, `ReplacerTests`, `ShippedDataTests`, `WordCorrectorTests`<br>Input: `ProgramTests`, `ReplacementTests` | K1 |
| FR-12 | The letter case of each letter stays | Unit: `KeyTranslatorTests`, `KeyboardLayoutTests`, `WordCorrectorTests`, `WorkingLayoutsTests`<br>Input: `InputThreadTests`<br>Quality: `QualityMeasurementTests` | K1 |
| FR-13 | The key that ends the word and all keys during the replacement arrive once and in their order. A mark follows the corrected layout of its word | Unit: `CorrectionEngineTests`, `FocusTrackerTests`, `HeldKeysTests`, `InputBufferTests`, `KeySenderTests`, `KeyTranslatorTests`, `KeyboardLayoutTests`, `ReplacementSystemTests`, `ReplacementThreadTests`, `ReplacerTests`, `SwitcherProgramTests`<br>Input: `ProgramTests`, `ReplacementTests`<br>Quality: `QualityMeasurementTests`<br>On demand: `TypingMemoryTests` | K1 to K3, K8, O1, O4, O6, O7, D1, D4, D5, W1, W4 |
| FR-14 | Enter and Tab come after the corrected word | Unit: `CorrectionEngineTests`, `HeldKeysTests`, `InputBufferTests`, `ReplacerTests`<br>Input: `ReplacementTests` | K1, O5, D3, W3, W7 |
| FR-15 | Enter in a terminal corrects nothing. The user can mark any program as a terminal | Unit: `ApplicationProfilesTests`, `CorrectionEngineTests`, `FocusTrackerTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `SwitcherProgramTests`<br>Input: `ReplacementTests` | D6, D7, D9 |
| FR-16 | Russian letters on the keys of English punctuation marks count as letters | Unit: `InputBufferTests`, `KeyboardLayoutTests`, `LanguageDetectorTests`, `LetterCaseCorrectorTests`, `ShippedDataTests`, `WordCorrectorTests`, `WordRuleSetTests`, `WorkingLayoutsTests`<br>Quality: `QualityMeasurementTests` | - |
| FR-17 | Addresses, paths, identifiers, words with digits and abbreviations stay without a strong proof | Unit: `CorrectionEngineTests`, `InputBufferTests`, `ShippedDataTests`, `WordCorrectorTests`<br>Quality: `QualityMeasurementTests`, `TechnicalTextTests` | D2, W2 |
| FR-18 | A word that the user has changed back is not corrected again | Unit: `CorrectionEngineTests`, `InputBufferTests` | - |

### Accidental Caps Lock

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-20 | `пРИВЕТ` becomes `Привет`, and Caps Lock turns off | Unit: `CorrectionEngineTests`, `HeldKeysTests`, `LetterCaseCorrectorTests`, `ReplacerTests`, `WordCorrectorTests`<br>Input: `ReplacementTests` | - |
| FR-21 | `ПРивет` becomes `Привет` only if the word list has the word | Unit: `CorrectionEngineTests`, `LetterCaseCorrectorTests`, `ShippedDataTests`, `WordCorrectorTests`<br>Input: `ProgramTests`<br>Quality: `LongShiftTests` | O2, D2 |
| FR-22 | Words in capitals, words with capitals in the middle and words with a rule stay | Unit: `CorrectionEngineTests`, `LetterCaseCorrectorTests`, `ShippedDataTests`, `WordCorrectorTests`<br>Input: `ProgramTests`<br>Quality: `QualityMeasurementTests` | - |
| FR-23 | The function can be turned off and does not work in the careful mode | Unit: `AppSettingsTests`, `GeneralSectionTests`, `WordCorrectorTests` | - |
| FR-24 | `Pause` takes a correction of the letter case back. The offer of a rule after it has no test of its own | Unit: `CorrectionEngineTests` | - |

### Manual correction

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-30 | `Pause` converts the last word with the marks after it, or undoes its correction, once for each press | Unit: `CorrectionEngineTests`, `HeldKeysTests`, `HotkeyTests`, `InputBufferTests`, `InputHandlerTests`, `KeyTranslatorTests`, `SwitcherProgramTests`<br>Input: `InputThreadTests`, `ProgramTests` | K1 |
| FR-31 | The second `Pause` brings the text and the layout back | Unit: `CorrectionEngineTests`, `InputBufferTests`<br>Input: `ProgramTests`, `ReplacementTests` | K1 |
| FR-32 | `Pause` works after a space or a mark too | Unit: `CorrectionEngineTests`, `InputBufferTests` | K1 |
| FR-33 | `Shift+Pause` converts the selected text. In terminals the program does not take the keys | Unit: `ApplicationProfilesTests`, `CorrectionEngineTests`, `HotkeyFieldsSectionTests`, `HotkeyTests`, `InputHandlerTests`, `KeySenderTests`, `KeyTranslatorTests`, `ProgramsSectionTests`, `SelectionConversionTests`, `SelectionConverterTests`, `SelectionThreadTests`, `SettingsStoreTests`, `SwitcherProgramTests`<br>Input: `InputThreadTests`, `ProgramTests`, `SelectionTests` | K1, B6, D8 |
| FR-34 | The clipboard gets its content back, also after errors, slow programs and a content of another program | Unit: `SelectionConverterTests`, `SelectionThreadTests`<br>Input: `ProgramTests`, `SelectionTests` | K1, B7, O7, W4, W8 |
| FR-35 | Without a selection nothing changes, also in editors that copy the whole line | Unit: `CorrectionEngineTests`, `SelectionConverterTests`<br>Input: `SelectionTests` | - |
| FR-36 | The hotkeys can be changed. Conflicts are explained and not saved | Unit: `CorrectionEngineTests`, `HotkeyFieldsSectionTests`, `HotkeyTests`, `InputHandlerTests`, `LayoutsAndHotkeysViewTests`, `PressedKeyTests`, `ProgramsSectionTests`, `ReplacerTests`, `SelectionConverterTests`, `SettingsStoreTests`, `SwitcherProgramTests`<br>Input: `HotkeyRecordingTests`, `InputThreadTests`, `ProgramTests`, `SelectionTests` | - |

### Modes of programs

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-40 | Each mode corrects only at the moments of the table in the PRD | Unit: `ApplicationProfilesTests`, `CorrectionEngineTests`, `FocusSystemTests`, `FocusTrackerTests`, `LanguageDetectorTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `WordCorrectorTests`<br>Input: `FocusThreadTests` | S9, G1 |
| FR-41 | Known IDEs and terminals are careful, all others normal | Unit: `ApplicationProfilesTests`, `ProgramsSectionTests`, `SettingsStoreTests` | D1 |
| FR-42 | A program is added by its name, its path or from the list of running programs | Unit: `ApplicationProfilesTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `RunningProgramFieldTests`, `RunningProgramsTests`, `RunningSearchTests`<br>Input: `RunningProgramListTests` | - |
| FR-43 | Key codes, a delay and the shortcut for the layout give the same text. Visual Studio needs the shortcut. Open: no real program is known that needs the other two | Unit: `ApplicationProfilesTests`, `LayoutSwitcherTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `ReplacementSystemTests`, `ReplacerTests`<br>Input: `ReplacementTests` | G2, G3 |

### Word rules

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-50 | Rules can be added, changed and removed, and both actions work | Unit: `CorrectionEngineTests`, `RulesSectionTests`, `RulesViewTests`, `SettingsStoreTests`, `SettingsWindowOpenerTests`, `WordCorrectorTests`, `WordRuleSetTests`, `WordRuleTests`<br>Input: `ProgramTests` | - |
| FR-51 | The match types work. "Always this variant" accepts only a whole word | Unit: `RulesSectionTests`, `WordRuleSetTests`, `WordRuleTests` | - |
| FR-52 | The letter case counts unless the user turns that off | Unit: `RulesSectionTests`, `ShippedDataTests`, `WordCorrectorTests`, `WordRuleSetTests`, `WordRuleTests`<br>Input: `ProgramTests` | - |
| FR-53 | "Do not correct" looks at the typed text, "Always this variant" at both readings | Unit: `RulesSectionTests`, `WordRuleSetTests` | - |
| FR-54 | After the second undo the program offers a rule and saves it only after a yes | Unit: `CorrectionEngineTests`, `ProblemModelTests`, `RuleOfferModelTests`, `RuleOfferViewTests`, `RulesViewTests`, `SwitcherProgramTests`, `WorkAreaTests`<br>Input: `MessageFocusTests` | - |
| FR-55 | `Pause` converts a word also against a rule | Unit: `CorrectionEngineTests` | - |
| FR-56 | "Always this variant" works only at the end of a word, in the normal and the careful mode | Unit: `CorrectionEngineTests`, `WordCorrectorTests`, `WordRuleSetTests`, `WordRuleTests` | - |
| FR-57 | It does not work among words in capitals | Unit: `CorrectionEngineTests`, `ShippedDataTests`, `WordCorrectorTests`, `WordRuleSetTests` | - |
| FR-58 | A rule wins over the detection, the most exact rule wins, and contradicting rules are refused | Unit: `RuleOfferModelTests`, `RulesSectionTests`, `RulesViewTests`, `SettingsStoreTests`, `SwitcherProgramTests`, `WordCorrectorTests`, `WordRuleSetTests` | - |
| FR-59 | A new installation has the rule `VS`, which can be changed and removed | Unit: `AppSettingsTests`, `RulesSectionTests`, `SettingsStoreTests`, `ShippedDataTests`, `WordCorrectorTests`, `WordRuleSetTests`<br>Input: `ProgramTests` | - |

### Input buffer

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-60 | Backspace removes the last character. After the deletion of unknown text the program asks what is before the cursor; without an answer only certain corrections are made | Unit: `AutomationFieldReaderTests`, `CorrectionEngineTests`, `FocusThreadTests`, `FocusTrackerTests`, `HeldKeysTests`, `InputBufferTests`, `KeyClassifierTests`, `ShippedDataTests`, `SwitcherProgramTests`, `WordCorrectorTests`<br>Input: `ReplacementTests`<br>Quality: `RestOfWordTests` | K12 |
| FR-61 | Delete and the navigation keys reset the buffer | Unit: `CorrectionEngineTests`, `InputBufferTests`, `KeyClassifierTests`, `KeyTranslatorTests` | - |
| FR-62 | A shortcut resets the buffer and reaches the program. AltGr is no shortcut | Unit: `CorrectionEngineTests`, `InputBufferTests`, `KeyTranslatorTests` | - |
| FR-63 | A mouse click resets the buffer | Unit: `HeldKeysTests`, `InputBufferTests`, `InputHandlerTests`<br>Input: `InputThreadTests` | - |
| FR-64 | Another window or field resets the buffer. Suggestions of the same field do not | Unit: `AutomationFieldReaderTests`, `CorrectionEngineTests`, `FocusSystemTests`, `FocusThreadTests`, `FocusTrackerTests`, `HeldKeysTests`, `InputBufferTests`<br>Input: `FocusThreadTests` | W3 |
| FR-65 | The program ignores its own input, but not the one of other programs | Unit: `CorrectionEngineTests`, `InputHandlerTests`, `SwitcherProgramTests`<br>Input: `InputThreadTests`, `ReplacementTests` | - |
| FR-66 | Print Screen keeps the buffer | Unit: `CorrectionEngineTests`, `InputBufferTests`, `KeyClassifierTests`<br>Input: `ProgramTests` | K4 |
| FR-67 | The window for a screenshot keeps the buffer if the focus returns to the same field | Unit: `CorrectionEngineTests`, `FocusTrackerTests`, `InputBufferTests`, `InputHandlerTests`<br>Input: `ProgramTests`, `ReplacementTests` | K4 |
| FR-68 | The letters typed while the cell editor of Excel opens stay in the buffer. The unit tests replace Excel, only the manual check uses it | Unit: `CorrectionEngineTests`, `FocusTrackerTests`, `InputBufferTests` | O5 |

### Tray icon

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-70 | The icon shows the language of the layout, also of another one, and comes back after a restart of the Explorer | Unit: `FocusThreadTests`, `FocusTrackerTests`, `InputHandlerTests`, `NotificationIconTests`, `SwitcherProgramTests`, `TrayIconLookTests`, `TrayIconTests`<br>Input: `InterfaceCostTests` | K5, S5, S8 |
| FR-71 | Each reason of the PRD makes the icon grey. It stays coloured while the field is not known yet | Unit: `CorrectionEngineTests`, `FocusSystemTests`, `FocusTrackerTests`, `SwitcherProgramTests`, `TrayIconLookTests`, `TrayIconPictureTests`, `TrayIconTests` | K11, W5, S8, S9, G1, G4, G5 |
| FR-72 | The tooltip names the layout and the reasons | Unit: `TrayIconLookTests`, `TrayIconTests` | S8, S9, G4 |
| FR-73 | The icon follows a change within 300 ms. The test ends before the last step, which gives the picture to the Explorer | Unit: `FocusTrackerTests`, `TrayIconTests`<br>Input: `TrayIconTimeTests` | K5 |
| FR-74 | The letters are inside of the picture and have enough contrast in every size | Unit: `NotificationAreaTests`, `TrayIconPictureTests`, `TrayIconTests` | S1, S3 |
| FR-75 | The menu has its items and above them the offers and problems, works with the keyboard and closes like a menu of Windows | Unit: `AllWindowsTests`, `CloseRequestTests`, `ClosedWindowTests`, `ForegroundWindowTests`, `GeneralSectionTests`, `MenuWatchTests`, `ProgramLogTests`, `RuleOfferViewTests`, `SettingsChangesTests`, `TrayMenuIconsTests`, `TrayMenuModelTests`, `TrayMenuTests`, `TrayMenuWarmUpTests`<br>Input: `CloseRequestTests`, `InterfaceCostTests`, `InterfaceMemoryTests`, `TrayMenuFocusTests`<br>On demand: `ClosedWindowTests` | S3, S7 |
| FR-76 | Turned off, the program still converts by the hotkeys | Unit: `AppSettingsTests`, `CorrectionEngineTests`, `SwitcherProgramTests`, `TrayIconLookTests`, `TrayIconTests`, `TrayMenuIconsTests`, `TrayMenuModelTests`<br>Input: `ProgramTests` | K11 |

### Settings window

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-80 | All sections exist, keep the focus at a sensible place and are readable in all sizes | Unit: `AllWindowsTests`, `ClosedWindowTests`, `LayoutsAndHotkeysViewTests`, `ProgramsViewTests`, `RulesSectionTests`, `RulesViewTests`, `SettingsLookTests`, `SettingsViewTests`, `SettingsWindowOpenerTests`, `SoundsAndDiagnosticsViewTests`, `StatisticsViewTests`, `WorkAreaTests`<br>Input: `CloseRequestTests`, `InterfaceCostTests`, `InterfaceMemoryTests`, `TrayMenuFocusTests`<br>On demand: `ClosedWindowTests` | S3, S7 |
| FR-81 | All texts exist in both languages, and the window follows the chosen one. The user guide has the same content in both | Unit: `AllWindowsTests`, `GeneralSectionTests`, `HotkeyFieldsSectionTests`, `InterfaceTextsTests`, `LayoutsAndHotkeysViewTests`, `ProblemMessageTests`, `ProblemModelTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `RuleOfferViewTests`, `RulesSectionTests`, `RulesViewTests`, `SettingsLookTests`, `SettingsViewTests`, `SoundsAndDiagnosticsViewTests`, `StatisticsSectionTests`, `StatisticsViewTests`, `TrayIconLookTests`, `TrayIconTests`, `TrayMenuIconsTests`, `TrayMenuModelTests`, `TrayMenuTests`, `UserGuideTests` | - |
| FR-82 | The windows are readable in light, dark and high contrast. The change of the theme while a window is open is not tested | Unit: `AllWindowsTests`, `LayoutsAndHotkeysViewTests`, `ProgramsViewTests`, `RuleOfferViewTests`, `RulesViewTests`, `RunningProgramFieldTests`, `SettingsLookTests`, `SettingsViewTests`, `SoundsAndDiagnosticsViewTests`, `StatisticsViewTests`, `TextScaleTests`, `TrayMenuIconsTests`, `TrayMenuTests`, `ViewPictureTests` | S2 |
| FR-83 | Autostart is off at first, writes the right path and follows a moved folder. The tests use a registry key of their own | Unit: `AutostartTests`, `GeneralSectionTests`, `ProgramLogTests`, `RunKeyTests`, `TrayIconTests` | S6 |
| FR-84 | Each change works at once | Unit: `CorrectionEngineTests`, `DiagnosticsSectionTests`, `GeneralSectionTests`, `HotkeyFieldsSectionTests`, `LayoutsAndHotkeysViewTests`, `ProgramsSectionTests`, `ProgramsViewTests`, `RuleOfferModelTests`, `RulesSectionTests`, `RulesViewTests`, `SettingsChangesTests`, `SettingsViewTests`, `SoundEffectsTests`, `SoundFieldsSectionTests`, `SoundsAndDiagnosticsViewTests`, `SwitcherProgramTests`, `TelemetryExportTests`, `TrayMenuModelTests`, `WorkingLayoutsSectionTests` | - |
| FR-85 | The settings window has its last size and state, also after a restart | Unit: `SettingsChangesTests`, `SettingsStoreTests`, `SettingsWindowTests`, `SwitcherProgramTests`<br>Input: `SettingsWindowSizeTests` | - |
| FR-86 | The section "General" shows the name, the version without the commit and a link to the repository, in both languages | Unit: `GeneralSectionTests`, `ProgramVersionTests`, `SettingsViewTests` | - |

### Sounds

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-90 | The two events have two different sounds | Unit: `SoundEffectsTests`, `SoundSynthesizerTests` | K9 |
| FR-91 | All sounds or one of them can be turned off | Unit: `AppSettingsTests`, `SoundEffectsTests`, `SoundFieldsSectionTests`, `TrayMenuIconsTests`, `TrayMenuModelTests` | K10 |
| FR-92 | The shipped sounds come from our own source, and the user can choose a WAV file | Unit: `AppSettingsTests`, `SoundEffectsTests`, `SoundFieldsSectionTests`, `SoundSynthesizerTests`, `SoundsAndDiagnosticsViewTests`, `WaveSoundTests` | - |
| FR-93 | A missing file or a hanging audio device stops nothing | Unit: `SoundEffectsTests`, `SoundFieldsSectionTests`, `WaveSoundTests` | K9 |
| FR-94 | Without a change of the text there is no sound | Unit: `CorrectionEngineTests`, `SelectionConversionTests`, `SelectionConverterTests`, `SoundEffectsTests` | K5 |

### Statistics

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-110 | The numbers of 7 and 30 days and of the whole time, also with days without corrections and after midnight | Unit: `CorrectionCountsTests`, `CorrectionHistoryTests`, `StatisticsCollectorTests`, `StatisticsSectionTests`, `SwitcherProgramTests` | - |
| FR-111 | The share without an undo is rounded down. Without corrections there is a dash | Unit: `CorrectionCountsTests`, `StatisticsSectionTests` | - |
| FR-112 | The chart has each day with its kinds and directions, and the keyboard reaches it | Unit: `CorrectionCountsTests`, `CorrectionHistoryTests`, `StatisticsSectionTests`, `StatisticsViewTests` | - |
| FR-113 | Nothing is counted or written before the user turns it on. It works without telemetry. The switch keeps its place | Unit: `StatisticsCollectorTests`, `StatisticsSectionTests`, `StatisticsViewTests`, `SwitcherProgramTests` | - |
| FR-114 | Turning it off keeps the numbers. The deletion asks first and also deletes the copies | Unit: `StatisticsCollectorTests`, `StatisticsSectionTests`, `StatisticsStoreTests`, `StatisticsViewTests`, `SwitcherProgramTests` | - |
| FR-115 | Only the first `Pause` for a word counts | Unit: `CorrectionCountsTests`, `CorrectionEngineTests`, `SwitcherProgramTests` | - |

### Start

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| FR-100 | A second start opens the settings of the first one and ends | Unit: `ProgramInstanceTests`, `SwitcherProgramTests`<br>Input: `InterfaceMemoryTests`, `SecondStartTests` | S4 |
| FR-101 | A running Punto Switcher gives one warning. The tests only pretend that it runs | Unit: `AllWindowsTests`, `ClosedWindowTests`, `ProblemModelTests`, `SwitcherProgramTests`<br>Input: `MessageFocusTests`<br>On demand: `ClosedWindowTests` | - |

### Detection of the language

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| AL-1 | The dictionary has the words, their forms and their frequency | Unit: `DetectionOptionsTests`, `FrequencyListTests`, `HunspellExpanderTests`, `LanguageDetectorTests`, `LanguageModelTests`, `ShippedDataTests`, `WordAlphabetTests`, `WordInfoTests`, `WordListTests`, `WordMergerTests` | - |
| AL-2 | The trigrams judge unknown words | Unit: `LanguageDetectorTests`, `LanguageModelTests`, `ShippedDataTests`, `TrigramCounterTests`, `TrigramModelTests` | - |
| AL-3 | The language of the previous words counts | Unit: `CorrectionEngineTests`, `InputBufferTests`, `LanguageDetectorTests`, `WordCorrectorTests`<br>Quality: `DetectionQualityTests`, `QualityMeasurementTests` | - |
| AL-4 | Without a clear margin the text stays | Unit: `AutomationFieldReaderTests`, `CorrectionEngineTests`, `FocusTrackerTests`, `InputBufferTests`, `InputHandlerTests`, `LanguageDetectorTests`, `LetterCaseCorrectorTests`, `ShippedDataTests`, `WordCorrectorTests`, `WordRuleSetTests`<br>Quality: `DetectionQualityTests`, `RestOfWordTests` | K2 |
| AL-5 | Inside a word and in the careful mode the margin is higher | Unit: `DetectionOptionsTests`, `LanguageDetectorTests`, `WordCorrectorTests` | - |
| AL-6 | A short word needs the dictionary and the context. At the start of a phrase in the normal mode a high frequency is enough, but not in the careful mode or in a terminal | Unit: `CorrectionEngineTests`, `InputBufferTests`, `LanguageDetectorTests` | - |
| AL-7 | The same sources give the same files, and damaged files are refused. The tests use small sources; no test builds the shipped files again | Unit: `DataBuilderTests`, `FrequencyListTests`, `HunspellExpanderTests`, `LanguageModelTests`, `ShippedDataTests`, `SourceCacheTests`, `TrigramModelTests`, `WordListTests` | - |
| AL-8 | The files, the authors and the licences are in the program folder. That no code comes from a GPL project is a matter of the review | Unit: `DataBuilderTests`, `ShippedDataTests`, `SoundSynthesizerTests`, `SwitcherProgramTests` | - |

### Speed and reliability

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| NFR-1 | The 99th percentile of a key event is below 25 ms, measured in the hook of the program with emulated keys | Unit: `CorrectionEngineTests`, `InputHandlerTests`, `KeyboardLayoutTests`, `LanguageDetectorTests`, `LetterCaseCorrectorTests`, `SoundEffectsTests`, `SwitcherProgramTests`, `TypedTextSearchTests`, `WordCorrectorTests`, `WordListTests`, `WordRuleSetTests`<br>Input: `ProgramTests`, `ReplacementTests`<br>Quality: `LatencyTests` | - |
| NFR-2 | A full log queue and a hanging disk do not hold the hook, and decisions allocate nothing. No test can exclude every disk access; the review has to see it | Unit: `CorrectionCountsTests`, `FocusTrackerTests`, `InputBufferTests`, `InputThreadTests`, `LanguageDetectorTests`, `LogFilesTests`, `StatisticsCollectorTests`, `WordCorrectorTests` | - |
| NFR-3 | Work from many threads runs in its order on one thread, and old readings are ignored. The tests show single cases, not that no race exists | Unit: `AutomationFieldReaderTests`, `FieldQuestionsTests`, `FocusThreadTests`, `HeldKeysTests`, `InputThreadTests`, `LayoutReaderTests`, `TrayIconTests`, `WorkQueueTests`<br>Input: `FocusThreadTests` | - |
| NFR-4 | If the focus moves during a replacement, nothing is typed into the other window | Unit: `CorrectionEngineTests`, `HeldKeysTests`, `ReplacerTests`, `SelectionConverterTests`<br>Input: `ReplacementTests` | W6 |
| NFR-5 | A removed hook is noticed and installed again | Unit: `HookWatchdogTests`, `InputHandlerTests`, `InputSystemTests`, `InputThreadTests`<br>Input: `InputThreadTests`, `ProgramTests` | K6, K7 |
| NFR-6 | After errors, time limits, the end or a kill of the program, the keyboard works | Unit: `FieldQuestionsTests`, `FocusSystemTests`, `FocusThreadTests`, `FocusTrackerTests`, `HeldKeysTests`, `InputHandlerTests`, `InputThreadTests`, `KeySenderTests`, `LayoutSwitcherTests`, `LogFilesBusyComputerTests`, `LogFilesTests`, `ProgramLogTests`, `ReplacementSystemTests`, `ReplacementThreadTests`, `ReplacerTests`, `SelectionConverterTests`, `SelectionThreadTests`, `SwitcherProgramTests`, `TrayIconTests`<br>Input: `InputThreadTests`, `ProgramTests`, `SelectionTests` | - |
| NFR-7 | Programs that do not answer the question about the field are usable. The proof is the list of [checked programs](compatibility-checks.md#checked-programs) | Unit: `FieldQuestionsTests`, `FocusTrackerTests` | B1 to B7 in each program |

### Packages

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| DEP-1 | The framework-dependent archive starts with the installed .NET, corrects a word and does not start without .NET | Input: `ReleaseTests` | - |
| DEP-2 | The self-contained archive starts with its own .NET where no installed one can be found, and corrects a word | Input: `ReleaseTests` | - |
| DEP-3 | One script builds and checks both archives. Both use the same settings file, and the program knows which package it is | Unit: `TelemetryEventsTests`<br>Input: `ReleaseTests` | - |

### Privacy

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| SEC-1 | Without telemetry the process has no connection and no network library. Telemetry reaches only this computer. The build bans network APIs | Unit: `AppSettingsTests`, `ArchitectureTests`, `DiagnosticsSectionTests`, `LoopbackConnectionsTests`, `RunningProgramsTests`, `SoundEffectsTests`, `SoundFieldsSectionTests`, `TelemetryAddressTests`, `TelemetryExportTests`<br>Input: `ProgramTests` | - |
| SEC-2 | Typed text is overwritten in memory and never shown by `ToString()` or an error. A word is saved only after a yes | Unit: `HookWatchdogTests`, `HotkeyTests`, `InputBufferTests`, `KeyboardLayoutTests`, `LanguageDetectorTests`, `LanguageModelTests`, `LetterCaseCorrectorTests`, `ProgramLogTests`, `ProgramsSectionTests`, `ReplacerTests`, `RuleOfferModelTests`, `SelectionConverterTests`, `SwitcherProgramTests`, `WordCorrectorTests`, `WordRuleSetTests`, `WordRuleTests`, `WorkingLayoutsTests`<br>Input: `SelectionTests` | - |
| SEC-3 | The log, the telemetry and the error reports have no typed text, clipboard content or window title | Unit: `AutomationFieldReaderTests`, `InputBufferTests`, `KeyClassifierTests`, `LogFilesTests`, `ProblemMessageTests`, `ProgramLogTests`, `ProgramsSectionTests`, `RuleOfferModelTests`, `SelectionConverterTests`, `SettingsStoreTests`, `SoundEffectsTests`, `SwitcherProgramTests`, `TelemetryEventsTests`<br>Input: `ProgramTests` | - |
| SEC-4 | In a password field nothing is processed, also before the program knows the field | Unit: `AutomationFieldReaderTests`, `CorrectionEngineTests`, `FocusSystemTests`, `FocusThreadTests`, `FocusTrackerTests`, `InputBufferTests`, `InputHandlerTests`, `SelectionConverterTests`<br>Input: `FocusThreadTests`, `ProgramTests` | W5 |
| SEC-5 | The lock of the computer and a change of the desktop reset the buffer. Open: a real UAC prompt | Unit: `CorrectionEngineTests`, `FocusTrackerTests`, `InputBufferTests`, `InputHandlerTests`, `InputSystemTests`, `InputThreadTests`, `KeyTranslatorTests`, `SwitcherProgramTests` | K6 |
| SEC-6 | The file has only counters and days | Unit: `StatisticsStoreTests`, `SwitcherProgramTests` | - |

### Settings file and log

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| CFG-1 | The settings are in the program folder. A folder without write access gives a message | Unit: `DiagnosticsSectionTests`, `LogFilesTests`, `ProblemModelTests`, `RuleOfferModelTests`, `SettingsChangesTests`, `SettingsStoreTests`, `SettingsViewTests`, `SwitcherProgramTests` | - |
| CFG-2 | The file is replaced in one step. A damaged file is kept as a copy. A power failure during the writing is not tested | Unit: `ProblemModelTests`, `SettingsStoreTests`, `SwitcherProgramTests` | - |
| CFG-3 | The file is replaced in one step at most every 5 minutes, old days become a sum, and a damaged file is kept as a copy. A power failure during the writing is not tested | Unit: `CorrectionHistoryTests`, `StatisticsCollectorTests`, `StatisticsSectionTests`, `StatisticsStoreTests`, `SwitcherProgramTests` | - |
| LOG-1 | The three levels are written | Unit: `DiagnosticsSectionTests`, `LogFilesTests`, `LogFolderTests`, `ProgramLogTests` | - |
| LOG-2 | Each day has a new file in `logs` | Unit: `DiagnosticsSectionTests`, `LogFileNameTests`, `LogFilesBusyComputerTests`, `LogFilesTests`, `LogFolderTests` | - |
| LOG-3 | The log can be turned off, and its level can be chosen | Unit: `AppSettingsTests`, `DiagnosticsSectionTests`, `LogFilesTests`, `SwitcherProgramTests` | - |
| LOG-4 | Old files are deleted, and the size of a file has a limit | Unit: `AppSettingsTests`, `DiagnosticsSectionTests`, `LogFileNameTests`, `LogFilesTests`, `LogFolderTests` | - |

### Telemetry

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| TEL-1 | It is off by default and accepts only a local address | Unit: `AppSettingsTests`, `DiagnosticsSectionTests`, `LoopbackConnectionsTests`, `SoundsAndDiagnosticsViewTests`, `SwitcherProgramTests`, `TelemetryEventsTests`, `TelemetryExportTests`<br>Input: `ProgramTests` | - |
| TEL-2 | A receiver that hangs or is missing delays nothing | Unit: `TelemetryExportTests` | - |
| TEL-3 | Single keys give no traces | Unit: `TelemetryEventsTests`<br>Input: `ProgramTests` | - |
| TEL-4 | The traces and metrics are exactly those of the PRD and have only allowed values. A process name needs a permission | Unit: `AppSettingsTests`, `CorrectionEngineTests`, `DiagnosticsSectionTests`, `ReplacerTests`, `SwitcherProgramTests`, `TelemetryEventsTests`<br>Input: `ProgramTests` | - |
| TEL-5 | Log entries are sent with the id of their trace | Unit: `TelemetryEventsTests`, `TelemetryExportTests` | - |

### Tests and quality

| Requirement | What is checked | Automatic tests | By hand |
|---|---|---|---|
| TST-2 | The input tests check the text, the cursor and the layout, and CI runs each of them | Unit: `PartTests`<br>Input: `ProgramTests` | - |
| TST-3 | The quality and the latency are measured, and the measurement itself is right | Unit: `SentenceSamplerTests`<br>Input: `ProgramTests`, `ReplacementTests`<br>Quality: `LatencyTests`, `LongShiftTests`, `QualityMeasurementTests`, `RestOfWordTests`, `TechnicalTextTests` | - |
| TST-5 | This list fits the PRD and the tests | Unit: `TestCaseListTests` | - |
| TST-6 | A search over the log and the telemetry finds no typed text. The check with the Aspire Dashboard was made [once by hand](quality.md#telemetry-in-the-aspire-dashboard) | Unit: `ProgramLogTests`, `TypedTextSearchTests`<br>Input: `ProgramTests` | - |
| CI-4 | The quality stays above the thresholds in `thresholds.json` | Quality: `DetectionQualityTests`, `LongShiftTests`, `QualityMeasurementTests`, `RestOfWordTests`, `TechnicalTextTests` | - |

## Tests without a requirement

The PRD does not speak about these things, but an error in them would be visible or would hide other errors.

| Class | What it checks |
|---|---|
| `AppIconTests` | The icon of the program file comes from its source and is easy to see |
| `ViewPictureTests` | A helper of the tests for the memory does not keep a view itself |
| `WindowIconTests` | The program file and the settings window have the icon in all sizes |
