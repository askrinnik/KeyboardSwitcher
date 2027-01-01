# KeyboardSwitcher architecture

Status: Approved (2026-12-25). Requirement ids refer to [PRD.md](PRD.md).

## Projects

```text
KeyboardSwitcher.App ---------> KeyboardSwitcher.Windows ---------> KeyboardSwitcher.Core
WPF, tray, messages, sounds,    hook, input, layouts, focus,        detection, rules, buffer,
settings file, logging,         clipboard, process information,     correction engine, settings model
telemetry                       autostart
```

`Core` has no Windows API, file access or clock. It gets data as streams and time through `TimeProvider`, so almost all
behaviour is tested without a keyboard. `Windows` has the threads that work with Windows. It calls Windows through small
internal interfaces, which the tests replace. `App` creates and connects the objects in one place, without a dependency
injection container: it implements the interfaces for the commands and the events of the engine and passes them on to
the threads.

| Other project | Responsibility |
|---|---|
| `DictionaryBuilder` | Development tool that makes the dictionaries, the sounds and the program icon in `data/` |
| `TestWindow` | The target of the input tests. It is a program of its own, because the hook gets no keys for windows of its own process |
| `*.Tests` | See [Tests](#tests) |

| Core folder | Responsibility |
|---|---|
| `Layouts` | Key-to-character tables of the two working layouts, conversion of text |
| `Input` | Typed keys of the current word and the previous words of the phrase, reset rules |
| `Detection` | Dictionary, n-gram model, context, score |
| `Rules` | Word rules and application modes |
| `Correction` | State machine that turns a key into a decision, protected text, letter case, manual conversion, undo |
| `Settings` | Settings model, defaults, validation, built-in application profiles |
| `Statistics` | Counters for each day, totals, accuracy, periods |

| Windows folder | Responsibility |
|---|---|
| `Input` | Input thread, hook, watchdog |
| `Focus` | Window, field and process that have the focus |
| `Layouts` | Installed layouts and their key tables, active layout |
| `Replacement` | Text input, layout change, replay of held keys |
| `Selection` | Selected text over the clipboard |
| `Shell`, `Startup` | Foreground, screen area, running programs; autostart |

| App folder | Responsibility |
|---|---|
| `Running` | Start, end and connection of all parts, only one instance, warning about Punto Switcher |
| `Settings` | Settings file, changes from the menu and the settings window |
| `SettingsPages` | Settings window with one class and one view for each section |
| `Statistics` | Statistics file, collection from the events of the engine |
| `Tray` | Icon and menu |
| `Messages`, `Offers`, `Problems` | Small window at the taskbar, with the offer of a word rule or with a problem |
| `Sounds`, `Logging`, `Telemetry`, `Texts` | Sounds, log files, export of telemetry, texts of the interface in English and Russian |

## Threads

| Thread | Work | Must not |
|---|---|---|
| Input | Message loop, keyboard hook, Raw Input, buffer, decision | Wait, use the disk, call other processes |
| Replacement | Sends corrections, switches the layout, replays held keys | Touch the buffer directly |
| Clipboard | STA thread with messages for the selected text | Touch the buffer directly |
| Focus | Window, layout, password style and elevation checks | Wait for another program |
| Focus questions | Up to four threads that ask UI Automation about the field, and as many for the text cursor, because a program can take long to answer | - |
| UI | WPF windows, tray icon | Call the engine directly |
| Sounds, Log | One thread each, because the audio service or the disk can hang | - |
| Thread pool | Settings file, statistics file, reports to the interface, autostart | - |

The OpenTelemetry package has its own threads while telemetry is on.

The input thread owns the engine state, so the engine needs no locks. Other threads send it messages through a queue
that wakes its message loop. Settings and focus information are immutable snapshots that are replaced as a whole
(NFR-3). Reports to the interface also go through a queue, so the input thread never waits for a window.

## Path of a key press

```text
key event
   |
low-level keyboard hook (input thread)
   |-- own input, recognised by a marker ------------> pass on
   |-- replacement in progress ----------------------> hold in the queue
   |-- Print Screen ---------------------------------> pass on, keep the buffer
   |-- password, unknown or elevated field, mode Off -> reset the buffer, pass on
   |-- hotkey ---------------------------------------> hold, manual correction
   |-- navigation key, shortcut ---------------------> reset the buffer, pass on
   |-- Backspace ------------------------------------> remove the last key from the buffer, pass on;
   |                                                    in unknown text: ask what is before the cursor
   |-- letter ----> early check ---------------+
   |-- boundary --> full decision -------------+
                                               |
                         no correction <-------+-------> correction
                         add it to the buffer, pass on   hold the key, start the replacement
```

The decision is made inside the hook, because the hook must say at once whether the key passes. This is safe for the
time limit: the decision only reads tables in memory. The replacement itself runs on another thread. The early check
exists only in the normal mode (FR-40).

A full decision asks in this order: mode and layout, word rules, language detection, letter case. Text that looks like
an address, a path or an identifier needs a stronger proof (FR-17). A word of one or two letters needs the context of the
phrase; for the first word of a phrase a high frequency replaces it in the normal mode (AL-6, `PhraseStart`).

### Replacement

1. The input thread holds the key and all later keys.
2. The replacement thread checks that the same window and field still have the focus, and checks it again directly
   before the input. If not, it cancels (NFR-4).
3. It sends one `SendInput` call: Backspace for each character, the new text as Unicode input, then the boundary. A mark
   that was typed in the wrong layout too becomes the character of the same key in the new layout (FR-13). It is sent as
   Unicode, because the key could change its character with the layout. Space, Enter and Tab stay keys.
4. It requests the new layout and checks that the layout changed.
5. It reports the result to the input thread, which decides on the held keys in their order. The replacement thread
   replays them, or one of them starts the next correction. When no key is held, normal work goes on.

The whole request has 500 ms. Then the engine gives it up, and the input thread sends the held keys itself (NFR-6). The
two threads agree by one atomic step whether the input has begun, so a late replacement can neither type the text twice
nor lose the boundary. Ctrl, Alt or Win that the user holds cancels a correction, because Backspace would have another
meaning. The modifiers of a hotkey do not count: they are released for the input and pressed again after it.

### Selected text

1. The clipboard thread saves the clipboard and sends Ctrl+C. Without new content nothing is selected (FR-35).
2. It converts the text and only promises the result to the clipboard (delayed rendering). Then it sends Ctrl+V.
3. Windows asks for the text when the program reads it. So the thread knows when the paste is done.
4. It changes the layout and restores the clipboard, except if somebody else has replaced the content since.

The time limit is the same. If a program is slower, the held keys are released, but the thread watches the clipboard for
about two seconds more, so that the old content comes back at the right moment.

## Main decisions

| Topic | Decision | Reason | Risk |
|---|---|---|---|
| Key capture | `WH_KEYBOARD_LL` on its own thread | Works without administrator rights and without code in other processes | Windows removes a slow hook without notice |
| Hook watchdog | Raw Input reports keys independently; if the hook misses two events, it is installed again (NFR-5) | A removed hook is not reported | With Raw Input the hook gets no keys in windows of this program, so the settings window reads a new hotkey from WPF |
| Mouse clicks | Raw Input instead of a mouse hook | A mouse hook delays every mouse move | - |
| Active layout | Read for the thread of the IME window of the focused window; every 200 ms, and more often after a key that can switch it | The thread of a console window does not have the real layout; Windows does not report a change | The IME window of another process is not documented |
| Characters | Tables from `ToUnicodeEx` for each layout, built when layouts change | Supports every layout variant (FR-4), no call per key | A dead key has no character in the table, so a word with it is not corrected |
| New text | Unicode input in one call | Does not depend on the moment when the layout changes; no other key can come between | Some programs accept only key codes, see [profiles](#per-application-compatibility) |
| Layout change | `WM_INPUTLANGCHANGEREQUEST` to the focused window, then a check; fallback after 100 ms is Win+Space | Changes only the active window | Some programs ignore the message; the shortcut goes to the next layout, so each press is checked |
| Own input | Marker in `dwExtraInfo` | Input of other tools and of tests is still handled | - |
| Password fields | Window style first, UI Automation second; no correction until the answer. A program that reacts but gives no useful answer counts as text after one second | UI Automation can be slow | Some programs do not mark the field. While a program hangs, there is no correction |
| Cells of Excel | The grid and the cell editor, two windows, count as one place for the text (FR-68); both are known by the process and their class and are not asked | The focus moves after the first letter, and an answer would come after the next ones | The window classes are not documented |
| Fields with suggestions | In a combo box, the entry of a list that UI Automation names as the focused element counts as the same field (FR-64); an event there asks again without the state "unknown" | A page moves this focus after almost every letter, but the text cursor stays in the field | If a script moves the focus without Tab, Enter or a click, the old field stays known until the answer, at most about one second |
| Deletion of unknown text | 50 ms after the last Backspace UI Automation is asked what stands before the cursor (FR-60). Nothing, a new line or white space means that the next word is whole; otherwise only long known words are corrected | The buffer cannot tell an empty field from the rest of a word | A program without the text pattern, or an answer after the next key, changes nothing. A field that is hidden or tiny does not count, because its editor draws the text elsewhere |
| Selected text | Copy, convert, paste, restore the clipboard; own content is excluded from the clipboard history | Works in most programs | Only formats that are plain data are restored (FR-34). In terminals the hotkey is off by default, because Ctrl+C can end a command (FR-33) |
| Tray icon | `NotifyIcon` of Windows Forms with a WPF menu | Part of the Desktop Runtime | After the logon the Explorer can refuse the icon, so it is added again several times |
| Tray picture | Drawn by the program in the real size of the icon, with the lines of the letters on whole pixels (FR-74); each picture is kept | Sharp at every scaling, and any language code is possible (FR-70) | - |
| First menu | When the hook and the icon work and the UI thread is idle, the program creates one menu in an invisible window and throws it away (FR-75). Then it opens a popup of one transparent pixel. It never sets the focus, because that can take the foreground from the user | WPF starts its render engine, loads the theme and prepares popups only at their first use, which made the first click slow | The memory of the first menu is used from the start |
| Drawing | WPF draws in software, not with the graphics card | Without an open window WPF releases the card, and each menu waited 0.1 to 0.4 s to get it again; the driver also took about 40 MB | Large animated windows would be slow; the program has none |
| Program icon | An `.ico` file drawn by `DictionaryBuilder`, in the executable and as a WPF resource for the settings window | Reproducible, each size has its own pixels | - |
| Interface icons | Characters of the icon fonts of Windows, one for each thing (`InterfaceIcons`) | They follow the theme and the scaling, and nothing has to be shipped | Both fonts, `Segoe Fluent Icons` and `Segoe MDL2 Assets`, must have the character |
| Interface | WPF with the resource file of the built-in Fluent theme, `CommunityToolkit.Mvvm` (MIT) | Windows 11 look without a large library; the property `ThemeMode` does the same but is experimental | - |
| Messages | A small window that never takes the focus; everything in it is also in the menu of the tray icon | The user goes on typing; the menu is for the keyboard and for screen readers | - |
| Second start | A mutex marks the running program, a named event asks it to open its settings (FR-100) | Windows removes both with the process; the event keeps a request that comes too early | A program with other rights cannot be asked |
| Sounds | `PlaySound` of Windows from memory; only the newest sound waits | Starts at once and follows a changed audio device | One sound at a time |
| Log | `Microsoft.Extensions.Logging` with a Serilog file sink (Apache-2.0); own code chooses the daily file and deletes old ones | The limits of the sink cannot change while the program runs | A full queue loses entries; their number is logged |
| Telemetry | OpenTelemetry with the OTLP exporter over gRPC, started only when enabled | Standard, works with Aspire Dashboard | The exporter uses the network: the address is checked for loopback, and the class `LoopbackConnections` connects only to this computer |
| Statistics | A receiver of its own for the same events of the engine as the telemetry (FR-113); it does not listen to the metrics | The events come also without telemetry. The warm-up of the telemetry sends invented corrections through the metrics, and those must not be counted | An undo without `Pause`, for example with Ctrl+Z, is not visible, so the accuracy is a little too high |

The measurements behind the decisions about the input are in [input-experiments.md](input-experiments.md).

## Per-application compatibility

An application profile has the mode (FR-40) and technical options: Unicode or key-code input, a delay between Backspace
and text, and the way to change the layout (FR-43). It also tells whether the program is a terminal (FR-15) and whether
the hotkey for the selected text works there (FR-33). With key codes the layout changes before the text, because it
decides about the characters. A delay needs two `SendInput` calls.

Built-in profiles are lists of process names in `Core`, so a new program needs only its name. The settings file has only
the changes of the user, so that a new version can improve the built-in profiles. All console windows share one profile:
they are known by their window class, because Windows names the program inside as their process.

Visual Studio uses the shortcut for the layout from the beginning. After a request, `DefWindowProc` sends a message to the
windows of the other threads of the program and waits. If such a thread handles no messages, as in Visual Studio after its
start, the program hangs until the thread ends. The shortcut had no such effect in the measurements of
[issue 167](https://github.com/askrinnik/KeyboardSwitcher/issues/167).

## Interface

```text
menu, settings window, offer --> new snapshot, shown at once --> thread pool: engine, focus, log, telemetry, file
        ^                                                                |
        +------------------- state, problems, offers --------------------+
```

- The menu and the settings window show the same snapshot and change only the value that the user changed. A change
  works without a restart, also if the file cannot be written (FR-84).
- The settings window exists only while it is open. Its texts and those of the menu follow the language at once.
- When the window closes, its size and the maximised state go into `settings.json` (FR-85), in units that depend neither on
  the scaling nor on larger texts. Only a length that the user changed is new, so a small monitor does not shrink the
  window for the others. This change does not reach the engine or the log, and an error gives no message.
- An option of the settings works at once. A word of a rule that cannot be saved is never dropped silently: the window
  names it, and stays open once when the user closes it. "Exit" does not wait.
- After the second undo of a word the engine offers a rule (FR-54). A window shows it for 20 seconds, then it stays in
  the menu for two minutes.
- A problem that the user should know is in the menu until it is solved or answered. A window tells it once, after 5
  seconds, because some problems at the logon solve themselves.
- Only one message is on the screen at a time, and none while a program fills the screen or during a presentation.

## Start and end

The start has this order: mark of the instance, settings, log, telemetry, data, layouts, threads, hook. The hook is
last, after a warm-up that makes some decisions, because the first decision is slow and would hold a key of the user
(NFR-1). Then come the path of the autostart and the first menu. A part that fails costs only its own function.

The end removes the hook, sends the held keys and restores the clipboard. Then it writes the last statistics, sends the last
telemetry and completes the log. Each step has a limit, because Windows ends a program without a visible window about 5
seconds after the end of the session was announced.

"Exit", the end of the session and a request of another program to close lead to the same end. Windows has no such request
for a whole program: `taskkill` without `/F` sends `WM_CLOSE` to one window, a visible one or else the first hidden
one. So the hidden window of `CloseRequest` stands above the other hidden ones. An open settings window, menu or message
gets the request itself and only closes, because it cannot tell it from a click on its close button; the next request then
ends the program.

## Settings and data

- `settings.json` in the program folder has a schema version. It is written to a temporary file and then replaced. An
  invalid value costs only itself. A damaged file is kept under another name, and the defaults apply (CFG-2).
- `data/` holds the dictionary and n-gram files, the sounds and the program icon. `DictionaryBuilder` makes them from
  open sources and our own lists, see [dictionary-analysis.md](dictionary-analysis.md) and
  [the list of the files](../data/README.md).
- Autostart is a value in the `Run` key of the current user and not a part of the settings file. On start the
  application corrects the path if the folder was moved, but not if another copy is still at the old path.

### Statistics

```text
correction --> counters in memory --> thread pool, at most every 5 minutes --> statistics.json
(input thread, no disk)               and at the end of the program
```

- The input thread only increases numbers in memory (NFR-2). The collection is off until the user turns it on (FR-113).
- `statistics.json` in the program folder has a schema version, one entry for each local day with corrections, and the
  totals. An entry has the corrections by kind and direction, the undone ones, and the manual ones for a word and for
  selected text. Days older than 12 months go into the totals (CFG-3).
- The file is replaced in one step, like the settings. A damaged file is kept under another name. A file of a newer version
  is not changed.
- The report of a correction tells whether `Pause` was pressed again for the same word, so that a repetition is not
  counted (FR-115).
- The deletion removes the file, its temporary file and the kept damaged files (FR-114).

## Privacy in code

Typed text lives only in memory: in the buffer, in held keys, in short-lived requests, and in the last undone words that
the engine counts for the offer of a rule. A word gets into the settings file only if the user agrees (SEC-2). Types
that hold text do not show it in `ToString()`, so that it cannot reach a log or an exception by accident. A test runs
typical input with log and telemetry on and searches the output for the text (TST-6).

One method reads text of another program without a command of the user: `UiAutomation.FindCursorPlace` gets the character
before the cursor after a deletion of unknown text. It returns only the kind of the character (`CursorPlace`) and
overwrites the memory. It never reads a field that is marked as a password field.

The log has at most the type, the number and the stack of an error, because a message can contain text. After an
unhandled error the program ends its process itself: .NET would write the message to the event log of Windows. Decisions
about words, resets of the buffer and changes of the focus are not logged, because their times would tell about the
typing. The metrics count the decisions and the resets.

The statistics file has only counters for each day and totals (SEC-6). It gets neither the name of the program, which the
report of a correction has for the traces, nor the number of checked words, which would tell how much the user types.

The build bans network APIs in all projects except `DictionaryBuilder`, which loads its sources (SEC-1). In our own code
of the application only `LoopbackConnections` has an exception.

## Failures

| Failure | Reaction |
|---|---|
| Exception in the hook | Send the held keys, pass the key on, reset the buffer, log the type of the error |
| Hook not installed at the start | Nothing is corrected, the icon is grey, a message tells it |
| Hook removed by Windows | The watchdog installs it again; if that does not help, the pause before the next attempt grows to a minute |
| Data file missing or damaged | Automatic correction is off, the icon is grey, manual correction works, a message tells it |
| Working layout missing (FR-6) | Nothing is corrected, the icon is grey, a message leads to the section "Layouts" of the settings |
| Settings file cannot be written | The changes apply until the end, a message tells it |
| Statistics file damaged or cannot be written | The section "Statistics" and the log tell it. After damage the count starts again; without access the numbers stay in memory until the next attempt |
| Layout did not change | Try the fallback, then log a warning; the text stays corrected. With key codes the old text stays |
| Log cannot be written, receiver of telemetry does not answer | The entries are lost, the program goes on |
| Process ends unexpectedly | Windows removes the hook, the keyboard works as usual |

## Tests

| Project | Covers |
|---|---|
| `Core.Tests`, `Windows.Tests`, `App.Tests`, `DictionaryBuilder.Tests` | The project of the same name, without typing into other programs; Windows is mostly replaced |
| `QualityTests` | Quality of the detection against the thresholds in `thresholds.json`, and the time of a decision (TST-3, CI-4) |
| `IntegrationTests` | The real threads and the program with emulated input in `TestWindow` (TST-2) |

CI runs the input tests in a job of its own, divided among three computers, because they need the desktop for themselves
(CI-3). On other computers they are off, because they type into the foreground window.
