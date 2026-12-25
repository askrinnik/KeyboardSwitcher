# Quality and latency of the core

Requirement ids refer to [PRD.md](PRD.md). Measured on 2026-12-26 at the end of stage 1.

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
| False corrections: at most 0.1% | Normal | 0.003% (1 of 38,175) | 0.008% (4 of 50,828) |
| | Careful | 0.003% (1 of 38,175) | 0.006% (3 of 50,828) |
| Fixed words of 4 letters and more: at least 98% | Normal | 99.94% | 99.97% |
| | Careful | 99.83% | 99.85% |
| Fixed words of 2-3 letters with context: at least 85% | Normal | 98.94% | 99.68% |
| | Careful | 98.38% | 98.63% |

A false correction is any change of a word that was typed correctly, also of the letter case only. Without context, so at
the start of a sentence, 60% of the Russian and 65% of the English words of 2-3 letters are fixed, and no word of one
letter. After a start in the wrong layout, 66% of the sentences are right from the first word and 99.8% by the second.

## Technical text

`data/technical-text.tsv` has 332 lines of commands, paths, addresses, identifiers, versions, code, log lines and chat
messages of developers. The PRD has no target for it. The tests have limits with some reserve, so that a regression is
visible: at most 1% false corrections in the normal and 0.5% in the careful mode, at least 75% fixed.

| Final part | False, normal | False, careful | Fixed, normal | Fixed, careful |
|---|---|---|---|---|
| Commands | 0 of 189 | 0 of 189 | 77% | 77% |
| Paths | 0 of 65 | 0 of 65 | 84% | 84% |
| Addresses | 0 of 34 | 0 of 34 | 93% | 93% |
| Identifiers | 3 of 82 | 1 of 82 | 79% | 79% |
| Versions | 0 of 32 | 0 of 32 | 44% | 44% |
| Code | 0 of 149 | 0 of 149 | 78% | 76% |
| Log lines | 0 of 74 | 0 of 74 | 94% | 94% |
| Chat | 1 of 216 | 1 of 216 | 87% | 86% |
| **All** | **0.48% (4 of 841)** | **0.24% (2 of 841)** | **81%** | **80%** |

The tuning part gives nearly the same: 0.23% and 0.11% false corrections, 81% fixed in both modes. No constant of the
core was changed after this measurement.

## Latency and memory

Release build, a fast laptop processor of 2023 with 32 threads, Windows 11 x64. The ranges are from several runs.

| Value | Result |
|---|---|
| Decision at the end of a word (267,891 decisions) | median 0.4-0.7 µs, 99th percentile 1.3-5.7 µs, maximum 0.2-1.4 ms |
| Decision inside a word (1,254,068 decisions) | median 0.3-0.5 µs, 99th percentile 1.1-4.7 µs, maximum 0.5-1.9 ms |
| First decision after the start | usually 6-17 ms, up to 50 ms on a busy machine |
| Load of all data files | usually 50-170 ms, up to 410 ms on a busy machine |
| Managed memory after the load | 8.5 MB |
| Working set | 53 MB for the whole test process, 12 MB of it from the load |

This is the time of the decision only. The hook, the buffer and the change of the text are not in it; stage 2 measures
the whole event for NFR-1. A test fails if the 99th percentile is 1 ms or more. The maximum has no limit, because it
shows pauses of the system and of the garbage collection.

## How to repeat

```shell
dotnet build src/KeyboardSwitcher.slnx -c Release
dotnet run --project src/KeyboardSwitcher.QualityTests -c Release --no-build -- -showliveoutput
```

For the latency on a quiet machine add `-class "*LatencyTests"`. In GitHub Actions the reports are on the summary page of
the run.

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
| `btn`, `cfg` | Become `иет`, `сап` in both modes | They are not in the word list, but the other reading is a rare word |
| `IEnumerable`, `IDisposable` | Become `Ienumerable`, `Idisposable` in the normal mode | Two capitals and then small letters are the shape of a long Shift (FR-21). The careful mode does not change the letter case |
| `gb` in a Russian phrase | Becomes `пи` in the normal mode | Both readings are known, and the context decides |
| `HFCs`; `l,` and `v,` with a wrong context | Become `РАСы`, `дб`, `мб` | The other reading is a known word |
| `AEneas` | Becomes `Aeneas` | The shape of a long Shift |
| `руку`, `луны`; `here` in a Russian phrase | Stay in the wrong layout | The keys are a frequent word of the other language: `here`, `keys`, `руку` |
| `США`, `TV`, `OK` | Often stay in the wrong layout | A short word in capitals is protected as an abbreviation (FR-17) |
| `"Да`, `"Я` | Stay in the wrong layout | The Russian quotation mark is `@` in the English layout, so the word looks like a part of an address |
| `за` in `Из-за` at the start of a phrase | Stays in the wrong layout | `Из` has no context and stays, and then the hyphen looks like a part of an identifier |
| `x`, `n`, `v22`, `3f9c1b7` | Stay in the wrong layout | One letter needs a context, and words with digits are protected (FR-17). They are two thirds of the technical words that are not fixed |

A user can protect such words with a rule "do not correct" (FR-50), or add developer programs to the careful mode
(FR-40).
