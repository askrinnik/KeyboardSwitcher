# KeyboardSwitcher

[![CI](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml?query=branch%3Amain)
[![Build and unit tests](https://img.shields.io/github/check-runs/askrinnik/KeyboardSwitcher/main?nameFilter=build-test&label=build%20and%20unit%20tests)](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml?query=branch%3Amain)
[![Input tests](https://img.shields.io/github/check-runs/askrinnik/KeyboardSwitcher/main?nameFilter=input-tests&label=input%20tests)](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml?query=branch%3Amain)

[![Release](https://img.shields.io/github/v/release/askrinnik/KeyboardSwitcher?label=release)](https://github.com/askrinnik/KeyboardSwitcher/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/askrinnik/KeyboardSwitcher/total)](https://github.com/askrinnik/KeyboardSwitcher/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)](https://dotnet.microsoft.com/download/dotnet/11.0)
![Windows 11 x64](https://img.shields.io/badge/Windows%2011-x64-0078D4)

KeyboardSwitcher is a free tray application for Windows 11. It notices that you type in the wrong keyboard layout,
corrects the text and switches the layout. It works with Russian and English.

| You type | You get |
|---|---|
| `ghbdtn` | `привет` |
| `руддщ` | `hello` |

**[Download](https://github.com/askrinnik/KeyboardSwitcher/releases/latest)** · **[User guide](doc/user-guide.md)** ·
**[Руководство пользователя](doc/user-guide.ru.md)** · **[Report a problem](https://github.com/askrinnik/KeyboardSwitcher/issues)**

## Features

- Corrects a word while you type it or when you finish it, and keeps the letter case.
- `Pause` undoes a correction or converts the last word. `Shift+Pause` converts the selected text.
- Works with the layouts that you choose; other installed layouts stay untouched.
- Has a mode for each application, for example a careful mode for IDEs and terminals.
- Has word rules: never correct a word, or always prefer one reading, for example `VS`.
- Fixes accidental Caps Lock: `пРИВЕТ` becomes `Привет`.
- Shows the layout in the tray; the icon is grey when automatic correction does not work.
- Plays a short sound for a correction. You can turn the sounds off or choose your own.
- Counts its corrections, if you want, and shows how many of them you kept. The numbers stay on your computer.
- Has a Russian and an English interface and follows the light and the dark theme of Windows.
- Runs from a folder without installation or administrator rights.

## Install

1. Download an archive from the [releases page](https://github.com/askrinnik/KeyboardSwitcher/releases/latest). If you are not sure which one, take
   `self-contained`: it needs nothing else.
2. Unpack it to a folder where you can write files.
3. Exit Punto Switcher, if it runs, and start `KeyboardSwitcher.exe`. An icon appears in the tray.

The program is not signed, and an antivirus can react to a program that reads the keyboard, see
[Warnings of Windows and of an antivirus](doc/user-guide.md#warnings-of-windows-and-of-an-antivirus). The user guide also
tells about its [limits](doc/user-guide.md#limits).

## Privacy

What you type stays in memory and is never written to disk or sent anywhere. The log holds events and errors only.
Diagnostic telemetry is off by default and can send data only to your own computer.

## Documentation

| For users | |
|---|---|
| User guide | [English](doc/user-guide.md), [Russian](doc/user-guide.ru.md) |
| Programs in which it was checked | [Checks in real applications](doc/compatibility-checks.md#checked-programs) |

| For developers | |
|---|---|
| What the program does | [Product requirements, in Russian](doc/PRD.md) |
| How it is built | [Architecture](doc/architecture.md) |
| How to build, test and change it | [Developer guide](doc/development.md) |
| What is tested | [Test cases for each requirement](doc/test-cases.md) |
| How good and how fast it is | [Quality and latency](doc/quality.md) |
| Where the language data comes from | [Dictionary analysis](doc/dictionary-analysis.md), [data files](data/README.md) |
| How a release is made | [Release guide](doc/release.md) |

## Build

You need Windows 11 x64 and the .NET 11 SDK.

```shell
dotnet build src/KeyboardSwitcher.slnx
dotnet test --solution src/KeyboardSwitcher.slnx --no-build
```

This does not run the input tests, because they take the keyboard, the mouse and the clipboard. The
[developer guide](doc/development.md) tells how to run them, how to measure the quality and how to change the data.

To end a running program, right-click its tray icon and choose "Exit".

## License

The code is under the [MIT license](LICENSE). The language data has its own licences, see [data files](data/README.md).
