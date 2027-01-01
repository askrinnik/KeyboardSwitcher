# Quality and latency

Requirement ids refer to [PRD.md](PRD.md). The core was measured on 2026-12-26 in stage 2, after the
[reduction of the known errors](#reduction-of-the-known-errors), the
[whole input path](#latency-of-the-whole-input-path) before it.

## Result

The core meets every quality target of the PRD in both modes and both languages. One decision takes some microseconds,
which is a very small part of the 25 ms of NFR-1. The first decision after the start is the exception: it took between
6 ms and 50 ms, because the runtime compiles the code at that moment. Stage 2 has to make a decision before it installs
the keyboard hook.

## Quality

The numbers are from the `final` sentences, which were not used for the tuning. All decisions go through
`WordCorrector` with the data files and the rules of a new installation.

| Target of the PRD | Mode | Russian | English |
|---|---|---|---|
| False corrections: at most 0.1% | Normal | 0.000% (0 of 38,175) | 0.006% (3 of 50,828) |
| | Careful | 0.000% (0 of 38,175) | 0.004% (2 of 50,828) |
| Fixed words of 4 letters and more: at least 98% | Normal | 99.94% | 99.97% |
| | Careful | 99.83% | 99.85% |
| Fixed words of 2-3 letters with context: at least 85% | Normal | 99.05% | 99.64% |
| | Careful | 98.48% | 98.60% |

A false correction is any change of a word that was typed correctly, also of the letter case only. Without context, so at
the start of a sentence, 98% of the words of 2-3 letters and 99% of the words of one letter are fixed in both languages,
see [Short words at the start of a phrase](#short-words-at-the-start-of-a-phrase). After a start in the wrong layout, 99%
of the sentences are right from the first word and 99.8% by the second.

## Technical text

`data/technical-text.tsv` has 332 lines of commands, paths, addresses, identifiers, versions, code, log lines and chat
messages of developers. The PRD has no target for it. The tests have limits with some reserve, so that a regression is
visible: at most 1% false corrections in the normal and 0.5% in the careful mode, at least 75% fixed.

| Final part | False, normal | False, careful | Fixed, normal | Fixed, careful |
|---|---|---|---|---|
| Commands | 0 of 189 | 0 of 189 | 77% | 76% |
| Paths | 0 of 65 | 0 of 65 | 80% | 80% |
| Addresses | 0 of 34 | 0 of 34 | 93% | 93% |
| Identifiers | 0 of 82 | 0 of 82 | 78% | 75% |
| Versions | 0 of 32 | 0 of 32 | 48% | 48% |
| Code | 0 of 149 | 0 of 149 | 79% | 74% |
| Log lines | 0 of 74 | 0 of 74 | 96% | 96% |
| Chat | 0 of 216 | 0 of 216 | 88% | 85% |
| **All** | **0.00% (0 of 841)** | **0.00% (0 of 841)** | **82%** | **80%** |

The tuning part gives nearly the same: 0.11% and 0% false corrections, 83% and 81% fixed. No constant of the core was
changed after this measurement.

## Long Shift

A word such as `ПРивет` is corrected only if the word list has it (FR-21), because `IEnumerable` has the same shape. The
condition has no constant. For the measurement, each word that the text writes with one capital is typed once with Shift
held for two letters, in the normal mode. "Before" is without the condition. The word list decides, however rare the word
is in it.

| Repaired, final part | Russian, before | Russian, after | English, before | English, after |
|---|---|---|---|---|
| 4 letters and more | 99.94% (3,216 of 3,218) | 97.42% (3,135) | 99.77% (3,517 of 3,525) | 94.55% (3,333) |
| 3 letters | 99.52% (1,672 of 1,680) | 99.52% | 95.17% (1,893 of 1,989) | 95.17% |
| Typed in the wrong layout too, all lengths | 99.27% (4,862 of 4,898) | 97.69% (4,785) | 97.88% (5,397 of 5,514) | 94.58% (5,215) |

- The condition loses 81 Russian and 184 English words. Most are names, for example `Татоэба` and `Ziri`; `Ziri`
  alone is 49 of them.
- If the layout is wrong too, it is still corrected, and an unknown word keeps its two capitals: `RHfvbyjh` becomes
  `КРаминор`. The layout is right as often as before: 99.33% and 99.71%.
- The tuning part gives nearly the same: 99.91% before and 97.02% after in Russian, 99.80% and 94.82% in English.
- In the technical text, 41 instead of 43 of 77 words are repaired. Most of the others are parts of names with marks or
  terms, which stay on purpose. In return, no correct word is changed any more: 0 instead of 2 of 841.
- After the deletion of unknown text a word can be the rest of a longer one (FR-60). Its letter case is corrected only if
  its layout is corrected too and the word is known. Measured once with the tuning part, typed in the wrong layout too:
  2,240 of 2,314 Russian and 1,782 of 1,886 English words of 5 letters and more are repaired, before nearly none. Of
  638,924 ends of correct words, each in both layouts, none got a wrong letter case.

## Short words at the start of a phrase

The first word of a phrase has no context. A word of one or two letters is corrected there in the normal mode if the
other reading has a score of 13.5 or more, which is about 730 uses per million, and the usual margin of 4 (AL-6). The
condition was found with the tuning part:

| Keys | Meant | Score | Score of the keys as English text | Margin |
|---|---|---|---|---|
| `b` | и | 16.8 | not known | 28.0 |
| `lf` | да | 15.8 | not known | 18.3 |
| `yt` | не | 17.2 | 3.8 | 13.3 |
| `ns` | ты | 16.7 | 6.0 | 10.7 |
| `vs` | мы | 15.8 | 7.0 | 8.8 |
| `bp` | из | 14.8 | 8.3 | 6.5 |
| `ye` | ну | 14.8 | 9.5 | 5.3 |

`ye` is in the English word list, but none of the 6,000 English sentences begins with it or with another row of the
table, while 11 of the 6,000 Russian sentences begin with "ну".

| Both languages, normal mode | Tuning, before | Tuning, after | Final, before | Final, after |
|---|---|---|---|---|
| Fixed, 2-3 letters without context | 60.5% | 97.6% | 62.6% | 98.0% |
| Fixed, 1 letter without context | 0% | 99.1% | 0% | 98.6% |
| Wrong start: right at word 1 | 65.0% | 98.7% | 66.3% | 98.8% |
| False corrections, sentences | 4 | 4 | 3 | 3 |
| False corrections, technical text | 1 | 1 | 0 | 0 |

- One letter is corrected only before a space. `b` with a mark or before Enter can be an answer or an item of a list.
- After two letters also Enter, Tab and a mark are possible, but the key must type `.`, `,`, `?`, `!`, `:` or `;` in the
  other layout. So `yt-dlp` stays.
- The Russian short forms `шт`, `ща`, `гы` and `гр` stay, because the samples do not have them but chats do. The price:
  the English "in", "of" and "us" are not fixed at the start of a phrase. "In" and "of" begin 1% of the English tuning
  sentences.
- As a stricter test, every word of the tuning text was typed as if it began a phrase. Of 19,608 words of one or two
  letters 5 were changed wrongly: `C`, `B`, `c`, `kb` and `ns`.

## Reduction of the known errors

Three changes of stage 2, made one after the other and tuned on the tuning data only. The final data was measured once
before them and once after them. All numbers are for both languages together in the normal mode:

| Value | Before | 1. Short unknown words | 2. More terms | 3. Quotation marks | Final, before | Final, after |
|---|---|---|---|---|---|---|
| False corrections, sentences | 4 | 4 | 4 | 4 | 5 | 3 |
| False corrections, technical text | 2 | 1 | 1 | 1 | 4 | 2 |
| Fixed, 4 letters and more | 99.936% | 99.936% | 99.936% | 99.936% | 99.951% | 99.951% |
| Fixed, 2-3 letters with context | 99.437% | 99.355% | 99.355% | 99.400% | 99.451% | 99.459% |
| Fixed, 2-3 letters without context | 60.595% | 60.502% | 60.502% | 60.502% | 62.562% | 62.562% |
| Fixed, 1 letter with context | 98.136% | 98.136% | 98.136% | 98.644% | 97.739% | 98.304% |
| Fixed, technical text | 81.2% | 80.1% | 81.6% | 81.6% | 81.1% | 80.6% |

1. An unknown word of up to three letters is not changed to a word with less than one use per million words. Most such
   rows of letters are abbreviations. In the tuning sentences this costs 19 of 24,175 words with context and 5 of 5,375
   without it. Longer words lose nothing. In English the 2-3 letters with context are therefore slightly worse than
   before: 99.64% instead of 99.68% in the final sentences.
2. Our own list has 274 more terms. A term is left out if its keys are a usual Russian word or short form, for example
   `deps` (`вузы`), `ide` (`шву`) and `ps` (`зы`).
3. A quotation mark that has another character in the other layout does not protect a short frequent word, and does not
   count as a letter of an abbreviation.

## Latency and memory

Release build, a fast laptop processor of 2023 with 32 threads, Windows 11 x64. The ranges are from several runs.

| Value | Result |
|---|---|
| Decision at the end of a word (267,891 decisions) | median 0.5-0.9 µs, 99th percentile 2.0-2.7 µs, maximum 0.2-2.9 ms |
| Decision inside a word (1,254,068 decisions) | median 0.4-0.7 µs, 99th percentile 1.5-2.1 µs, maximum 0.3-3.5 ms |
| First decision after the start | usually 6-17 ms, up to 50 ms on a busy machine |
| Load of all data files | usually 50-170 ms, up to 410 ms on a busy machine |
| Managed memory after the load | 8.5 MB |
| Working set | 53 MB for the whole test process, 12 MB of it from the load |

This is the time of the decision only. The hook, the buffer and the change of the text are not in it, see the next
section. The reduction of the known errors did not change it noticeably: four runs of the old and the new version in turn
gave medians of 0.4-1.0 and 0.5-0.6 µs at the end of a word. The data files grew by 1.3 KB of 4.0 MB. A test
fails if the 99th percentile is 1 ms or more. The maximum has no limit, because it shows pauses of the system and of the
garbage collection.

## Latency of the whole input path

NFR-1 limits the time of one key event in the keyboard hook: the 99th percentile must be below 25 ms. The input tests
measure it in two ways, with emulated keys and a text field in another process:

| Way | What it is | Resolution |
|---|---|---|
| Program | `KeyboardSwitcher.exe` with telemetry on; a receiver in the test reads `keyboardswitcher.hook.duration` | Buckets with the bounds 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 25 ms and more, so a percentile is an upper limit; the maximum is exact |
| Same threads in the test | The hook, the engine and the replacement of the program, connected by the test | Exact time of each event, with the way to the next hook of Windows |

The program does not tell which keys were typed (TEL-3). So its numbers for one kind of key are upper limits: they assume
that all slow events were of this kind.

Conditions: GitHub-hosted `windows-latest` runner, Release build, 120 rounds of six words, two of which start a
correction. The runner is shared, and the other test projects run at the same time. All numbers of this section are from
two CI runs of 2026-12-26, written as "first / second". Two runs show the size and not the variation.

| Value | Median | 99th percentile | Maximum |
|---|---|---|---|
| Program: all key events (7,819) | at most 0.01 / 0.01 ms | at most 0.25 / 0.25 ms | 1.396 / 1.110 ms |
| Program: letters (3,120), upper limit | at most 0.025 / 0.025 ms | at most 0.25 / 0.5 ms | - |
| Program: boundary keys (720), upper limit | at most 0.1 / 0.25 ms | at most 0.5 / 0.5 ms | - |
| Same threads: letters (2,760) | 0.017 / 0.015 ms | 0.184 / 0.310 ms | 0.338 / 0.438 ms |
| Same threads: boundary keys (480) | 0.016 / 0.016 ms | 0.076 / 0.349 ms | 0.105 / 0.439 ms |

The tests fail if a 99th percentile is not below 25 ms. The maximum has no limit in the PRD and none in the tests.

A correction takes longer than its key event, because it runs on another thread while the next keys are held.
With the threads in the test process:

| Value | Median | 95th percentile | Maximum |
|---|---|---|---|
| Boundary key to the finished text (60 corrections) | 11.3 / 14.2 ms | 14.8 / 17.7 ms | 16.4 / 19.6 ms |
| Boundary key to the confirmed layout (60 corrections) | 5.4 / 6.5 ms | 6.9 / 8.4 ms | 10.0 / 10.6 ms |
| Hotkey for the selected text, measured with `Ctrl+Pause`, to the converted text and the restored clipboard (40 conversions) | 38.7 / 40.7 ms | 39.5 / 42.7 ms | 40.6 / 44.7 ms |

The PRD has no targets for the start, the memory and the processor time. The tests only show them:

| Value | Result |
|---|---|
| Start of the process to the working hook | 339 / 523 ms |
| Working set after the start and after 3,840 keys | 87 and 100 MB / 87 and 101 MB |
| Private memory after the start and after 3,840 keys | 35 and 44 MB / 35 and 44 MB |
| Processor time of the start | 625 / 734 ms |
| Processor time for 3,840 keys with 240 corrections, telemetry on | 3,516 / 3,938 ms |
| Processor time without a key, telemetry on | 94 ms in 5 s / 156 ms in 10 s |
| Processor time without a key, telemetry off | not measured / 172 ms in 10 s |

The second run also shows the threads. Windows counts this time in steps of about 16 ms, so small values are rough:

- **Without a key:** 109 ms (telemetry on) and 125 ms (off) of the 10 s are the .NET compiler, which optimises methods in
  the background after the start. This work should end after a while, but no run was long enough to show that. The threads
  that follow the focus used 32 and 47 ms, less than 0.5% of one core.
- **With keys:** the replacement used 1,375 ms, the compiler 1,312 ms and the input thread 984 ms. The replacement is about
  6 ms for each of the 240 corrections. It sleeps between two checks of the layout and does not spin.

## Interface

The input tests measure the interface on the same runners. Two values have a limit: 300 ms for the icon (FR-73) and, in
the test, 100 ms for the first menu. For the rest the PRD has no targets, so the tests only show it. The numbers are from
three CI runs of the same commit on 2026-12-27, written as "first / second / third". The runners differ in speed.

| Time from a change to the new tray icon (30 rounds) | Median | 95th percentile | Maximum |
|---|---|---|---|
| Layout changed without a key | 103.7 / 105.6 / 119.7 ms | 201.3 / 200.7 / 203.1 ms | 201.4 / 207.5 / 203.2 ms |
| Another field | 2.2 / 1.6 / 1.9 ms | 2.8 / 1.9 / 2.5 ms | 3.4 / 2.7 / 3.1 ms |
| A setting | 0.4 / 0.3 / 0.3 ms | 0.6 / 0.6 / 0.4 ms | 2.0 / 1.5 / 1.7 ms |

All are below 300 ms. The program asks Windows for the layout five times a second, so a change without a key takes up to
200 ms.

| Start | Result |
|---|---|
| Start of the process to the working hook (one start) | 361 / 333 / 339 ms |
| Start of the process to the tray icon (5 starts) | 407 / 365 / 372 ms |
| Start of the process to the working hook (5 starts) | 401 / 355 / 364 ms |
| Start of the process to the prepared menu (one start, 2027-01-01) | 632 / 748 / 539 ms |

| Opening | First time | Later (4 times), median and maximum |
|---|---|---|
| Menu (2027-01-01) | 61 / 81 / 46 ms | 39 / 44 / 20 ms, at most 82 ms |
| Settings window | 175 / 147 / 158 ms | 57 / 55 / 43 ms, at most 85 ms |

The program loads WPF and its theme when it is idle after the start, so the first menu does not wait for them. Before
this change the first menu needed 201 to 385 ms. All windows are drawn by software, because WPF took the graphics card
again for each menu. In 195 readings during the opening of menus the cursor was never busy. The runners have no graphics
card like the one of a normal computer, so they do not show what software drawing saves there.

The rows with the date 2027-01-01 are from three later CI runs of one commit. Since then the program also prepares the
first popup. In the four runs before this change the first menu needed 65 to 89 ms, and once it had needed 102 ms. The
slowest of the new runs has 19 ms left to the limit of the test. What remains is mostly the window that gets the focus:
24 to 39 ms, and 8 to 20 ms later. The preparation cannot set the focus, because that can take the foreground from the
user.

The log has the time of each opening and its steps. A garbage collection can fall into an opening: it took 30 ms of the
slowest later one in the second run, and 38 ms of one with 92 ms in an earlier run.

| Memory of the program with the interface | Working set | Private memory |
|---|---|---|
| After the start, with the prepared menu | 109 / 108 / 108 MB | 38 / 37 / 37 MB |
| After the first menu | 123 / 123 / 123 MB | 44 / 43 / 43 MB |
| After the first settings window, still open | 153 / 153 / 153 MB | 64 / 63 / 63 MB |
| After closing it | 151 / 151 / 151 MB | 64 / 63 / 63 MB |
| After 5 menus and settings windows | 171 / 163 / 171 MB | 79 / 70 / 78 MB |

The test chooses "Settings" in the menu by UI Automation, like a screen reader, and did not release the parts of the
menu that it had read. The growth of 2 to 3 MB with each further opening belongs to this measurement: it
was gone in the longer run of the next section, which releases these parts.

## Memory after many windows and many keys

No closed window stays in the memory, and the growth ends within the first 10 openings. Typing does not fill the
memory either. The growth that an earlier measurement showed came from the measurement itself.

### The real program

An input test opens the windows on a GitHub-hosted runner and reads the values from outside. One CI run of 2026-12-26,
after 1 / 10 / 50 / 100 rounds. It was before the prepared menu and the software drawing:

| Round | Managed memory | Private memory | Handles |
|---|---|---|---|
| Menu | 11.24 / 11.33 / 11.36 / 11.34 MB | 66 / 70 / 69 / 61 MB | 630 / 690 / 698 / 692 |
| Settings, by a second start | 11.64 / 11.93 / 11.97 / 11.93 MB | 69 / 71 / 79 / 70 MB | 622 / 630 / 634 / 634 |
| Menu and settings by UI Automation | 12.10 / 12.32 / 12.43 / 12.26 MB | 73 / 72 / 80 / 73 MB | 662 / 649 / 652 / 649 |

- The private memory goes up and down between 60 and 88 MB without a trend. Before the first window it was 31 MB.
- The program has at most 36 GDI and 59 USER objects.
- With the prepared menu and software drawing the private memory is 36 to 38 MB before the first window and 46 to
  79 MB after 10 rounds, in three CI runs of 2026-12-27. The 100 rounds were not repeated.
- The managed memory was read after full collections with a temporary tool over the diagnostic port of .NET. The tool
  is not in the repository, so the input tests show only the other values.
- WPF keeps a whole menu as long as another program holds a part of it. In a run where the test did not release these
  parts, the managed memory grew by 0.147 MB with each round, from 12.23 to 26.70 MB. A screen reader that holds such
  parts would have the same effect until it releases them.

### Windows that are never shown

Unit tests prove for the settings window with all its sections, the menu, the problems and the offer that a closed
window leaves the managed memory, also with the objects that WPF creates for a screen reader. The problems and the
offer were measured only in this way, never on a screen.

100 windows of each kind on a computer with Windows 11 and two graphics cards, Release build, on 2026-12-26:

- **Managed memory:** about 4 MB, without growth after the 10th window.
- **Handles with a graphics card:** each settings window leaves two handles, each other window about one. From the
  100th to the 1,000th settings window the process got 1,799 handles and 51 MB of private memory more.
- **Handles when software draws:** no growth. From the 100th to the 1,000th settings window it was 1 handle and no
  memory. The program draws all its windows in this way now.
- **Cause of the handles:** not the code of the program, because an empty window of WPF leaves them too. The driver of
  the graphics card is an assumption, not proved. The runner in the table above has no such graphics card, so the real
  program was not measured with one.

### Typing

300,000 keys, about 17 hours of fast typing without a break (300 keys a minute), went through all threads of the
program, without the real Windows and without a window. After 50,000 / 150,000 / 300,000 keys the managed memory was
10.40 MB each time, with 10.38 MB after the start. The private memory was 52 / 44 / 42 MB, and the process had 339 /
341 / 342 handles. The dictionaries are 8.5 MB of the managed memory.

## Telemetry in the Aspire Dashboard

Checked once on 2026-12-26 with the Aspire Dashboard 13 in Docker (TST-6). All threads of the program ran with an
emulated keyboard and text field, because the real hook would have taken the keyboard of the computer. The dashboard
showed the log entries, the traces and the metrics of the PRD. Two counters appear only after their first event:
`replacement.failures` and `hook.reinstalls`. The logs and traces that the dashboard returned had no typed text. The
input tests check the same with the real program and an own receiver.

Checked again on 2027-01-01 with version 0.3.4, a physical keyboard and the Aspire Dashboard 17.0.1. The traces, the
metrics and the log entries of an automatic correction, its undoing and a converted selection were there. The name of
the process was in the traces only after the user had allowed it.

## How to repeat

```shell
dotnet build src/KeyboardSwitcher.slnx -c Release
dotnet run --project src/KeyboardSwitcher.QualityTests -c Release --no-build -- -showliveoutput
```

The input tests take the keyboard; the [developer guide](development.md#input-tests) has their command. For the
latency of the core on a quiet machine add `-class "*LatencyTests"`. In GitHub Actions the reports are on the summary
page of the run.

The memory after many windows and many keys, one case for each process, in the folder of the built
`KeyboardSwitcher.App.Tests`:

```shell
./KeyboardSwitcher.App.Tests.exe -preEnumerateTheories -explicit only -displayName "*(kind: Menu, hasScreenReader: False, isSoftware: False)"
./KeyboardSwitcher.App.Tests.exe -explicit only -class "*TypingMemoryTests"
```

The input tests `InterfaceMemoryTests` measure the real program from outside. They open 10 menus and settings windows; the
variable `KEYBOARDSWITCHER_MEMORY_ROUNDS` sets another number.

## Limits

- The sentences are clean text of Tatoeba without typing errors. Real chats have more names, slang and errors.
- The technical text is small and written by this project. One error changes its rate by 0.12%, so small differences mean
  nothing. It was written before the first measurement and was not changed after it.
- The user is simulated: takes back a false correction at once, and goes on in the right layout after a correction. A line is one phrase. Editing, `Pause` and Caps Lock are not simulated.
- Words that no layout can type, such as "naïve", do not count: 40 in the final sentences. Numbers and marks without a
  letter do not count either.
- The mark after a fixed word is always right in the samples, because it follows the layout of the word (FR-13). Before
  this change 1.3% of the fixed words had a wrong mark after them. A mark that is meant as typed changes too, see below.

## Known errors

| Example | What happens | Cause |
|---|---|---|
| `ТАтоэба`, `ZIri` | Stay as typed | The word list does not have the name, so it can be a type such as `IEnumerable` (FR-21) |
| `gb` in a Russian phrase | Becomes `пи` in the normal mode | Both readings are known, and the context decides |
| `HFCs`; `v,` with a wrong context | Become `РАСы`, `мб` | The other reading is a known word |
| `AEneas` | Becomes `Aeneas` in the normal mode | The shape of a long Shift, and the word list has the name with one capital |
| `руку`, `луны`; `here` in a Russian phrase | Stay in the wrong layout | The keys are a frequent word of the other language: `here`, `keys`, `руку` |
| `США`, `TV`, `OK` | Often stay in the wrong layout | A short word in capitals is protected as an abbreviation (FR-17) |
| `"Да`, `"Я` | The word is fixed after Russian text, but the mark before it stays `@` | The mark is a boundary, and only the marks after a word follow it (FR-13) |
| `ntcn/file` at the start of a phrase | Becomes `тест.`, and the rest is typed in the Russian layout | The first part of the path is a frequent word in the other layout, and the mark follows it (FR-13) |
| `"Да` at the start of a phrase, `"да`, `"ДА` | Stay in the wrong layout | After the mark `@` two letters need a context. A small letter or capitals after `@` can be a user name or an abbreviation |
| `@Yt` in a Russian phrase | Becomes `@Не` | A short name with a capital letter that has the keys of a very frequent word |
| `сап` in an English phrase | Becomes `cfg` | The term is more probable there than the rare word |
| `ire`, `oat`, `cis` and other rare words of 2-3 letters | Stay in the wrong layout | A short unknown word is only changed to a word with one use per million or more |
| `Из-за` at the start of a phrase | Stays in the wrong layout | A hyphen after two letters can belong to an identifier such as `yt-dlp`, so `Из` needs a context (AL-6) |
| `kb`, `ns`, `c` at the start of a phrase | Become `ли`, `ты`, `с` in the normal mode | The keys are a very frequent Russian word (AL-6). After a number or an English word they stay |
| `x`, `n`, `v22`, `3f9c1b7` | Stay in the wrong layout | `x` and `n` are the keys of rare words, and words with digits are protected (FR-17). They are two thirds of the technical words that are not fixed |

A user can protect such words with a rule "do not correct" (FR-50), or add developer programs to the careful mode
(FR-40).
