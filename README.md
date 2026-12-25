# GrabResize · 随手调窗

[简体中文](README.zh-CN.md) · Windows 11 x64 · [MIT](LICENSE)

**Hold the Back button on your mouse and drag anywhere inside a window to resize it.** Even a sliver of the window is enough. Release to finish. A quick tap still goes back.

![Gesture illustration showing X1 drag and proportional wheel zoom](docs/demo.gif)

## Try it in ten seconds

Download **GrabResize.exe** from **Releases** and run it. Pick **Try it out** to open a practice window. Hold **X1** inside it and drag diagonally. No side buttons? Select **Middle** and hold the wheel down, or choose **Custom** to try Alt + left drag.

| Gesture | Result |
| --- | --- |
| Hold X1 and drag | Right adds width, down adds height. Drag diagonally for both. |
| Hold X1 and scroll | Scale around the initial pointer position, about 5% per notch. |
| Hold Shift while dragging | Move the edge at one fifth speed. |
| Press Esc before releasing | Cancel the gesture. |
| Tap X1 | Go back. Hold still for half a second to suppress a tap. |

The target stays locked even if the pointer crosses another window. **Nearest edge** divides a window into nine zones. The center adjusts the bottom-right corner.

<img src="docs/en.png" alt="GrabResize settings in English" width="552">

## Choose your gesture

- Select X1, X2 or Middle. A quick tap keeps its normal function unless disabled. Holding the middle button to resize takes over gestures such as middle-drag panning.
- Choose **Custom**, press keys in the left field, then choose a mouse button. Use Ctrl, Alt or Shift alone or combined, optionally with a letter, digit, Space or F1–F24. Hold the keys first, then hold the mouse button to drag or scroll.
- Keys still reach the active app. Avoid existing shortcuts. Release the keys to click normally with the left or right button. Shift no longer slows dragging when it is part of the binding.

<img src="docs/binding-en.png" alt="Record keys and select a mouse button" width="480">

## More settings

- **Full-screen protection** is on by default. Gestures pass through if the active window or the one under the pointer covers an entire monitor. Regular maximized windows with title bars remain adjustable.
- **Excluded apps** also covers windowed games. Pick from **Open apps**, browse for an executable or enter one name per line. Save to exclude the active app or the app under the pointer. Matching ignores case and folder. Delete a line and save to restore.
- These settings skip gestures while the utility stays running. Some protected processes or unusual full-screen windows may escape detection. Pause or quit from the tray if needed.
- **Start at sign-in** is opt-in and adds a shortcut for the current Windows account. If a previous version is detected, check the box to switch to this copy. Leaving it unchecked preserves the previous shortcut. Disable startup before moving or deleting the EXE.

<img src="docs/options-en.png" alt="Full-screen protection, login and excluded apps" width="480">

## Everyday use

- Click the tray icon for settings. Right-click for undo (16 steps), pause or quit. Closing settings leaves the utility running. Pause resets on restart.
- Use the top-right language button to switch between English and Simplified Chinese. Tab and Shift+Tab cycle through options. Press Enter or Space to choose.
- If upgrading from 随手调窗, quit the old tray instance first. Replace any existing startup shortcut. Both versions share settings.

## Limits and privacy

Check vendor button mappings if the practice window does not respond. Fixed dialogs, some full-screen apps and elevated windows may resist resizing. Windows minimum sizes still apply.

The app uses a Windows mouse hook while running. It processes gestures locally, keeps undo history in memory and stores preferences in <code>%LOCALAPPDATA%\随手调窗\options.txt</code>. No network requests or telemetry. To remove it, quit, delete the EXE and remove any shortcut you added. Delete the settings file only if you want to reset preferences.

## Build and test

Use 64-bit Windows PowerShell on Windows 11 x64 with the .NET Framework 4.x compiler. No NuGet packages. From the repository root run

    .\build.ps1
    .\build.ps1 -Test

The first command creates <code>out\GrabResize.exe</code>. The second runs tests on a temporary Windows desktop before building. Use an interactive desktop at 1920 × 1080 or larger. The tests simulate mouse messages. Verify physical buttons and game compatibility separately.

[Release notes](CHANGELOG.md) · [MIT license](LICENSE)
