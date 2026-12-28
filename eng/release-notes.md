KeyboardSwitcher is a tray application for Windows 11 (x64). It corrects text that was typed in the wrong keyboard layout, Russian or English, and switches the layout.

## Which file

| File | Take it if |
|---|---|
| The archive `self-contained` | You are not sure. It needs nothing else |
| The archive `framework-dependent` | The [.NET Desktop Runtime 11 for x64](https://dotnet.microsoft.com/download/dotnet/11.0) is installed |

`SHA256SUMS.txt` has the checksums.

## Start

1. Open the properties of the archive, select **Unblock** if the box is there, and unpack it to a folder where you can write.
2. Exit Punto Switcher, if it runs.
3. Start `KeyboardSwitcher.exe`. An icon with the layout appears in the tray.

The files are not signed, so Windows and an antivirus can warn. The user guide explains it: [English](https://github.com/askrinnik/KeyboardSwitcher/blob/main/doc/user-guide.md), [Russian](https://github.com/askrinnik/KeyboardSwitcher/blob/main/doc/user-guide.ru.md).
