# SmartCapture
**Jul-Tools · Windows · 1.0.0**

Turn a walkthrough into numbered PNG files. SmartCapture compares the current screen with the last saved frame, skips near-duplicates, and writes a CSV timeline. Capture stays local. There is no audio, video encoding, telemetry or keystroke logging.

## Start a session

1. Extract the Windows ZIP from [Releases](https://github.com/Jul-Tools/SmartCapture/releases). Open SmartCapture.exe in an interactive Windows desktop with .NET Framework 4.8. The portable executable is unsigned.
2. Check the selected display and output folder. The default is the primary display and a SmartCapture folder in Documents. Choose a local folder outside cloud sync for sensitive work.
3. Press **F8**. The window hides before sampling starts. Leave each step visible for at least one sampling interval.
4. Pause before entering private information. Resume only when the screen is clear. **F10** stops capture and brings the window back. Select **Open folder** to review your session.

| Action | Default |
| --- | --- |
| Start | F8 |
| Pause or resume | F9 |
| Stop and show results | F10 |
| Save a frame while capturing | Ctrl+Shift+S |

Click a shortcut, then press F1–F11 or a letter or digit with Ctrl or Alt. Shift is optional. Esc cancels an edit. Choose **Save settings**. Shortcuts are global while the app runs. Resolve conflicts before starting. To avoid conflicts with other capture tools, close them or remap the shortcut.

Right-click the tray icon for controls. Double-clicking it pauses capture before displaying the controls. Stop waits for the current PNG write. A frame acquired before Pause can finish saving. If a save fails the session stops and displays the error. The output folder and shortcuts are stored under LocalAppData in Jul-Tools/SmartCapture. Select your display each time you launch.

## Image selection

The defaults are 500 ms and 0.15% changed pixels on a 320 × 180 sample. Channel differences up to 18 are ignored. The saved PNG has the original captured resolution. Use the manual shortcut for tiny changes. A threshold of zero still skips identical samples. Very dark frames are skipped. Capture may miss brief transitions, protected windows, UAC prompts or disconnected sessions. Stop before changing the display arrangement. Review every image before sharing.

## Optional SmartProcess workflow

From Windows PowerShell in the extracted folder, replace the example path with your actual session.

~~~powershell
$session = 'C:\Captures\session-folder'
.\SmartProcess.ps1 -SessionPath $session
# Review titles.csv. Edit Title and optionally CropX, CropY, CropWidth and CropHeight.
.\SmartProcess.ps1 -SessionPath $session -TitlesCsv (Join-Path $session 'titles.csv')
~~~

The first pass uses exact file hashes to create a title list and prepared copies. The second creates another prepared folder with your selected names and crops. Originals stay intact.

## Build and test

Run build.cmd from a Windows desktop with .NET Framework 4.8. It uses the bundled C# compiler and runs synthetic tests. Run Tests.exe --ui in an interactive session for additional window-state checks. No external packages are required.

Manual Windows acceptance check: start in a test desktop, switch focus to another app, pause, change a visible test label, restore it, resume, force a frame and stop. Verify PNG order and capture.csv. Repeat with remapped shortcuts after reopening SmartCapture. Test conflicting shortcuts and an unwritable destination.

Apache License 2.0. See LICENSE.md.
