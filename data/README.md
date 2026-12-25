# Data files

Data for the language detection of KeyboardSwitcher. The MIT licence of the repository covers the code and our own term
lists. All other files here have their own licences.

| File | Content | Licence |
|---|---|---|
| `words.ru.dat`, `words.en.dat` | Known words with a rounded logarithmic frequency | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `trigrams.ru.dat`, `trigrams.en.dat` | Probability of a letter after two other letters | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `technical-terms.ru.txt`, `technical-terms.en.txt` | Our own list of technical terms and abbreviations | MIT, see [LICENSE](../LICENSE) |
| `licenses/hunspell-ru.txt`, `licenses/hunspell-en_US.txt` | Unchanged notices of the Hunspell dictionaries | - |

The `.dat` files are modified versions of the sources below: the affix rules are expanded, the words are normalised and
filtered, the counts are rounded, and our own terms are added.

## Sources

| Source | Author | Version | Licence |
|---|---|---|---|
| Hunspell `ru` | Alexander I. Lebedev | 1997-2008, affix file changed on 2012-08-24, from [wooorm/dictionaries](https://github.com/wooorm/dictionaries/tree/836d7c2032167880e639a1fe522748733e528c2d/dictionaries/ru) | BSD style, [notice](licenses/hunspell-ru.txt) |
| Hunspell `en_US` | Kevin Atkinson (SCOWL) and others | 2020.12.07, from [wooorm/dictionaries](https://github.com/wooorm/dictionaries/tree/836d7c2032167880e639a1fe522748733e528c2d/dictionaries/en) | Permissive, [notices](licenses/hunspell-en_US.txt) |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords/tree/525f9b560de45753a5ea01069454e72e9aa541c6/content/2018) `ru_full`, `en_full` | Hermit Dave, from the [OpenSubtitles 2018](http://opus.nlpl.eu/OpenSubtitles2018.php) corpus | 2018 | Content [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |

## Build

Run from the root of the repository:

```shell
dotnet run --project src/KeyboardSwitcher.DictionaryBuilder
```

The tool downloads the pinned sources to a cache in the temporary folder, checks their SHA-256 and writes the `.dat`
files and the notices. A second run gives identical bytes. `--cache <folder>` and `--data <folder>` change the folders.

The formats are described at `DataFile`, `WordList` and `TrigramModel` in `src/KeyboardSwitcher.Core/Detection`.
