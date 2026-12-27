# KeyboardSwitcher architecture

Status: Approved (2026-12-25). Requirement ids refer to [PRD.md](PRD.md).

## Projects

```text
KeyboardSwitcher.App ---------> KeyboardSwitcher.Windows ---------> KeyboardSwitcher.Core
WPF, tray, sounds, settings     hook, input, layouts, focus,        detection, rules, buffer,
file, logging, telemetry        clipboard, process information      correction engine, settings model
```

`Core` has no Windows API, file access or clock. It gets data as streams and time through `TimeProvider`, so almost all
behaviour is tested without a keyboard. `Windows` implements the interfaces that `Core` defines. `App` creates and
connects the objects in one place, without a dependency injection container.

| Core folder | Responsibility |
|---|---|
| `Layouts` | Key-to-character tables of the two working layouts, conversion of text |
| `Input` | Typed keys of the current word and the previous words of the phrase, reset rules |
| `Detection` | Dictionary, n-gram model, context, score |
| `Rules` | Word rules and application modes |
| `Correction` | State machine that turns a key into a decision, undo, letter case |
| `Settings` | Settings model, defaults, validation |

## Threads

| Thread | Work | Must not |
|---|---|---|
| Input | Message loop, keyboard hook, buffer, decision | Wait, use the disk, call other processes |
| Replacement | Sends corrections, switches the layout, replays held keys | Touch the buffer directly |
| Clipboard | STA thread for the selected text | - |
| Focus | Window, layout, password field and elevation checks | - |
| UI | WPF windows, tray icon | Call the engine directly |
| Background | Log, telemetry, sounds, settings file | - |

The input thread owns the engine state, so the engine needs no locks. Other threads send it messages through a queue
that wakes its message loop. Settings and focus information are immutable snapshots that are replaced as a whole
(NFR-3).

## Path of a key press

```text
physical key
   |
low-level keyboard hook (input thread)
   |-- own input, recognised by a marker ------------> pass on
   |-- replacement in progress ----------------------> hold in the queue
   |-- hotkey ---------------------------------------> hold, manual correction
   |-- reset key, shortcut --------------------------> reset the buffer, pass on
   |-- letter ----> buffer --> early check ----+
   |-- boundary --> full decision -------------+
                                               |
                         no correction <-------+-------> correction
                         pass the key on                 hold the key, start the replacement
```

The decision is made inside the hook, because the hook must say at once whether the key passes. This is safe for the
time limit: the decision only reads tables in memory. The replacement itself runs on another thread.

### Replacement

1. The input thread holds the key and all later physical keys.
2. The replacement thread checks that the same window and field still have the focus. If not, it cancels (NFR-4).
3. It sends one `SendInput` call: Backspace for each character, the new text as Unicode input, then the held boundary
   key.
4. It requests the new layout and checks that the layout changed.
5. It replays the held keys in order. The input thread returns to normal work.

If a step takes longer than 500 ms, the held keys are released and the correction ends (NFR-6). Held Ctrl, Alt or Win
cancels a correction, because Backspace would have another meaning.

## Main decisions

| Topic | Decision | Reason | Risk |
|---|---|---|---|
| Key capture | `WH_KEYBOARD_LL` on its own thread | Works without administrator rights and without code in other processes | Windows removes a slow hook without notice |
| Hook watchdog | Raw Input reports keys independently; if the hook misses them, it is installed again (NFR-5) | A removed hook is not reported | - |
| Mouse clicks | Raw Input instead of a mouse hook | A mouse hook delays every mouse move | - |
| Characters | Tables from `ToUnicodeEx` for each layout, built when layouts change | Supports every layout variant (FR-4), no call per key | Dead keys need tests |
| New text | Unicode input | Does not depend on the moment when the layout changes | Some programs accept only key codes, see modes |
| Layout change | `WM_INPUTLANGCHANGEREQUEST` to the focused window, then a check; fallback is the system shortcut | Changes only the active window | Some programs ignore the message |
| Own input | Marker in `dwExtraInfo` | Input of other tools and of tests is still handled | - |
| Password fields | Window style first, UI Automation second, on the focus thread; no correction until the answer or a short timeout | UI Automation can be slow | Some programs do not mark the field |
| Cells of Excel | The grid and the cell editor, two windows, count as one place for the text (FR-68); both are known by their class and are not asked | The focus moves after the first letter, and an answer would come after the next ones | The window classes are not documented |
| Fields with suggestions | In a combo box, the entry of a list that UI Automation names as the focused element counts as the same field (FR-64); an event there asks again without the state "unknown" | A page moves this focus after almost every letter, but the text cursor stays in the field | If a script moves the focus without Tab, Enter or a click, the old field stays known until the answer, at most about one second |
| Selected text | Copy, convert, paste, restore the clipboard; own content is excluded from the clipboard history | Works in most programs | Complex formats may be lost |
| Tray icon | `NotifyIcon` of Windows Forms with a WPF menu | Part of the Desktop Runtime | - |
| First menu | When the hook and the icon work and the UI thread is idle, the program creates one menu in an invisible window and throws it away (FR-75) | WPF starts its render engine and loads the theme only at the first window, which made the first click slow | The memory of the first menu is used from the start |
| Drawing | WPF draws in software, not with the graphics card | Without an open window WPF releases the card, and each menu waited 0.1 to 0.4 s to get it again; the driver also took about 40 MB | Large animated windows would be slow; the program has none |
| Program icon | An `.ico` file drawn by `DictionaryBuilder`, in the executable and as a WPF resource for the settings window | Reproducible, each size has its own pixels | - |
| Interface | WPF with the built-in Fluent theme, `CommunityToolkit.Mvvm` (MIT) | Windows 11 look without a large library | The theme API may still be marked experimental |
| Log | `Microsoft.Extensions.Logging` with a Serilog file sink (Apache-2.0) | Daily files and retention are built in | - |
| Telemetry | OpenTelemetry with the OTLP exporter, started only when enabled | Standard, works with Aspire Dashboard | The exporter uses the network: the address is checked for loopback |

## Per-application compatibility

An application profile has the mode (FR-40) and technical options: Unicode or key-code input, a delay between
Backspace and text, and the way to change the layout (FR-43). Built-in profiles are data, so that a new program needs
no code change.

## Settings and data

- `settings.json` has a schema version. It is written to a temporary file and then replaced (CFG-2).
- `data/` holds the dictionary and n-gram files made by `DictionaryBuilder`, see
  [dictionary-analysis.md](dictionary-analysis.md).
- Autostart is a value in the `Run` key of the current user. On start the application corrects the path if the folder
  was moved.

## Privacy in code

Typed text lives only in the buffer and in short-lived values of the engine. Types that hold it do not show it in
`ToString()`, so that it cannot reach a log or an exception by accident. A test runs typical input with log and
telemetry on and searches the output for the text (TST-6).

## Failures

| Failure | Reaction |
|---|---|
| Exception in the hook | Pass the key on, reset the buffer, log the type of the error |
| Hook removed by Windows | The watchdog installs it again |
| Data file missing or damaged | Automatic correction is off, the icon is grey, manual correction works |
| Layout did not change | Try the fallback, then log a warning; the text stays corrected |
| Process ends unexpectedly | Windows removes the hook, the keyboard works as usual |

## Experiments before stage 2

1. Does one `SendInput` call keep its order in browsers, Electron, Office, Visual Studio and Windows Terminal?
2. How is the active layout read reliably for console windows?
3. Which programs ignore `WM_INPUTLANGCHANGEREQUEST`?
4. Does the input emulation work reliably on GitHub-hosted runners (CI-3)?
