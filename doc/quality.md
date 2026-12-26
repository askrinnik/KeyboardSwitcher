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
the start of a sentence, 60% of the Russian and 65% of the English words of 2-3 letters are fixed, and no word of one
letter. After a start in the wrong layout, 66% of the sentences are right from the first word and 99.8% by the second.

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
| Code | 0 of 149 | 0 of 149 | 77% | 74% |
| Log lines | 0 of 74 | 0 of 74 | 96% | 96% |
| Chat | 0 of 216 | 0 of 216 | 87% | 85% |
| **All** | **0.00% (0 of 841)** | **0.00% (0 of 841)** | **81%** | **80%** |

The tuning part gives nearly the same: 0.11% and 0% false corrections, 82% and 81% fixed. No constant of the core was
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
| `Ctrl+Pause` to the converted text and the restored clipboard (40 conversions) | 38.7 / 40.7 ms | 39.5 / 42.7 ms | 40.6 / 44.7 ms |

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

The input tests measure the interface on the same runners. Only the icon has a limit in the PRD: 300 ms (FR-73). For the
rest the PRD has no targets, so the tests only show it. The numbers are from three
CI runs of the same commit on 2026-12-26, written as "first / second / third". The runners differ in speed.

| Time from a change to the new tray icon (30 rounds) | Median | 95th percentile | Maximum |
|---|---|---|---|
| Layout changed without a key | 103.8 / 103.1 / 115.7 ms | 200.2 / 204.7 / 207.8 ms | 202.4 / 206.0 / 208.1 ms |
| Another field | 1.3 / 2.2 / 2.4 ms | 2.5 / 3.8 / 9.7 ms | 8.8 / 4.0 / 47.2 ms |
| A setting | 0.2 / 0.4 / 0.5 ms | 0.4 / 0.9 / 1.6 ms | 1.1 / 1.6 / 2.0 ms |

All are below 300 ms. The program asks Windows for the layout five times a second, so a change without a key takes up to
200 ms.

| Start | Result |
|---|---|
| Start of the process to the working hook (one start) | 257 / 413 / 437 ms |
| Start of the process to the tray icon (5 starts) | 244 / 384 / 404 ms |
| Start of the process to the working hook (5 starts) | 255 / 405 / 426 ms |

| Opening | First time | Later (4 times), median and maximum |
|---|---|---|
| Menu | 201 / 332 / 385 ms | 42 / 43 / 52 ms, at most 71 ms |
| Settings window | 91 / 149 / 201 ms | 46 / 73 / 71 ms, at most 93 ms |

The first menu loads WPF and its theme, so it takes much longer than the later ones.

| Memory of the program with the interface | Working set | Private memory |
|---|---|---|
| After the start | 87 / 86 / 87 MB | 31 / 30 / 30 MB |
| After the first menu | 141 / 140 / 141 MB | 62 / 62 / 61 MB |
| After the first settings window, still open | 158 / 159 / 159 MB | 69 / 70 / 69 MB |
| After closing it | 154 / 154 / 154 MB | 67 / 67 / 67 MB |
| After 5 menus and settings windows | 171 / 169 / 170 MB | 78 / 77 / 79 MB |

The test chooses "Settings" in the menu by UI Automation, like a screen reader. That needs some memory in the program, so
without it the values after the first menu are a little lower. The next section has longer measurements and tells what a
part of the growth is.

## Memory after many windows and many keys

### The real program

An input test opens the windows on a GitHub-hosted runner and reads the values from outside. The managed memory is read
after full collections. One CI run of 2026-12-26, after 1 / 10 / 50 / 100 rounds:

| Round | Managed memory | Private memory | Handles |
|---|---|---|---|
| Menu | 11.25 / 11.33 / 11.36 / 11.19 MB | 65 / 71 / 67 / 62 MB | 630 / 686 / 699 / 697 |
| Menu, then settings by UI Automation | 12.23 / 13.76 / 19.72 / 26.70 MB | 74 / 84 / 108 / 111 MB | 663 / 680 / 682 / 654 |

- **Menu:** the growth ends within the first 10 menus.
- **Menu and settings by UI Automation:** the managed memory grew by 0.147 MB with each round and did not stop. The test
  itself explains it: it held each menu item that it had read, and WPF keeps the whole menu as long as another program
  holds a part of it. An experiment with menus that are never shown and a client in another process gave 0.146 MB for each
  menu. All 60 menus left the memory when the client released its objects.
- **Settings without UI Automation:** not measured in the real program yet. So it is not proved that nothing of a visible
  settings window stays.

### Windows that are never shown

In the unit tests no closed window stays in the managed memory. They check the settings window with all its sections, the
menu, the problems and the offer, with and without the objects that WPF creates for a screen reader.

The numbers are from one computer with Windows 11 and two graphics cards, Release build, on 2026-12-26. Each row is a test
process of its own. Its windows have a real handle but are never shown, so opening on the screen is not measured here. The
managed memory is read after full collections. The values are after 1 / 10 / 50 / 100 windows.

| Window | Managed memory | Private memory | Handles |
|---|---|---|---|
| Settings, all sections | 4.04 / 4.14 / 4.16 / 4.15 MB | 95 / 108 / 123 / 97 MB | 527 / 646 / 728 / 824 |
| Settings, objects for a screen reader | 4.04 / 4.14 / 4.15 / 4.15 MB | 93 / 108 / 124 / 96 MB | 510 / 648 / 730 / 830 |
| Settings, drawn by software | 4.04 / 4.14 / 4.15 / 4.15 MB | 93 / 89 / 101 / 86 MB | 489 / 490 / 492 / 492 |
| Menu | 4.39 / 4.47 / 4.47 / 4.47 MB | 90 / 110 / 94 / 109 MB | 503 / 624 / 666 / 735 |
| Menu, objects for a screen reader | 4.42 / 4.49 / 4.50 / 4.50 MB | 93 / 109 / 101 / 107 MB | 520 / 630 / 686 / 733 |
| Menu, drawn by software | 4.39 / 4.47 / 4.47 / 4.47 MB | 85 / 97 / 85 / 91 MB | 478 / 478 / 476 / 473 |
| Problem | 3.97 / 4.00 / 4.00 / 4.00 MB | 90 / 94 / 99 / 98 MB | 502 / 623 / 671 / 729 |
| Problem, drawn by software | 3.97 / 4.00 / 4.01 / 4.00 MB | 85 / 82 / 85 / 82 MB | 477 / 477 / 475 / 473 |
| Offer | 3.97 / 4.00 / 4.00 / 4.01 MB | 91 / 94 / 92 / 97 MB | 520 / 611 / 653 / 708 |
| Offer, drawn by software | 3.97 / 4.00 / 4.00 / 4.00 MB | 84 / 82 / 86 / 83 MB | 477 / 477 / 475 / 473 |

- **Managed memory:** the growth ends within the first 10 windows. It is the smallest part, about 4 MB.
- **Private memory:** it goes up and down by some 10 MB; the cause was not measured. Drawn by software it did
  not grow in 200 settings windows and 400 messages. The objects for a screen reader made no clear difference.
- **GDI and USER objects:** at most 13 and 17, without growth.
- **Handles:** with the graphics card each settings window leaves two handles, a section and a mutex, and each other window
  about one. This did not end in 1,000 settings windows: from the 100th to the 1,000th the process got 1,799 handles and 51 MB
  of private memory more. Drawn by software it got 1 handle and no memory more. In these two runs the
  theme was a part of each window and not of the application. An empty window of WPF leaves such handles too, so they do not
  come from the code of the program. The driver of the graphics card is the likely cause, but that is not proved.

### Typing

The typing was measured with all threads of the program, but without the real Windows, and without a window. 300,000 keys are
about 17 hours of fast typing without a break (300 keys a minute).

| Value | After the start | 50,000 keys | 150,000 keys | 300,000 keys |
|---|---|---|---|---|
| Corrections | 0 | 3,126 | 9,378 | 18,757 |
| Managed memory | 10.38 MB | 10.40 MB | 10.40 MB | 10.40 MB |
| Private memory | 40 MB | 52 MB | 44 MB | 42 MB |
| Handles | 334 | 339 | 341 | 342 |

The dictionaries are most of the managed memory: 8.5 MB, see above.

## Telemetry in the Aspire Dashboard

Checked once on 2026-12-26 with the Aspire Dashboard 13 in Docker (TST-6). All threads of the program ran with an
emulated keyboard and text field, because the real hook would have taken the keyboard of the computer. The dashboard
showed the log entries, the traces and the metrics of the PRD. Two counters appear only after their first event:
`replacement.failures` and `hook.reinstalls`. The logs and traces that the dashboard returned had no typed text. The
input tests check the same with the real program and an own receiver.

## How to repeat

```shell
dotnet build src/KeyboardSwitcher.slnx -c Release
dotnet run --project src/KeyboardSwitcher.QualityTests -c Release --no-build -- -showliveoutput
```

The input tests take the keyboard; the [README](../README.md#build) has their command. For the latency of the core on a
quiet machine add `-class "*LatencyTests"`. In GitHub Actions the reports are on the summary page of the run.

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
- A fixed word may have a wrong mark after it: 1.3% of them. The key that ends a word keeps its character (FR-13), for
  example the Russian comma is `?` in the English layout.

## Known errors

| Example | What happens | Cause |
|---|---|---|
| `ТАтоэба`, `ZIri` | Stay as typed | The word list does not have the name, so it can be a type such as `IEnumerable` (FR-21) |
| `gb` in a Russian phrase | Becomes `пи` in the normal mode | Both readings are known, and the context decides |
| `HFCs`; `v,` with a wrong context | Become `РАСы`, `мб` | The other reading is a known word |
| `AEneas` | Becomes `Aeneas` in the normal mode | The shape of a long Shift, and the word list has the name with one capital |
| `руку`, `луны`; `here` in a Russian phrase | Stay in the wrong layout | The keys are a frequent word of the other language: `here`, `keys`, `руку` |
| `США`, `TV`, `OK` | Often stay in the wrong layout | A short word in capitals is protected as an abbreviation (FR-17) |
| `"Да`, `"Я` | The word is fixed after Russian text, but the mark before it stays `@` | The mark is a boundary and keeps its character, like the one after a word (FR-13) |
| `"Да` at the start of a phrase, `"да`, `"ДА` | Stay in the wrong layout | Two letters need a context (AL-6). A small letter or capitals after `@` can be a user name or an abbreviation |
| `@Yt` in a Russian phrase | Becomes `@Не` | A short name with a capital letter that has the keys of a very frequent word |
| `сап` in an English phrase | Becomes `cfg` | The term is more probable there than the rare word |
| `ire`, `oat`, `cis` and other rare words of 2-3 letters | Stay in the wrong layout | A short unknown word is only changed to a word with one use per million or more |
| `за` in `Из-за` at the start of a phrase | Stays in the wrong layout | `Из` has no context and stays, and then the hyphen looks like a part of an identifier |
| `x`, `n`, `v22`, `3f9c1b7` | Stay in the wrong layout | One letter needs a context, and words with digits are protected (FR-17). They are two thirds of the technical words that are not fixed |

A user can protect such words with a rule "do not correct" (FR-50), or add developer programs to the careful mode
(FR-40).
