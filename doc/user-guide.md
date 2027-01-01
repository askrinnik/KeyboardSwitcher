# KeyboardSwitcher user guide

[Русская версия](user-guide.ru.md)

> Version 0.1 is a first test version. It is there to try the application on other computers.

In this guide, names in quotation marks are texts of the application. Names in bold type belong to Windows.

## Install and start

You need Windows 11 on a 64-bit PC with an Intel or AMD processor (x64). You do not need administrator rights.

1. Download one of the two archives from the [releases page](https://github.com/askrinnik/KeyboardSwitcher/releases).
   Their names begin with `KeyboardSwitcher-`, the version and `win-x64`:
   - **self-contained:** larger, needs nothing else;
   - **framework-dependent:** smaller, needs the
     [.NET Desktop Runtime 11 for x64](https://dotnet.microsoft.com/download/dotnet/11.0).
2. Unpack it to a folder where you can write files, for example in your documents. Settings and logs are kept in the same
   folder. If Windows warns, see [Warnings of Windows and of an antivirus](#warnings-of-windows-and-of-an-antivirus).
3. Exit Punto Switcher, if you use it. Two such programs disturb each other.
4. Start `KeyboardSwitcher.exe`. An icon with the current layout appears in the tray. No window opens, and you can type.

At the first start, the application chooses your Russian and your English layout itself. If it cannot tell which ones you
use, it opens the settings with the section [Layouts](#layouts).

Windows can hide new icons. Click the arrow next to the tray icons, and drag the icon to the taskbar to see it always.

If you start the application again while it runs, the settings of the running application open. There is always only one
running application. Two cases are different:

- If the application is just ending, nothing opens. Wait some seconds and start it again.
- If the application runs as administrator, or another user started it in your session, it is possible that nothing opens.
  Use the icon in the tray.

To start the application with Windows, see [Autostart](#autostart). To end it, choose "Exit" in the menu of the icon.

To remove it, turn off autostart in the settings, exit the application and delete the folder.

### Warnings of Windows and of an antivirus

The programs have no digital signature, so Windows does not know who made them. This can lead to warnings:

- The browser can warn about the download. Keep the file only if it comes from the releases page of this project.
- At the first start, Windows can show the window **Windows protected your PC**. Click **More info** and then
  **Run anyway**.
- To avoid this window, open the properties of the archive before you unpack it, select **Unblock** and click **OK**. If
  there is no such box, Windows has not marked the file.
- If **Smart App Control** is on in Windows, it can block programs without a signature completely. A rule of your
  organization can do the same. The application then does not start on this computer.

An antivirus can also react, because the application reads the keyboard and sends key presses to other programs. It needs
both to find and correct a word. What you type stays in the memory, see [Log](#log) and [Telemetry](#telemetry). You can
check that yourself in the [source code](https://github.com/askrinnik/KeyboardSwitcher).

### Update to a newer version

The application does not look for new versions itself.

1. Download the new archive.
2. Exit the application: choose "Exit" in the menu of the tray icon.
3. In the folder of the application, delete everything except the files `settings.json` and `statistics.json` and the
   folder `logs`. `statistics.json` is there only if you use the [statistics](#statistics). If you put your own sound
   files there, keep them too.
4. Unpack the new archive, so that `KeyboardSwitcher.exe` is in the same place as before, and start it.

A script can end the application with `taskkill /IM KeyboardSwitcher.exe`, without `/F`. This does the same as "Exit". If
the settings window is open, the command closes only this window, so run it again.

Your settings and statistics stay, also if you change between the two kinds of archive. If the folder stays the same,
autostart works as before.

## Automatic correction

Type as usual. If a word makes sense only in the other layout, the application replaces it, switches the layout and
plays a sound. Very clear cases are corrected inside the word, the others after a space, a punctuation mark, Enter or
Tab. In terminals, Enter never triggers a correction, so that a command does not change at the moment you run it. The
application knows many terminals; you can [mark others](#terminals) yourself.

A punctuation mark that you typed directly after the word in the same wrong layout is corrected with it: `ghbdtn?` becomes
`привет,`, because the key of `?` types a comma in the Russian layout.

A word of one or two letters fits both languages more often, so the words before it decide. At the beginning of a phrase,
the mode "Normal" corrects only very frequent ones: `yt` becomes `не`, and `b` before a space becomes `и`. In the mode
"Careful" and in terminals such a word stays there. If the application changes one that you want to keep, press `Pause`.

In the mode "Normal", the application also corrects the letter case at the end of a word:

| You typed | Result | When |
|---|---|---|
| `пРИВЕТ` | `Привет`, and Caps Lock is turned off | Caps Lock was on for the whole word |
| `ПРивет` | `Привет` | Shift was held too long, and the application knows the word. A word of three letters must also be a common one |

A name that the application does not know stays as you typed it, for example `IEnumerable`. If it changes a word that you
want to keep, press `Pause` and add a [word rule](#word-rules) "Do not correct". To turn off both
corrections, use "Correct accidental Caps Lock" in the section "General" of the settings.

## Hotkeys

| Key | Action |
|---|---|
| `Pause` | Undo the last correction, or convert the last word together with the punctuation marks after it. Press again to go back |
| `Shift+Pause` | Convert the selected text. Off in [terminals](#terminals) |

`Pause` works until you move the cursor, click, or change the window. After that, select the text and press
`Shift+Pause`. You can change both keys in the settings, see [Choose other hotkeys](#choose-other-hotkeys).

## Tray icon

The icon shows the layout of the active window:

| Background | Characters | Meaning |
|---|---|---|
| Blue | `En` | The English layout. Automatic correction works |
| Orange-red | `Ru` | The Russian layout. Automatic correction works |
| Grey | `En`, `Ru`, another code such as `De`, or `--` | Automatic correction does not work now. The tooltip gives the reason |

The reasons for a grey icon:

- you turned automatic correction off;
- the active layout is not one of your two layouts;
- the mode of the program is "Manual only" or "Off";
- the window belongs to a program that runs as administrator;
- the cursor is in a password field;
- one of your two layouts is missing, the language data is missing, or Windows gives no access to the keyboard, see
  [Messages](#messages).

### Menu

Right-click the icon to open the menu. From the keyboard, press `Win+B`, go to the icon with the arrow keys and press the
menu key. `Esc` or a click elsewhere closes the menu. A left click on the icon does nothing.

| Item | Action |
|---|---|
| "Automatic correction" | Turns the automatic correction on or off. The hotkeys still work when it is off |
| "Sound effects" | Turns all sounds on or off |
| "Settings" | Opens the settings |
| "Exit" | Ends the application |

Open messages and the [offer of a rule](#offer-of-a-rule) stand before these items.

## Messages

If something does not work, a small window at the tray icons tells what happened and what you can do. It does not take the
keyboard, so you can go on typing.

| Message | What to do |
|---|---|
| "Punto Switcher is running" | Exit Punto Switcher and turn off its start with Windows. The button opens the startup apps of Windows |
| "Choose your layouts"; "A working layout is missing" | Choose the layout in the section "Layouts", or add it again in Windows. Until then the application does not correct text, also not with the hotkeys |
| "No access to the keyboard" | Exit the application and start it again. If that does not help, restart the computer. A security program can also be the reason |
| "The language data is missing" | Files are missing or damaged. Exit the application, unpack it again into the same folder and start it. The hotkeys work also without the data |
| "The settings were not loaded" | The file with the settings is damaged or cannot be opened, so the default settings apply. A damaged file is kept as `settings.damaged-1.json` in the same folder. Check the settings |
| "Some settings were not loaded" | The default values apply instead of the values that are not valid. Before the next change, the old file is copied to `settings.old-1.json`. Check the settings |
| "The settings are not saved" | Your changes work only until you exit. Check the free space, or move the folder of the application to a place where you can create files |
| "Some rules are not used" | Change or delete the rules that the list marks "Not used" |

- The window appears about five seconds after the problem, because some problems solve themselves. It closes after 30
  seconds, or when the problem is solved. While the mouse is over it, it stays longer, up to two minutes.
- Each problem is told once. It is told again only if it was solved and returns, or after a new start.
- If there are several problems, the window shows the most important one and the number of the others.
- All messages are in the menu of the tray icon until you answer them or until the problem is solved. That is the way for
  the keyboard and for a screen reader.
- During a full-screen program, a presentation or the first hour of a new Windows account there is no window. It comes
  afterwards.

## Settings

| Section | What you can change |
|---|---|
| "General" | Automatic correction, Caps Lock correction, interface language, autostart. "About" at the end has the version of the application and a link to its page on GitHub |
| "Layouts" | Which installed layouts stand for Russian and English |
| "Hotkeys" | Keys for the last word and for the selected text |
| "Programs" | Mode, mark for terminals, replacement method, pause and way to switch the layout for each program |
| "Rules" | Words with special treatment |
| "Sounds" | Each sound and its WAV file |
| "Statistics" | Numbers of the corrections, and whether they are counted |
| "Diagnostics" | Log and telemetry |

Each change works at once and is saved; there is no OK button. If the application cannot save, the window tells why and
what helps. The change then works until you exit the application.

The settings window opens with the size that it had when you closed it, also after a restart of the application. If it was
maximised, it opens maximised. It always opens in the middle of the monitor with the mouse, and it is never larger than
this monitor.

The language of the interface is Russian if Windows is in Russian, otherwise English; you can choose another one in the
section "General". The colours are light or dark like the applications of Windows. The size of the texts follows the
accessibility settings of Windows.

### Autostart

"Start with Windows" is off by default and needs no administrator rights. It applies to your Windows account only.

- If you move the program folder, start the application once from the new place. It corrects the path itself.
- If you start a copy while the program is still in the old folder, Windows keeps starting the old one. To change that,
  turn autostart on in the settings of the copy.
- If you turned the application off in the Task Manager or in the settings of Windows, only you can allow it again there.
  The section "General" tells you about it and has a button that opens the page.
- Autostart cannot be turned on in a temporary folder, for example if you started the application inside an archive.

### Layouts

The application switches only between one Russian and one English layout. If Windows has exactly one for a language, the
application chooses it itself. The section "Layouts" lists the installed layouts that have all letters of the language, by
their names in Windows. A layout that you chose for one language is not in the list of the other one. The lists follow
Windows while the section is open.

| Message | What to do |
|---|---|
| The application cannot tell which layout you use | Several layouts fit, or only one of another language. Choose one in the list |
| Windows has no layout with the letters of this language | Add one in Windows. The application then chooses it |
| This layout is no longer in the list of Windows | Add it again in Windows, or choose another one |

Until then the application does not correct text, also not with the hotkeys. It never replaces a missing layout by another
one itself. The button in the section opens the languages of Windows: there, open the options of a language to add a
keyboard.

### Choose other hotkeys

Many notebooks have no `Pause` key. On some, it is `Fn` with another key; the manual of the notebook tells which. If there is
none, choose another combination in the section "Hotkeys", for example `Ctrl+F12`:

1. Click the button with the hotkey, or go to it with `Tab` and press `Enter`.
2. Press the new combination. It works at once.

`Esc`, `Tab` or a click elsewhere cancels. The button at the end of the section brings `Pause` and `Shift+Pause` back.

| Combination | Possible |
|---|---|
| `Pause`, `Scroll Lock`, `F1` to `F24`, alone or with other keys | Yes |
| Letters, digits, `Space`, `Enter`, `Backspace`, arrows, the keys around them and the keypad | Only with `Ctrl` or `Alt` |
| `Ctrl+Alt` with a letter, a digit or the space bar; `Alt` with a digit of the keypad | No, they type characters |
| Punctuation marks, `Caps Lock`, `Num Lock` and other keys that are not named here | No |
| Everything with `Win`; `Alt+Tab`, `Alt+F4`, `Ctrl+Esc` and similar | No, Windows needs them |
| `Ctrl` with `A`, `C`, `S`, `V`, `X`, `Y`, `Z` or `Insert`; `Shift+Insert` | No, almost every program needs them |
| The combination of the other hotkey | No |
| Others that programs often use, for example `Ctrl+B`, `F5` or `Insert` | Yes, with a warning: programs no longer get them in text fields |

The hotkeys work in both layouts. If a letter is on different keys in your two layouts, for example with Dvorak, the hotkey
follows the letter, like the shortcuts of Windows.

The application cannot list the hotkeys of other programs. If nothing happens when you press a combination, Windows or
another program has taken it; press another one. Some programs watch the keyboard in a way that nobody can see. If both
programs react to a hotkey, change it in one of them.

### Programs

The section "Programs" lists the programs that do not simply use the normal mode. Development environments and terminals
are there from the beginning, marked "Built-in", with the mode "Careful". Select a program in the list on the left to
change its settings on the right. In a narrow window or with large texts, the settings are below the list.

| Mode | Automatic correction | Hotkeys |
|---|---|---|
| "Normal" | Inside a word and at its end | Yes |
| "Careful" | Only at the end of a word and only when the error is very clear | Yes |
| "Manual only" | No | Yes |
| "Off" | No | No |

In programs with the mark "This is a terminal", the hotkey for the selected text does not work, see [Terminals](#terminals).

**Add a program** in one of two ways:

- Enter the name of its file, for example `notepad`, or paste the path of the file. `.exe` and the letter case do not
  matter. The application keeps only the name, not the path.
- Choose it from the running programs. The arrow in the field, the `Down` key or the first letter that you type opens
  the list. Click a program, or select it with the arrow keys and press `Enter`: this adds it at once.

The letters that you type filter the list by the name of the program and by the name of its file. For example,
`studio` and `dev` both find Visual Studio, whose file is `devenv`. Names that begin with your text come first. If you
select nothing, `Enter` adds the name that you typed, also when no running program fits. `Esc`, `Tab` or a click
elsewhere closes the list. After `Esc`, more letters do not open it again until you empty the field; the arrow and the
`Down` key always do.

The application reads the running programs only when the list opens. It shows the names of the programs, never the
titles of their windows. A program without an open window, or one about which Windows tells nothing, is missing; enter
its name.

A new program has the normal mode until you choose another one. The settings belong to the name, so all programs with the
same file name share them.

**Remove or reset:** to remove a program that you added, press `Delete` in the list or use the button "Remove from the
list" at the end of its settings. A built-in program cannot be removed. The button "Reset to the built-in settings" at the
same place undoes all your changes of this program. Only programs that you changed keep your settings; the others follow
later versions of the application.

#### Terminals

Turn on "This is a terminal" for a program in which `Enter` runs a command. It is already on for the built-in terminals.

- `Enter` does not correct the word. A space, `Tab` and punctuation marks still correct it as the mode says.
- The hotkey for the selected text, `Shift+Pause`, goes to the program. To convert a text, the application sends `Ctrl+C`,
  and if nothing is selected, this interrupts the running command. `Pause` still converts the last word.

The mark does not change the mode. The mode "Normal" can correct a very clear mistake while you type the word, so before you
press `Enter`. If you do not want that, choose "Careful", like the built-in terminals.

#### If the correction does not work well

If the correction does not work well in one program, select it and change the settings in the group with this name:

| Problem | Setting |
|---|---|
| The corrected word does not appear or has wrong characters | "How the text is replaced": "Key presses" |
| Letters of the old word stay, or the first letters of the new one are missing | "Pause before the new text": 10 to 200 ms. Begin with a short one, because it makes each correction slower |
| The layout changes late or not at all, or the program hangs when it changes | "How the layout is switched": "Shortcut of Windows" |

Visual Studio has the setting "Shortcut of Windows" from the beginning. Otherwise it can hang for some minutes at the first
correction after its start, because it has a hidden window that does not react at that time. If another program hangs in
this way, wait until it reacts again, and then change the setting for it.

Command Prompt and PowerShell have no windows of their own. For their settings, use the entry of Windows Terminal, or
"Console windows" for the older window without tabs. An entry with the name `cmd` or `powershell` has no effect.

### Word rules

- "Do not correct": the word stays as you typed it, both layout and letter case.
- "Always this variant": the word is always written as in the rule. With the rule `VS`, both `VS` and `МЫ` give
  `VS`, but `мы` and `Мы` stay.

The section "Rules" lists the words in alphabetical order on the left; the search field finds a part of a word. Select a
rule to change it on the right. In a narrow window or with large texts, its settings are below the list. "New rule"
begins a rule, and nothing is saved until you press "Add the rule". The options of an existing rule work at once, a
changed word after `Enter` or when you leave the field. `Delete` in the list deletes the rule. The rule `VS` of a new
installation is an ordinary one: you can change or delete it.

If a changed word cannot be saved, or a new rule is not added yet, and you go on to another rule, a message names it. In
another section, a message at the bottom of the window reminds you, and the word stays in the section "Rules". If no
message has told you yet, the window stays open when you close it. Close it again to give up the change. "Exit" in the
menu of the tray icon closes the window in any case.

| Option | Meaning |
|---|---|
| "Where the rule applies" | To the whole word, the beginning or any part. "Always this variant" needs the whole word |
| "Tell capital and small letters apart" | If it is on, the rule `VS` does not apply to `vs` |

A rule has one word of at most 64 characters. A text that can never match is not saved, for example one with a space, a
hyphen or a character that your layouts do not have. Two rules must not contradict each other or say the same, also if one
word is the other one typed in the wrong layout. Then the message names the other rule, and a button shows it. If you
edited the settings file yourself, the list marks a rule that is "Not used" because of an earlier one.

#### Offer of a rule

If you undo the correction of the same word twice, a small window at the tray icons offers a rule "Do not correct". It
does not take the keyboard, so you can go on typing.

- The window closes after 20 seconds. While the mouse is over it, it stays longer, up to two minutes. "No" closes it at
  once.
- The offer is also in the menu of the tray icon, as the way for the keyboard and for a screen reader. It stays there for
  two minutes after the window has closed.
- During a full-screen program, a presentation or the first hour of a new Windows account, or while a message about a
  problem is open, there is only the menu item.
- If another of your rules corrects the word, the button shows that rule.
- A further offer waits until the window closes and then takes the place of the first one. Only the last one waits.
- The window avoids the text cursor. Some programs do not tell Windows where it is; then the window can cover it.

The window shows the word, because you have to know what you agree to. Before you agree, the word is only in the memory of
the application. When the offer ends without your consent, the application forgets it.

### Sounds

Two short, quiet sounds tell that the application changed text:

| Sound | Melody | When |
|---|---|---|
| "Sound of the automatic correction" | Rises | The application corrected the layout or the letter case itself |
| "Sound of the hotkeys" | Falls | `Pause` or `Shift+Pause` changed text |

There is no sound if the text did not change or if you only switch the layout. If corrections follow quickly, the new
sound replaces the old one. The volume is the one of the application in the volume mixer of Windows.

You can turn off all sounds in the menu, and each sound in the section "Sounds". For each sound, there are these buttons:

| Button | What it does |
|---|---|
| "Play" | Plays the sound, also if it is off. A second click starts it again |
| "Choose a WAV file" | Uses your own file: at most 5 seconds and 4 MB, uncompressed, one or two channels, on a disk of this computer |
| "Reset to the built-in sound" | Forgets your file. The file itself stays |

A file that cannot be used is not saved, and the section tells why. If a file disappears later, the section shows that, and
the application plays the built-in sound until the file is back. It looks for the file at the start, when you change the
sound and when you come to the settings window. The section shows only the name of the file; the full path is in its tooltip.
The log gets the reason but never the path. In the settings file, a path without a drive starts at the program folder.

### Statistics

The application can count its corrections. This is off by default. Turn on "Keep statistics" in the section
"Statistics" to start; earlier corrections are not counted.

The section shows the last 7 or the last 30 days, with today as the last one:

| Number | What it means |
|---|---|
| "Automatic corrections" | Words that the application corrected itself, and below it their number since you turned the statistics on |
| "Accuracy" | The share of the automatic corrections that you did not undo with the hotkey, rounded down. Without corrections there is a dash |
| "Corrections by hotkey" | Words and selected texts that you converted. Pressing the key again for the same word does not count |

The chart shows the automatic corrections of each day: layout, letter case and word rules. Click a day, or choose it with
the arrow keys, to see its numbers. An undo with `Ctrl+Z` is not visible to the application, so the real accuracy can be a
little lower.

The numbers are in the file `statistics.json` next to the program and are sent nowhere. The file has only numbers for each
day: no text, no names of programs and no time of day. Days older than 12 months are kept only as a sum. The application
writes the file every 5 minutes and when it exits.

If you turn the collection off, the numbers stay. "Delete all statistics…" deletes them after a question, together with
copies of a damaged file. This cannot be undone.

## Log

The log is in the folder `logs` next to the program. Each day has its own file, for example
`keyboardswitcher-2026-12-25.log`. When a file reaches the size limit, the day goes on in
`keyboardswitcher-2026-12-25-2.log`. After ten full files, the log stops until the next day. Files older than 14 days
are deleted. In the section "Diagnostics" you can turn the log off and change what is written, the number of days (1 to
365) and the size of a file (1 to 100 MB, 10 MB at first); this works at once. A button there opens the folder.

| What to write | Entries |
|---|---|
| "Only errors" | Unexpected errors, failures that stop a function or lose keys, settings that were not saved |
| "Errors and warnings" | The above, other problems, corrections without the expected result, damaged settings |
| "Everything" (default) | The above, start and stop, names of changed settings, every correction with its direction, the mode of the program and the duration |

The log never has the text that you type, key codes, clipboard content, window titles or names of programs. Typing
without a correction makes no entries.

## Telemetry

Telemetry is for developers and is off by default. When you turn it on in the section "Diagnostics", the application
sends durations, counters, traces of corrections and all log entries to a receiver on this computer, for example the
Aspire Dashboard. It sends the log entries also if the log is off or has only errors. It uses OTLP over gRPC; the
default address is `http://localhost:4317`. Only `localhost`, `127.0.0.1` and `[::1]` are accepted; the section refuses
another address with a message and keeps the old one. A new address is saved when you press `Enter` or leave the field,
`Esc` brings the old one back. `localhost` tries IPv4 first and then IPv6. With `https`, Windows must trust the
certificate of the receiver, and the certificate must be valid for the host in the address. The application does not
download missing issuer certificates, so the receiver must send them. Changes work at once.

The data never has typed text, key codes, the length of a word, clipboard content or window titles. The names of
programs are sent only if you turn on "Also send the names of programs", because they show which programs you use. If
the receiver does not answer, the data is dropped.

## Limits

- The application does not work in windows of programs that run as administrator.
- Some games and programs with their own input handling may not be compatible. Set the mode "Off" for them. Games and remote
  desktops have not been tested yet.
- After you move the cursor, `Pause` cannot correct the word any more. Select the word and press `Shift+Pause`.
- If you press `Backspace` more often than you typed characters, for example to clear a field, the application does not know
  whether a part of a word is left. It then asks the program with the field what stands before the cursor. If the field is
  empty, or a space or a new line is there, the next word is corrected as usual. Some programs do not answer, or you type
  on too fast. Then the next word is corrected only if it has at least five letters and is a known one. For a shorter
  word, press `Pause`.
- If you type a phrase in capital letters with Shift, and it begins with the Russian word `МЫ`, the built-in rule changes it
  to `VS`. Press `Pause` to undo it, or delete the rule.
- Visual Studio Code counts as an editor. In its built-in terminal, `Enter` can correct a word before the command runs. If
  that disturbs you, turn on "This is a terminal" for it; then `Enter` corrects nothing in the editor either, and
  `Shift+Pause` does not work there.
- `Shift+Pause` uses the clipboard and restores it:
  - Restored: text, HTML, RTF, tables as CSV or XML, bitmaps, PNG, JPEG, GIF, SVG, links and lists of files.
  - Not restored: formats that only the program that copied them understands, for example embedded objects, metafiles,
    files inside an archive or an e-mail, and everything beyond 64 MB. After `Shift+Pause` a copied chart or cell range
    can be pasted as a picture, a table or text, but not with its formulas.
  - What another program copies during the conversion stays on the clipboard.
  - The converted text and the restored content do not get into the clipboard history. The program that has the selected
    text copies it itself, so that text can appear there.
- `Shift+Pause` converts the whole selection in one direction, chosen by most of its letters. The converted text is not
  selected afterwards. It leaves the text as it is if the selection has more than half a million characters or if the
  program needs longer than 300 ms to copy it.
- Some editors copy the whole line if nothing is selected. In JetBrains IDEs, Sublime Text and Zed this looks like one
  selected line with its end, so `Shift+Pause` does not convert that. Select the line without its end.
- Some programs do not mark their password fields, so the application cannot recognise them.

No program is known in which the correction does not work at all. If you find one, try the settings in
[If the correction does not work well](#if-the-correction-does-not-work-well), and set the mode "Off" if they do not help.

## Checked programs

The correction was tried by hand in these programs: Notepad, Word, Excel, Outlook (new), Visual Studio, Visual Studio
Code, Windows Terminal, Google Chrome, Microsoft Edge and Telegram, in some of them only in parts. The versions and the
steps are in the [list of checks](compatibility-checks.md#checked-programs). Other programs probably work too, but
nobody has checked them.

## Report a problem

Write an [issue on GitHub](https://github.com/askrinnik/KeyboardSwitcher/issues), in English or in Russian. Issues are
public, and you need a GitHub account. Say:

- the version of the application, which is under "About" in the section "General" of the settings, and which of the two
  archives you use;
- the version of Windows, and the name and the version of the program in which it happened;
- what you did, what you expected and what happened, and whether it happens each time;
- your two layouts and the settings that you changed for this program.

Add the log file of this day from the folder `logs`, see [Log](#log). It has no typed text, but it has the times of your
corrections and the versions of Windows and .NET. Read it before you attach it. Do not attach `settings.json`: it has
the words of your rules and the names of your programs. Use an invented example instead of your own text.
