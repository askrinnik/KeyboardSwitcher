# Input experiments

Date: 2026-12-26. Answers to the questions that were open before the input code was written.
[architecture.md](architecture.md) describes the result.
Requirement ids refer to [PRD.md](PRD.md).

## Result

| Question | Answer |
|---|---|
| Does one `SendInput` call keep its order? | Yes: no key of a second thread came between, in 100 of 100 runs. The text was right in all targets, except for rare errors that did not repeat (section 1) |
| How is the active layout read? | `GetKeyboardLayout` for the thread of the IME window. For conhost the thread of the console window is wrong |
| Does `WM_INPUTLANGCHANGEREQUEST` work? | Yes, when posted to the focused window. Usually within 2 ms in the foreground |
| What is the fallback? | The system shortcut. `AttachThreadInput` with `ActivateKeyboardLayout` does not work |
| Does input emulation work in CI? | Yes, GitHub-hosted runners have an interactive desktop |
| Do hook and Raw Input work together? | Yes, but not while a window of our own process has the focus |

Not measured: the complete correction with held keys, and physical keys. See [What stays open](#what-stays-open).

## Method

Each statement is marked **measured**, **documented** (Microsoft Learn) or **assumed**.

| Run | Computer | Input |
|---|---|---|
| Local | Windows 11 build 26300, **locked session**, three layouts | Messages only, no foreground window, no `SendInput` |
| CI 1 and CI 2 | GitHub-hosted `windows-latest`, build 26100 | `SendInput`, own window in the foreground |

The targets were own windows (Win32 edit, WPF, Windows Forms), conhost, Windows Terminal (local run only) and Edge with
a temporary profile. The programs were throwaway code. All input in CI was injected; nobody pressed a physical key.

## 1. Replacing text with `SendInput`

One round deletes 6 characters and writes 6 Cyrillic characters and a space.

| Target | One call, Unicode | Separate calls, Unicode | One call, key codes |
|---|---|---|---|
| Win32 edit | 600 of 600 | 200 of 200 | 200 of 200 |
| Windows Forms | 300 of 300 | 200 of 200 | 200 of 200 |
| conhost | 300 of 300 | 200 of 200 | 200 of 200 |
| WPF, CI 1 | **298 of 300** | **198 of 200** | 200 of 200 |
| WPF, CI 2 | 1,300 of 1,300 | - | 600 of 600 |
| Edge, CI 1 | **23 of 24** | 24 of 24 | - |
| Edge, CI 2 | 569 of 569 | - | - |

The WPF row of CI 2 includes 250 rounds without a hook, and the Edge row includes rounds only 5 ms apart. A pause of 20
ms between Backspaces and text made no difference: 250 of 250 in WPF, 217 of 217 in Edge (not in the table).

- **Measured:** the wrong results of CI 1 did not repeat in CI 2. Their cause is not known, because CI 1 did not record
  the text. The method was different too: in CI 1 WPF ran inside the test process, and the Edge text was read from the
  window title, which is about 200 ms late. In CI 2 WPF had its own process and the page checked the text itself.
- **Measured:** in the fast Edge series the page reported 269 of 300 rounds before the time limit, all correct. The
  other 31 were late or lost; a lost key would have made a later round wrong, so late is likely (**assumed**).
- **Measured:** when a second thread typed 5 keys, one call kept the word whole in 100 of 100 runs. With separate calls
  the keys landed inside the word in 100 of 100 runs.
- **Documented:** events of one call are not mixed with other input. A key that is already down is not reset. Blocking
  by a program with higher rights is not reported.
- **Measured:** the call took 0.25 ms (median) without hook events and 2.5 ms when our hook saw its 26 events. The text
  was complete after 4 to 9 ms (median) in all targets except Edge, where this time was not measurable.

**Consequence:** one call with Unicode input stays the standard, without a pause. Never split it. Key codes and a pause
stay options of an application profile (FR-43).

## 2. Reading the active layout

- **Measured:** `GetWindowThreadProcessId` of a conhost window returns a thread of the program inside the console. The
  layout of this thread never changes. `ImmGetDefaultIMEWnd` returns a window of the real conhost thread.
- **Measured:** in 50 switches the typed character matched the layout of the IME thread 50 times, and the layout of the
  window thread 25 times, which is chance.
- **Measured:** in Win32, WPF, Windows Forms, Edge and Windows Terminal both windows belong to the same thread, so one
  rule fits all.
- **Measured:** `GetConsoleKeyboardLayoutName` failed in conhost and in Windows Terminal.
- **Assumed:** a thread without an IME returns no IME window. `ImmGetDefaultIMEWnd` for a window of another process is
  not documented.

**Rule:** take the focused window (`GetGUIThreadInfo`, otherwise the foreground window), then the thread of its IME
window (otherwise the thread of the window itself), then `GetKeyboardLayout`.

## 3. Changing the layout

`PostMessage(focused, WM_INPUTLANGCHANGEREQUEST, 0, layout)`, 100 changes each, all successful. Times are median / p95 /
maximum in ms until `GetKeyboardLayout` shows the new layout.

| Target | Foreground, CI 1 | No foreground, local |
|---|---|---|
| Win32 edit | 0.6 / 0.7 / 1.0 | 1.7 / 3.0 / 8.8 |
| Windows Forms | 0.8 / 1.1 / 1.4 | 1.3 / 3.1 / 3.4 |
| WPF | 1.0 / 1.2 / 1.4 | 1.3 / 3.6 / 4.8 |
| conhost | 0.5 / 0.7 / 0.8 | 1.2 / 2.7 / 3.9 |
| Edge | 0.8 / 1.0 / 1.1 | 1.4 to 4.3 / 3.3 to 12.5 / 402 (300 changes) |
| Windows Terminal | - | 1.4 / 2.6 / 5.3 |

- **Measured:** a program that is busy for 300 ms changes after 280 ms. A window that does not pass the message to
  `DefWindowProc` ignores it; a request to its focused child still works.
- **Measured:** other processes keep their layout. A second window of the same process followed the foreground window.
- **Measured:** `LoadKeyboardLayout("00000419")` gave a working Russian layout on the runner, which has only English.
  **Documented:** it affects the whole system. Use it in CI tests only.

### Fallback: the system shortcut

| Shortcut, two layouts, default settings | Changed | Median / maximum, ms |
|---|---|---|
| Win+Space | 6 of 6 | 5.5 / 15.9 |
| Left Alt+Shift | 6 of 6 | 7.8 / 16.0 |
| Ctrl+Shift | 0 of 6 | - |

- **Measured:** the foreground window stayed the same. `AttachThreadInput` with `ActivateKeyboardLayout` changed only
  the layout of the caller.
- **Assumed:** Alt+Shift and Ctrl+Shift depend on a setting of the user, Win+Space does not. With three or more layouts
  a shortcut goes to the next one, not to the wanted one.

**Rule:** use Win+Space, only with no modifier held, only while the target is in the foreground, and at most once per
installed layout with a check after each press. Read the layout again before the first press: a slow program may have
accepted the request in the meantime.

### Order of keys and the request

- **Measured:** request, then a key at once: the key used the new layout in 100 of 100 runs.
- **Measured:** key, then the request at once: the key also used the **new** layout, in 2 of 2 runs (few, because the
  step ran out of time). **Documented:** `GetMessage` takes posted messages before input messages, which explains it.

**Consequence:** a boundary key that is sent as a key code can change its character. Send a punctuation boundary as
Unicode. Space, Enter and Tab are the same in both layouts and stay key codes.

## 4. Desktop and CI

| Check | Locked session | GitHub runner |
|---|---|---|
| `GetUserObjectInformation(UOI_IO)` | 0 | 1 |
| `OpenInputDesktop` | Error 5 | Success |
| `WTSSessionInfoEx` flags | 0 (locked) | 1 (unlocked) |
| Own window can get the foreground | No foreground window exists | Yes |
| Probe key arrives | Not tried | Yes, after 2.4 ms |
| `Environment.UserInteractive`, hook installation | Success, useless as a check | Success |

All rows are **measured**.

**Consequence (CI-3):** input tests can run on GitHub-hosted runners. Two runs do not prove stability. Each test must
first check `UOI_IO`, the foreground window and one probe key, and report "no interactive desktop" as its own result.

## 5. Hook, Raw Input and dead keys

Raw Input was registered with `RIDEV_INPUTSINK`. 100 key events each.

| Focused window | Raw Input registered | Hook lets keys pass: hook / Raw Input | Hook swallows keys: hook / Raw Input |
|---|---|---|---|
| Other process | Yes | 100 / 100 | 100 / **0** |
| Other process | No | 100 / - | 100 / - |
| Own process | Yes | **0** / 100 | **0** / 100, keys arrive in the window |
| Own process | No | 100 / - | 100 / - |

- **Measured:** when our process has Raw Input for the keyboard, its hook gets nothing while one of its own windows has
  the focus. No documentation was found for this.
- **Measured:** a swallowed key is not reported by Raw Input. Clicks are: 20 of 20 button events in each run.
- **Measured:** own input has the injected flag and an unchanged `dwExtraInfo` in the hook (17,800 of 17,800 events in
  conhost). Raw Input shows the marker too, and no device handle for injected keys.
- **Documented:** Windows removes a slow hook without notice; the limit is at most 1,000 ms.
- **Measured:** a waiting dead key is shared between processes. One `ToUnicodeEx` call without flag 4 destroyed the dead
  key of another program: 0 of 50 accents survived. With flag 4 it was 50 of 50.
- **Measured:** while a dead key waits, a call with flag 4 returns the accent and the letter, 2 characters.

## Consequences by task

**P2.5, layouts.** Read the layout by the rule of section 2, again after each focus change. Always use flag 4. If a
letter gives more than one character while a table is built, a dead key waits: build the table again later.

**P2.6, hook.**

- The watchdog acts when Raw Input reports a key that the hook did not see. It must ignore keys with our marker, and all
  keys while a window of our own process has the focus; otherwise it installs a healthy hook again and again.
- The reverse, hook without Raw Input, is normal: the key was swallowed.
- Stop the watchdog and reset the buffer when the session is locked (SEC-5).
- Correction and global hotkeys do not work in our own windows. The settings window must take a new hotkey from the key
  events of WPF, not from the hook. If the hook is needed there, remove the keyboard registration of Raw Input while our
  window has the focus; the hook then works.

**P2.7, focus.** A conhost window reports the program inside, for example a shell, as its process. Recognise it by the
class `ConsoleWindowClass` (FR-15, FR-40). Send requests to the focused child, not to the top window.

**P2.8, replacement.**

- One call: Backspaces, Unicode text, boundary (punctuation as Unicode). Then the request, then poll the layout every 1
  to 2 ms.
- Use the fallback after about 100 ms; the total stays below 500 ms (NFR-6).
- Hold keys until the change is confirmed. Replay until nothing is held, and end the hold in the same locked step that
  finds the queue empty.
- Add the complete sequence as an integration test: hold, one call, request, confirmation, replay, while a second
  process types. Count lost, doubled and reordered characters, also for keys that arrive during the replay, and measure
  the time.

**P2.13, end-to-end tests.** The target window must be in another process, or the hook sees nothing. Check the desktop
first (section 4). Load the Russian layout on the runner. Repeat WPF and Edge often and print the text of every wrong
result.

## What stays open

- **Complete sequence with held keys:** its step in CI 2 stopped at its own safety check before the first round, for a
  cause that was not found. In CI 1 the hook saw no keys, so that step proves nothing. Task P2.8.
- **Physical keys:** order, Raw Input and swallowing were measured with injected keys only. Stage 4.
- The cause of the wrong WPF and Edge results of CI 1. Task P2.13 watches for them.
- The shortcut with three or more layouts, and input in Windows Terminal.

## Checks for stage 4 with real programs

- Physical keyboard: fast typing during a correction, and the watchdog.
- Word, Excel, Outlook: order, their own autocorrection, layout change.
- Visual Studio and VS Code: open completion lists, layout change.
- Browsers with real profiles: address bar, large web editors.
- Windows Terminal, other Electron programs and messengers.
- Games and remote desktop: they can ignore Unicode input and the layout request.
- Programs that run as administrator: input is blocked without an error.
