# KeyboardSwitcher

[![Build and tests](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/askrinnik/KeyboardSwitcher/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/askrinnik/KeyboardSwitcher?include_prereleases&label=release)](https://github.com/askrinnik/KeyboardSwitcher/releases)
[![Downloads](https://img.shields.io/github/downloads/askrinnik/KeyboardSwitcher/total)](https://github.com/askrinnik/KeyboardSwitcher/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)
![Windows 11 x64](https://img.shields.io/badge/Windows%2011-x64-0078D4)

KeyboardSwitcher is a free tray application for Windows 11. It notices that you type in the wrong keyboard layout,
corrects the text and switches the layout. It works with Russian and English.

| You type | You get |
|---|---|
| `ghbdtn` | `привет` |
| `руддщ` | `hello` |

> **Status:** version 0.1 is a first test version. It is not signed, and an antivirus can react to a program that reads
> the keyboard, see [Warnings of Windows and of an antivirus](doc/user-guide.md#warnings-of-windows-and-of-an-antivirus).

## Features

- Corrects a word while you type it or when you finish it, and keeps the letter case.
- `Pause` undoes a correction or converts the last word. `Shift+Pause` converts the selected text.
- Works with the layouts that you choose; other installed layouts stay untouched.
- Has a mode for each application, for example a careful mode for IDEs and terminals.
- Has word rules: never correct a word, or always prefer one reading, for example `VS`.
- Fixes accidental Caps Lock: `пРИВЕТ` becomes `Привет`.
- Shows the layout in the tray; the icon is grey when automatic correction is off.
- Runs from a folder without installation or administrator rights.

## Privacy

What you type stays in memory and is never written to disk or sent anywhere. The log holds events and errors only.
Diagnostic telemetry is off by default and can send data only to your own computer.

## Documentation

- User guide: [English](doc/user-guide.md), [Russian](doc/user-guide.ru.md)
- [Product requirements (in Russian)](doc/PRD.md)
- [Quality and latency measurements](doc/quality.md)
- [Checks in real applications](doc/compatibility-checks.md)
- [Developer guide](doc/development.md)
- [Test cases for each requirement](doc/test-cases.md)
- [How to make a release](doc/release.md)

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

The code is under the [MIT license](LICENSE).
