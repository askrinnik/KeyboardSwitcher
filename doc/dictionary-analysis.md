# Dictionary analysis

Status: Approved (2026-12-25). Requirement ids refer to [PRD.md](PRD.md).

## Result

Use three kinds of data together: Hunspell word forms, word frequencies from FrequencyWords, and a character trigram
model built from both. In a prototype this combination met every target of the PRD on clean text. Technical
abbreviations need an extra list.

## Candidate sources

Checked on 2026-12-25. This is a technical reading of the licences, not legal advice.

| Source | Content | Licence | Decision |
|---|---|---|---|
| Hunspell `ru` (A. Lebedev) | 146,229 base words, 1,436,553 forms | BSD style, keep the notice | Use |
| Hunspell `en_US` (SCOWL) | 48,262 base words, 121,361 forms | Permissive, several notices to keep | Use |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords) 2018 | Word counts from subtitles | Content CC BY-SA 4.0 | Use for frequencies |
| [Tatoeba](https://tatoeba.org) | Sentences | CC BY 2.0 FR by default | Use for quality tests only |
| [Google Books Ngrams](https://storage.googleapis.com/books/ngrams/books/datasetsv3.html) | Word counts from books | CC BY 3.0 | Reserve, if share-alike data is not wanted |
| [wordfreq](https://github.com/rspeer/wordfreq) | Mixed word frequencies | Data CC BY-SA 4.0 | Not needed |
| Leipzig Corpora | Word counts from news and web | Not verified, the page gave no content | Not evaluated |
| Punto Switcher files | Dictionary and triggers | Proprietary | Must not be used |

## Method

The prototype gives each reading of the same keys a score:

- **known word:** logarithm of its frequency; dictionary words without a count get a small value;
- **unknown word:** trigram score with a penalty;
- **context:** a bonus of 3 when the previous word was in the same language.

A word is corrected when the other reading is better by more than a threshold. The test text is a random sample of
Tatoeba sentences that the scores were not built from: 1,051,957 Russian and 1,337,149 English words. Each word was
checked twice: typed correctly and typed in the wrong layout.

## Coverage

Share of the words in the test text that the source contains:

| Source | Russian | English |
|---|---|---|
| Hunspell base words | 66.85% | 86.28% |
| Hunspell with all forms | 99.46% | 98.39% |
| FrequencyWords, top 50,000 | 95.33% | 94.29% |
| FrequencyWords, top 200,000 | 98.87% | 94.91% |
| Hunspell forms and FrequencyWords top 200,000 | 99.75% | 99.37% |

Russian base words alone are not enough: the forms are necessary (AL-1).

## Detection quality

| Data | Threshold | False corrections | Fixed, 1 letter | Fixed, 2-3 letters | Fixed, 4+ letters |
|---|---|---|---|---|---|
| **PRD target** | | **≤ 0.1%** | - | **≥ 85%** | **≥ 98%** |
| Dictionary only | - | 0.005% | 38.91% | 79.97% | 97.75% |
| Trigrams only | 4 | 0.026% | 0.06% | 84.10% | 98.38% |
| Everything, no context | 4 | 0.008% | 99.89% | 99.79% | 99.62% |
| **Everything with context** | **4** | **0.002%** | **99.92%** | **99.90%** | **99.88%** |
| Everything with context | 8 | 0.001% | 93.26% | 96.52% | 99.50% |

Neither the dictionary nor the trigrams reach the targets alone. Frequencies from subtitles gave fewer false
corrections than frequencies from Tatoeba itself (0.002% against 0.008%).

### Words that no source contains

Such words are 0.27% of the Russian and 0.66% of the English test text. At threshold 4 without context:

| Language | False corrections | Fixed |
|---|---|---|
| Russian | 1.49% | 96.04% |
| English | 0.07% | 99.61% |

### Correction inside a word

A prefix is a clear error when no word of its own language starts with it, but words of the other language do:

| Letters typed | Russian caught | English caught | False alarms, worst case |
|---|---|---|---|
| 3 | 94.09% | 82.76% | 0.0066% |
| 4 | 99.34% | 90.59% | 0.0012% |
| 5 | 98.95% | 91.57% | 0.0000% |

Four letters are a good start for FR-10.

## Where both readings are possible

- 168 pairs of dictionary words share the same keys: 8 with one letter, 64 with two, 59 with three, 33 with four and
  4 longer. Examples: `руку`/`here`, `рук`/`her`, `ешь`/`tim`, `луны`/`keys`, `муки`/`verb`, `ищи`/`bob`. Context and
  frequency decide.
- 59 abbreviations of the dictionaries clash with a word, for example `TV`/`ЕМ`, `GB`/`ПИ`, `KB`/`ЛИ`, `DJ`/`ВО`.
  `VS`/`МЫ` is the same kind of clash. Short words in capitals therefore need word rules (FR-50 to FR-59), not only
  the algorithm.
- Of 78 technical terms, 6 were wrongly corrected at threshold 4: `wpf`, `vtx`, `jwt`, `fpv`, `rgb`, `csv`. None of
  25 Russian slang words was.

## Recommendation

1. Build one word file per language: Hunspell forms and frequent FrequencyWords entries, each with a rounded
   logarithmic frequency.
2. Build one trigram file per language from the same words.
3. Add our own list of technical terms and abbreviations under the project licence.
4. Start with threshold 4 at the end of a word, 8 for the careful mode, and at least 4 letters inside a word.
5. Keep the quality test with fixed Tatoeba samples in CI (CI-4) and extend it with technical text.

### Licence duties

- Word and trigram files that use FrequencyWords are derived data. Publish them under CC BY-SA 4.0 with attribution.
  They stay separate files in `data/`; the MIT licence covers the code only (AL-8).
- Ship the Hunspell notices for both languages.
- Name Tatoeba as the source of the test sentences.

### Size

About 1.6 million forms. Sorted 64-bit hashes with one byte for the frequency need about 14 MB of memory. Stage 1
measures this against a compact word graph.

## Data files

Measured on 2026-12-25 with the files that `DictionaryBuilder` wrote. The word files use a compact word graph.

| | Word graph, Russian | Hashes, Russian | Word graph, English | Hashes, English |
|---|---|---|---|---|
| Words | 1,404,490 | 1,404,490 | 224,129 | 224,129 |
| File | 2.67 MB | 12.64 MB | 1.30 MB | 2.02 MB |
| Memory | 5.3 MB | 12.6 MB | 3.5 MB | 2.0 MB |
| Lookup, known word | 229 ns | 226 ns | 153 ns | 115 ns |
| Lookup, unknown word | 57 ns | 144 ns | 69 ns | 101 ns |
| Does a word start with these letters | Included | One more table | Included | One more table |

"Hashes" means sorted 64-bit hashes with one byte for the frequency. The times are from one run and vary by a factor of
two. Reasons for the graph:

- All data files together are 4.0 MB instead of about 14.7 MB. Hashes would also need a table for about 936,000 prefixes
  of 3 to 8 letters.
- The graph is exact. With 64-bit hashes an unknown word looks known with a probability of about 8e-14, which is
  harmless. Shorter hashes would save memory, but with 32 bits the probability is 0.033% for Russian. That is a third
  of the target for false corrections.

Rules for the words:

- Words are in lower case, `ё` is stored as `е`. The 1,436,553 Russian forms become 1,366,410 words.
- English has 121,272 forms, not 121,361: the prototype also combined prefixes with the suffixes for which the affix
  file forbids it.
- From FrequencyWords come the first 200,000 entries if they have at least three letters, only letters of the language,
  no apostrophe and no text in a wrong encoding. An entry is left out if the same keys type a dictionary word or a
  technical term of the other language. Typing errors that stay in the list are harmless: they only prevent a
  correction of text in its own language.
- Technical terms have a mark, so that the score can give them a minimum. A term that shares its keys with a more
  frequent word of the other language gets no mark and is not added. If another source has it, it stays an ordinary
  word. Examples are `vtx`/`меч` and `vs`/`мы`: such a term needs a word rule. A word counts as frequent from one use
  per million words.

## Limits of this analysis

- Tatoeba sentences are clean and simple. Chats, names, code and typing errors will give worse numbers.
- Only words made of letters were tested. Words with letters on punctuation keys (FR-16) at a word boundary, for
  example a comma or the letter `б`, need separate tests.
- In the context test the previous word was always assumed to be recognised correctly.
- Thresholds were compared on the same test text. Stage 1 needs separate text for tuning and for the final check.
