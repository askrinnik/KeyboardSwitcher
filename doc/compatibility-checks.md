# Checks in real applications

The automatic tests type into a test window on a server. This list covers what they cannot show: a physical keyboard and
the applications that people use (TST-4, NFR-7). A person does the checks by hand.

## Before you start

1. Exit Punto Switcher.
2. Build and start the application from the repository root:

   ```powershell
   dotnet run --project src/KeyboardSwitcher.App -c Release
   ```

3. Leave the settings as they are after the first start. The checks name each setting that they change.
4. Use new, empty documents. In a messenger, write only to yourself.

If something goes wrong, exit the application with the menu of the tray icon. Your keyboard then works as before.

## How to write down a result

| Result | Meaning |
|---|---|
| OK | Everything is as described |
| Problem | Something is different. Write the step, what you typed, what you got, and whether it happens each time |
| - | You do not have the program or the device |

This file is public. Write only the name and the version of a program, never your own text, names of people, files or
window titles. The log in the folder `logs` next to the program has no typed text and helps to find a cause.

## Basic check

The later sections use these steps in each program. The first column is the short name for the results.

| Step | Do this | Expected |
|---|---|---|
| B1 | Turn on the English layout. Type `ghbdtn` and a space | `привет `, the Russian layout, a rising sound |
| B2 | Press `Pause`, then `Pause` again | `ghbdtn ` and the English layout, then `привет ` and the Russian one. A falling sound each time |
| B3 | On a new line, turn on the English layout. Press the keys of `привет как дела` fast, without a stop | `привет как дела`. No character is lost or in the wrong place |
| B4 | On a new line, turn on the Russian layout. Type `руддщ` and a space | `hello `, the English layout |
| B5 | On a new line, turn on the English layout. Type `ghbdtn` and press `Enter` | `привет`, and `Enter` does its usual work once |
| B6 | Copy any word. Type `ghbdtn` and a space, press `Pause`, select `ghbdtn` and press `Shift+Pause` | The selected text becomes `привет` |
| B7 | Press `Ctrl+V` after B6 | The word that you copied, not `ghbdtn` or `привет` |

Terminals are different in B5 to B7, see [Development and terminals](#development-and-terminals).

## Keyboard, power and sounds

[Issue 105](https://github.com/askrinnik/KeyboardSwitcher/issues/105). Do this section first, in Notepad.

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| K1 | Do the basic check | As described | FR-10 to FR-14, FR-30 to FR-34 |
| K2 | Type usual text in both languages for five minutes, as fast as you can. Change the layout on purpose sometimes | No character is lost or in the wrong place. Correct words stay | FR-13, AL-4 |
| K3 | Hold a letter key until it repeats, then type on | The letters repeat as usual | FR-13 |
| K4 | Type `ghbdtn` and a space, press `Print Screen`, close the screenshot with `Esc`, press `Pause` | `ghbdtn ` | FR-66, FR-67 |
| K5 | Change the layout with your usual keys and with a click in the taskbar | The tray icon follows at once. No sound | FR-70, FR-73, FR-94 |
| K6 | Lock the computer with `Win+L`, unlock it, do B1 | As B1 | NFR-5 |
| K7 | Let the computer sleep for at least a minute, wake it, do B1 | As B1 | NFR-5 |
| K8 | If you have a second keyboard, for example by Bluetooth: connect it and do B1 to B3 with it | As described | FR-13 |
| K9 | Listen to both sounds, also with music | Short and quiet. You can tell them apart. No crackle and no delay while you type | FR-90, FR-93 |
| K10 | Turn off "Sound effects" in the menu of the icon, do B1, turn it on again | No sound | FR-91 |
| K11 | Turn off "Automatic correction" in the menu, do B1, press `Pause`, turn it on again | Grey icon, no correction. `Pause` still converts the word | FR-71, FR-76 |
| K12 | Type some words, click behind them, and hold `Backspace` until the field is empty. Turn on the English layout, type `yj` and a space. Do it in Notepad, a browser and a messenger | `но ` | FR-60 |

## Office

[Issue 106](https://github.com/askrinnik/KeyboardSwitcher/issues/106). Do the basic check in each program and
these steps:

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| O1 | Word: do B1 at the beginning of a sentence | `Привет ` or `привет `. Word may write the capital itself. No letter is doubled or lost | FR-13 |
| O2 | Word: type `ПРивет` and a space in the Russian layout | `Привет ` | FR-21 |
| O3 | Word: press `Ctrl+Z` several times after a correction | Only write down what happens. No crash and no lost text | - |
| O4 | Word: do B1 in a table cell, in a comment and in bold text | As B1. The text stays bold | FR-13 |
| O5 | Excel: type `ghbdtn` in a cell and press `Enter`. The same with `Tab` | `привет` in the cell. The selection moves once | FR-14 |
| O6 | Excel: do B1 in the formula bar | As B1 | FR-13 |
| O7 | Outlook: do the basic check in the text and in the subject of a new mail to yourself. Do not send it | As described | FR-13, FR-34 |

## Development and terminals

[Issue 107](https://github.com/askrinnik/KeyboardSwitcher/issues/107). These programs have the mode "Careful" from the
beginning.

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| D1 | Visual Studio and VS Code: do the basic check in a comment | As described | FR-13, FR-41 |
| D2 | Write code for five minutes with the English layout, with open completion lists | No correct name changes. `IEnumerable` stays | FR-17, FR-21 |
| D3 | Begin a name so that the completion list is open, choose an entry with `Enter` and with `Tab` | The entry is inserted once | FR-14 |
| D4 | Type `ghbdtn` and a space in a comment while a completion list is open | `привет `. The list does not insert a word | FR-13 |
| D5 | VS Code: do B1 in the search field and in the built-in terminal | As B1 | FR-13 |
| D6 | Windows Terminal, with PowerShell: type `echo ghbdtn` and a space | `echo привет ` | FR-15 |
| D7 | Windows Terminal: type `echo ghbdtn` and press `Enter` | The command prints `ghbdtn` | FR-15 |
| D8 | Windows Terminal: run `ping -t localhost` and press `Shift+Pause` | No text changes, and `ping` does not end. The console itself can hold the output after `Pause` until the next key; press `Space`, and `ping` goes on. Stop it with `Ctrl+C` | FR-33 |
| D9 | Any other terminal: select the program in the section "Programs" and look at "This is a terminal". Do D6 and D7 | The mark is on, or you can turn it on. Then as described | FR-15 |

VS Code counts as an editor, not as a terminal. So in its built-in terminal, `Enter` can correct the word before the
command runs. Write down in D5 whether that disturbs you; the result decides whether something has to change.

## Browsers and messengers

[Issue 108](https://github.com/askrinnik/KeyboardSwitcher/issues/108). Do the basic check in each browser and in each
messenger that you use.

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| W1 | Address bar: type `ghbdtn` and a space, then delete the text | `привет `. The suggestions add nothing to it | FR-13 |
| W2 | Address bar: type `example.com` with the English layout and press `Enter` | The address does not change | FR-17 |
| W3 | Search field of a page: do B5 | The search is for `привет` | FR-14 |
| W4 | A large web editor, for example of documents or mail: do the basic check in a new document | As described | FR-13, FR-34 |
| W5 | A password field of any page: look at the icon, type some letters and delete them | Grey icon, no correction. Do not send the form | SEC-4 |
| W6 | Type `ghbdtn` and at once change the window with `Alt+Tab` | No text appears in the other window | NFR-4 |
| W7 | Messenger: do B5 in the chat with yourself | The message is `привет` and is sent once | FR-14 |
| W8 | Messenger: do B6 and B7 in the chat with yourself | As described | FR-34 |

## Games, remote desktop and administrator windows

[Issue 109](https://github.com/askrinnik/KeyboardSwitcher/issues/109).

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| G1 | A game: set the mode "Off" for it in the section "Programs", then play for some minutes | All keys work as usual. The icon is grey | FR-40, FR-71 |
| G2 | The same game with the mode "Normal", if it has a chat: do B1 there | As B1, or no change at all. Write down which | FR-43 |
| G3 | Remote desktop: do B1 to B3 in Notepad of the other computer | As described, or no change at all. A half changed word is a problem | FR-43 |
| G4 | Start Notepad as administrator, do B1 there | No correction. Grey icon, and its tooltip gives the reason | FR-71, FR-72 |
| G5 | Go back from there to a usual window, do B1 | Coloured icon, as B1 | FR-71 |

If G2 or G3 has a problem, try the settings of the table "If the correction does not work well" in the
[user guide](user-guide.md#programs) and write down what helped.

## Desktop

[Issue 110](https://github.com/askrinnik/KeyboardSwitcher/issues/110).

| Step | Do this | Expected | Requirement |
|---|---|---|---|
| S1 | Look at the icon at your usual scaling, in the light and in the dark theme of Windows | You can read the letters | FR-74 |
| S2 | Change the theme of Windows while the settings are open | The window follows and stays readable | FR-82 |
| S3 | Several monitors: open the menu and the settings, move the settings to a monitor with another scaling | The menu is at the icon. The window is sharp and complete | FR-74, FR-75 |
| S4 | Start the application again while it runs | The settings come to the front | FR-100 |
| S5 | Task Manager: restart "Windows Explorer" | The icon comes back. B1 works | FR-70 |
| S6 | Turn on "Start with Windows", sign out and in again | The application runs. No window opens. B1 works | FR-83 |
| S7 | Start Narrator with `Win+Ctrl+Enter`. Press `Win+B`, go to the icon, open the menu and the settings | Narrator reads the icon, each item and each setting. The same keys end it | FR-75, FR-80 |
| S8 | Add another layout in the settings of Windows, for example German, and turn it on in Notepad. Type `ghbdtn` and a space, look at the icon, then press `Pause` | No correction. Grey icon with the letters of the layout, for example `De`, and its tooltip gives the reason. `Pause` gives `привет ` and the Russian layout, and the icon is coloured | FR-5, FR-70 to FR-72 |
| S9 | Set the mode "Manual only" for Notepad in the section "Programs". Do B1 in Notepad, go to another program and back, look at the icon each time | No correction in Notepad. The icon is grey there and coloured in the other program | FR-40, FR-71, FR-72 |

Before S6, note whether autostart was on, and set it back afterwards. After S8, remove the added layout. After S9, set the
mode of Notepad back. S8 and S9 belong to the acceptance criteria 4 and 6 of the PRD.

## Results

One row for each program and version. "Settings" names what had to be changed for the program, or "default".

| Date | Program and version | Steps | Result | Settings | Issue |
|---|---|---|---|---|---|
| 2026-12-27 | Notepad 11.2609.11.0 | K1 (B1 to B7), K2 to K7, K9 to K11 | OK | default | - |
| 2026-12-27 | Notepad 11.2609.11.0 | K8 (no second keyboard) | - | default | - |
| 2026-12-27 | Word 16.0.20625.20254 | B1 to B7, O1 to O4 | OK | default | - |
| 2026-12-27 | Excel 16.0.20625.20254 | B1 to B7 and O5, in a cell | Problem: the first letters are not corrected, `gривет` | default | [113](https://github.com/askrinnik/KeyboardSwitcher/issues/113) |
| 2026-12-27 | Excel 16.0.20625.20254 | O6 | OK | default | - |
| 2026-12-27 | Excel 16.0.20625.20254, after the correction of the problem | B1 to B5 and O5 in a cell, O6 | OK | default | [113](https://github.com/askrinnik/KeyboardSwitcher/issues/113) |
| 2026-12-27 | Outlook (new) 1.2026.1207.200 | O7 | OK | default | - |
| 2026-12-27 | Visual Studio Community 2026 18.13.12514.329 | D3; otherwise general use, not step by step | OK | default | - |
| 2026-12-27 | Visual Studio Code 1.149.0 | D5, `Enter` in the built-in terminal does not disturb; otherwise general use, not step by step | OK | default | - |
| 2026-12-27 | Windows Terminal 1.25.3131.0 | D7; otherwise general use, not step by step | OK | default | - |
| 2026-12-27 | Google Chrome 159.0.8154.113 | Address bar and its search | OK | default | - |
| 2026-12-27 | Google Chrome 159.0.8154.113 | W3, a search field with suggestions on a page | Problem: no correction | default | [115](https://github.com/askrinnik/KeyboardSwitcher/issues/115) |
| 2026-12-27 | Microsoft Edge 159.0.4402.78 | Address bar and its search | OK | default | - |
| 2026-12-27 | Telegram 7.5.4.0 | Chat with yourself | OK | default | - |
| 2026-12-27 | Google Chrome 159.0.8154.113, after the correction of the problems | W3 in the search field with suggestions, also after the deletion with a held `Backspace`, fast typing, `Pause` | OK | default | [115](https://github.com/askrinnik/KeyboardSwitcher/issues/115), [116](https://github.com/askrinnik/KeyboardSwitcher/issues/116) |
| 2026-12-27 | Microsoft Edge 159.0.4402.78, after the correction of the problems | W3 in the search field with suggestions, also after the deletion with a held `Backspace`, fast typing, `Pause` | OK | default | [115](https://github.com/askrinnik/KeyboardSwitcher/issues/115), [116](https://github.com/askrinnik/KeyboardSwitcher/issues/116) |
| 2026-12-27 | A browser, not noted which | W4 to W6 | OK | default | - |
| 2026-12-27 | No game available | G1, G2: not tested | - | - | - |
| 2026-12-27 | No remote desktop available | G3: not tested | - | - | - |
| 2026-12-27 | No window with higher rights available | G4, G5: not tested | - | - | - |
| 2026-12-27 | Windows 11 desktop | S3, S4 | OK | default | - |
| 2026-12-27 | Windows 11 desktop | S1, S2, S5 to S7: not tested yet | - | - | - |
| 2027-01-01 | Windows 11 desktop | S1, S2, S5 | OK | default | - |
| 2027-01-01 | Windows 11 desktop | S6, done earlier with an installed version, not noted which | OK | "Start with Windows" on | - |
| 2027-01-01 | Notepad 11.2609.11.0 | S8, with another layout than German; S9 | OK | default, S9 with "Manual only" | - |
| 2027-01-01 | Excel 16.0.20625.20254 | B6, B7 in a cell in the edit mode | OK | default | - |
| 2027-01-01 | Visual Studio Community 2026 18.13.12514.329 | D1, the first correction after the start | Problem: Visual Studio hangs for some minutes | default | [167](https://github.com/askrinnik/KeyboardSwitcher/issues/167) |
| 2027-01-01 | Visual Studio Community 2026 18.13.12514.329 | D1, the first correction after the start | OK, no hang | Shortcut of Windows, now built-in | [167](https://github.com/askrinnik/KeyboardSwitcher/issues/167) |
| 2027-01-01 | Visual Studio Community 2026 18.13.12514.329, with version 0.3.1 | D1, D2, D4 | OK, no hang | default | [167](https://github.com/askrinnik/KeyboardSwitcher/issues/167) |
| 2027-01-01 | Visual Studio Code 1.151.1 | D1, D2, D4 | OK | default | - |
| 2027-01-01 | Windows Terminal 1.25.3131.0 | D6, D8 | OK | default | - |
| 2027-01-01 | No other terminal available | D9: not tested | - | - | - |
| 2027-01-01 | No window with higher rights available | G4, G5: not tested | - | - | - |

Before version 0.1 the hotkey for the selected text was `Ctrl+Pause`. The rows of 2026-12-27 checked B6 and B7 with it. Since
then only the keys have changed, to `Shift+Pause`; the input tests cover them in the test window.

## Checked programs

The list of NFR-7: the programs in which the correction worked, with their default settings. "In parts" means that not every
step of the section was done.

| Program | Version | Checked |
|---|---|---|
| Notepad | 11.2609.11.0 | Completely |
| Word | 16.0.20625.20254 | Completely |
| Excel | 16.0.20625.20254 | Completely |
| Outlook (new) | 1.2026.1207.200 | Completely |
| Visual Studio Community 2026 | 18.13.12514.329 | Completely |
| Visual Studio Code | 1.151.1 | Completely, but the search field was checked only in general use |
| Windows Terminal | 1.25.3131.0 | Completely |
| Google Chrome | 159.0.8154.113 | Address bar and search fields |
| Microsoft Edge | 159.0.4402.78 | Address bar and search fields |
| Telegram | 7.5.4.0 | Completely |

## Open checks

None.

## Not checked

These steps were not checked, because there was no possibility to do it. They are not planned and do not block a release.

| Steps | Reason |
|---|---|
| D9 | No other terminal was available. The unit tests cover a program that the user marks as a terminal |
| G1, G2 | No game was available |
| G3 | No remote desktop was available |
| G4, G5 | No window with higher rights was available. The unit tests cover how the application recognises such a window |
| S7 | No check with a screen reader is planned. The unit tests check the names that a screen reader gets, not its speech |
