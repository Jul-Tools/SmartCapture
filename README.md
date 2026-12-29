# SmartCapture

**Jul-Tools · Windows · 1.4.0**

[Download for Windows](https://github.com/Jul-Tools/SmartCapture/releases/latest/download/SmartCapture-Windows.zip) · [Try the interactive demo](https://jul-tools.github.io/SmartCapture/) · [Release notes](https://github.com/Jul-Tools/SmartCapture/releases/latest)

Turn a software walkthrough into numbered, full-resolution screenshots for training, support tickets or step-by-step documentation. SmartCapture checks the selected display at regular intervals, skips similar frames and writes a timeline. It captures still images only. It does not record audio, video or typed keys.

## Get started

Use an interactive Windows desktop with .NET Framework 4.8. Extract the portable Windows package and open **SmartCapture.exe**. The executable is unsigned. If you downloaded the GitHub source ZIP, follow [Build and test](#build-and-test) first.

1. Choose **Capture display**. Select a single screen to keep unrelated windows out of your guide. **All displays** captures the entire virtual desktop.
2. Open **Settings** and check **Session folder**. The default is SmartCapture under Documents. Choose **Save settings**.
3. Click **REC** or press **F8**. The recorder hides. Leave the first screen visible for at least one second with the default settings. Then hold each step for at least one sampling interval.
4. Press **F9** to pause before entering sensitive information. Clear the screen and press **F9** again to resume. Use **Ctrl+Shift+S** during recording to save a small change that automatic selection might skip.
5. Press **F10**. Wait for the window to return, then click **Folder** to review the session.

**Help** opens a five-part guide inside the recorder. Select any topic or use **Next**. **Start** shows the selected display, interval and threshold. **Shortcuts** uses your current keys. **Interval** and **Change %** explain the current settings with examples. **Find files** shows the destination before recording and the session path afterward. **Open session** becomes available after stopping. **Esc** closes Help.

## Which monitor will I capture?

Choose a screen under **Capture display**. A two-second badge appears on the selected monitor with its number, resolution and **Primary** label if it is the Windows main screen. The numbers follow SmartCapture’s display list and may differ from Windows Settings. **All displays** shows one badge per monitor and saves the whole desktop as one PNG per step.

Click **Identify** to repeat the check without changing the selection. It works before recording, even when both monitors have the same resolution. Starting REC closes the badges before the first sample. If you reconnect or rearrange displays, restart SmartCapture.

## Controls and shortcuts

| Action | Default | What happens |
| --- | --- | --- |
| Record | F8 | Creates a new session and hides the window |
| Pause or resume | F9 | Suspends sampling or resumes with a fresh frame |
| Stop | F10 | Finishes any pending write and restores the controls |
| Save frame | Ctrl+Shift+S | Requests a frame while recording, even for a small change |

Shortcuts work while another app has focus. In **Settings**, click a key, then press F1–F11 or Ctrl or Alt with a letter or digit. Shift is optional. Press Esc to cancel an edit. **Reset shortcuts** restores the four defaults. Resolve any conflicts before recording.

**Save settings** stores the output folder, interval, threshold and shortcuts in `%LOCALAPPDATA%\Jul-Tools\SmartCapture\settings.txt`. Starting a session also saves these settings. Choose your display again at launch.

### Where did the window go?

Look near the Windows clock, including the **^** overflow menu. A red dot indicates recording and yellow bars indicate pause. Hover for shortcuts. Right-click for controls or left-click to pause and bring the window back. Opening the same version of SmartCapture again also restores the existing window. Resume when ready.

## Recording an installer

Start recording before launching the installer. Windows may switch to a protected desktop for the administrator prompt. SmartCapture cannot capture that prompt. When a screen read fails during the switch, the tray tooltip shows **WAITING**. The app retries at the configured interval or 500 ms, whichever is longer. The session, timer and output folder stay open. The next successful automatic read uses the resume rule. Black samples are still skipped. A manual pause or stop overrides retries. File write errors still stop capture and show an error.

After responding to the prompt, leave the installer visible for a moment. Check the PNG sequence and capture.csv after stopping. A protected screen that returns a black image instead of a read error may only increase the black-frame counter. Pause manually before entering sensitive information on a regular desktop.

## Find and use the captures

Each recording creates a separate folder under the selected destination. A session named `20261229_174737_526_8a2744` would contain files like these.

| File | Contents |
| --- | --- |
| `000001.png`, `000002.png`, … | Saved steps in order, at the captured resolution |
| `capture.csv` | One row for each saved PNG, including filename, local timestamp with offset, reason and change percentage |

The CSV reasons are `start`, `change`, `manual` and `resume`. The first saved image has a change value of 100 because there is no previous sample. **Saved** counts PNG files. **Similar** and **black** count discarded samples. Skipped samples have no CSV row.

SmartCapture writes to the selected folder and has no upload or telemetry feature. Documents may be redirected to OneDrive. For private work, select an approved folder outside cloud sync. A frame acquired before pause may finish saving afterward. Review every image before sharing.

## Tune automatic selection

| Setting | Default | Range | Effect |
| --- | --- | --- | --- |
| Interval | 500 ms | 200–5000 ms | Lower values check more frequently and may increase load |
| Change | 0.50% | 0–100% | Higher values require a larger visual change |

At **500 ms**, SmartCapture aims for two checks per second. At **1000 ms**, it aims for one. Checks can run more slowly when the computer is busy. Shorter intervals help catch brief menus and use more CPU. A check does not always produce a file.

At **0.50%**, at least **288 of 57,600 sampled pixels** must change compared with the last saved image. Smaller changes can accumulate until they cross the threshold. For a single checkbox, use the manual shortcut. The sample is only used for comparison. PNGs retain the captured resolution.

**Upgrading?** Existing settings are preserved. To switch from 0.15% to the new default, open Settings, set Change to 0.50% and select Save settings.

The recorder compares a 320 × 180 sample against the last saved image. A pixel counts as changed if any RGB channel differs by more than 18. The threshold applies to the percentage of changed sample pixels. Identical automatic samples are skipped even at zero. Start, resume and manual frames bypass the similarity filter. Very dark samples are skipped in all modes. The first check after starting or resuming waits at least 500 ms.

| Symptom | Try this |
| --- | --- |
| Too many similar PNGs | Raise Change gradually, for example to 1.00%, and check the CSV. Animations and notifications can trigger saves. |
| A tooltip or checkbox is missing | Hold the step longer, lower Change or use Save frame while recording. |
| No PNGs | Check the selected display, folder access and black-frame counter. Protected content, UAC prompts and disconnected desktops may be unavailable. |
| Shortcut unavailable | Pick a different combination or close the conflicting app. |
| Display layout changed | Stop capture and restart the app before recording again. |

## Optional processing with SmartProcess

In Windows PowerShell, open the extracted package folder and replace the example path with your session folder.

```powershell
$session = 'C:\Captures\20261229_174737_526_8a2744'
.\SmartProcess.ps1 -SessionPath $session
```

The first pass filters byte-identical PNGs using SHA-256, creates a dated Prepared folder and writes `titles.csv` if missing. Edit **Title** for each step. To crop, set **CropX**, **CropY**, **CropWidth** and **CropHeight** in pixels from the top-left corner. Keep **Source** unchanged. Save the CSV and run the second pass.

```powershell
.\SmartProcess.ps1 -SessionPath $session -TitlesCsv (Join-Path $session 'titles.csv')
```

The script creates a new Prepared folder with numbered, titled copies. Original PNGs remain intact.

## Build and test

From a Windows command prompt in the repository root, run the following commands with .NET Framework 4.8 installed.

```bat
build.cmd
Tests.exe --ui
```

The build uses the .NET Framework C# compiler, embeds the Jul-Tools logo and application icon, and runs the synthetic image tests. The optional UI tests require an interactive desktop. Close other SmartCapture instances first to free the global shortcuts. No external packages are required.

Before distributing a build, verify the tray menu, second launch, display scaling, remapped keys and saved files on Windows. Try a folder without write permission and confirm the app reports a failure.

## License

[Apache License 2.0](LICENSE.md)
