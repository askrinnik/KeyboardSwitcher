# Data files

Data for the language detection, the sounds and the icon of KeyboardSwitcher. The MIT licence of the repository covers
the code, our own term lists, our own technical text, our own sounds and our own icon. All other files here have their
own licences.

| File | Content | Licence |
|---|---|---|
| `words.ru.dat`, `words.en.dat` | Known words with a rounded logarithmic frequency | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `trigrams.ru.dat`, `trigrams.en.dat` | Probability of a letter after two other letters | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `technical-terms.ru.txt`, `technical-terms.en.txt` | Our own list of technical terms and abbreviations | MIT, see [LICENSE](../LICENSE) |
| `technical-text.tsv` | Our own technical text for the quality tests, not part of the application. Each line has the part (`tuning` or `final`), the kind and the text, divided by tabs. Names and addresses are invented | MIT, see [LICENSE](../LICENSE) |
| `sounds/auto-correction.wav`, `sounds/hotkey.wav` | Our own sounds, computed by `SoundSynthesizer`, no recording and no foreign sound | MIT, see [LICENSE](../LICENSE) |
| `icons/KeyboardSwitcher.ico` | Our own icon of the program, drawn by `AppIcon`, no foreign picture | MIT, see [LICENSE](../LICENSE) |
| `sentences.ru.*.tsv`, `sentences.en.*.tsv` | Sentences for the quality tests, not part of the application | [CC BY 2.0 FR](https://creativecommons.org/licenses/by/2.0/fr/) |
| `licenses/hunspell-ru.txt`, `licenses/hunspell-en_US.txt` | Unchanged notices of the Hunspell dictionaries | - |

The `.dat` files are modified versions of the sources below: the affix rules are expanded, the words are normalised and
filtered, the counts are rounded, and our own terms are added.

## Sources

| Source | Author | Version | Licence |
|---|---|---|---|
| Hunspell `ru` | Alexander I. Lebedev | 1997-2008, affix file changed on 2012-08-24, from [wooorm/dictionaries](https://github.com/wooorm/dictionaries/tree/836d7c2032167880e639a1fe522748733e528c2d/dictionaries/ru) | BSD style, [notice](licenses/hunspell-ru.txt) |
| Hunspell `en_US` | Kevin Atkinson (SCOWL) and others | 2020.12.07, from [wooorm/dictionaries](https://github.com/wooorm/dictionaries/tree/836d7c2032167880e639a1fe522748733e528c2d/dictionaries/en) | Permissive, [notices](licenses/hunspell-en_US.txt) |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords/tree/525f9b560de45753a5ea01069454e72e9aa541c6/content/2018) `ru_full`, `en_full` | Hermit Dave, from the [OpenSubtitles 2018](http://opus.nlpl.eu/OpenSubtitles2018.php) corpus | 2018 | Content [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |

## Sounds

Author: KeyboardSwitcher contributors. Source: `src/KeyboardSwitcher.DictionaryBuilder/SoundSynthesizer.cs`. Both files
are WAV with 48 kHz, 16 bits and one channel. A test checks that the source gives the same bytes.

| File | Event | Melody | Length | Peak |
|---|---|---|---|---|
| `sounds/auto-correction.wav` | The program corrected something itself | Rises: E5 (659 Hz), B5 (988 Hz) | 120 ms | -14 dB |
| `sounds/hotkey.wav` | The user pressed a hotkey | Falls: G5 (784 Hz), C5 (523 Hz) | 140 ms | -14 dB |

To write them again:

```shell
dotnet run --project src/KeyboardSwitcher.DictionaryBuilder -- --sounds
```

## Icon

Author: KeyboardSwitcher contributors. Source: `src/KeyboardSwitcher.DictionaryBuilder/AppIcon.cs`. The build puts
`icons/KeyboardSwitcher.ico` into `KeyboardSwitcher.exe` and into the settings window. It has the sizes 16, 20, 24, 32, 40,
48, 64, 128 and 256 pixels. A test checks that the source gives the same pixels. The program draws the tray icon itself.

To write it again:

```shell
dotnet run --project src/KeyboardSwitcher.DictionaryBuilder -- --icon
```

## Test sentences

The quality tests measure the detection with sentences of [Tatoeba](https://tatoeba.org), licence
[CC BY 2.0 FR](https://creativecommons.org/licenses/by/2.0/fr/). No other data file is built from them. `tuning` is for
the choice of the detection options, `final` only for the check against the targets of the PRD.

Each line has the id, the name of the author on Tatoeba and the unchanged text, divided by tabs. The original is at
`https://tatoeba.org/sentences/show/<id>`.

| Export of 2026-12-19 | Bytes | SHA-256 |
|---|---|---|
| [`rus_sentences_detailed.tsv.bz2`](https://downloads.tatoeba.org/exports/per_language/rus/rus_sentences_detailed.tsv.bz2) | 23,874,095 | `1965eea010b026a1e43664ca85624559a892fea726276242a02e0ddb902103cd` |
| [`eng_sentences_detailed.tsv.bz2`](https://downloads.tatoeba.org/exports/per_language/eng/eng_sentences_detailed.tsv.bz2) | 35,058,895 | `78882e1309849bc7e58f3a5e3528588a64d51eb868f670a0ad04e11cf4b4fc62` |

Rules of the selection, for each language:

- The sentences are sorted by the SHA-256 of their id. The first 6,000 that pass the rules are `tuning`, the next 6,000
  are `final`.
- A sentence needs an author and a letter. One author has at most 120 sentences (2%) in a sample.
- A sentence is left out if a chosen sentence of either sample has the same words. From four words on, one different
  word at the same place is not enough either.

Tatoeba replaces the exports every week, so the files here are the fixed version. A new export gives other samples and
other numbers. To draw them, unpack both exports and run:

```shell
dotnet run --project src/KeyboardSwitcher.DictionaryBuilder -- --samples <Russian .tsv> <English .tsv>
```

## Build

Run from the root of the repository:

```shell
dotnet run --project src/KeyboardSwitcher.DictionaryBuilder
```

The tool downloads the pinned sources to a cache in the temporary folder, checks their SHA-256 and writes the `.dat`
files and the notices. A second run gives identical bytes. `--cache <folder>` and `--data <folder>` change the folders.

The formats are described at `DataFile`, `WordList` and `TrigramModel` in `src/KeyboardSwitcher.Core/Detection`.
