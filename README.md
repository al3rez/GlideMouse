# GlideMouse

A native Windows Forms companion for the Bluetooth Magic Mouse 2. Turn fast horizontal scrolling into browser navigation or virtual desktop shortcuts. Adjust Windows mouse settings and watch input counters from a single dark control panel.

[Download for Windows x64](https://github.com/al3rez/GlideMouse/releases) · [Report an issue](https://github.com/al3rez/GlideMouse/issues)

![GlideMouse with the Magic Mouse 2 profile and sample settings](https://raw.githubusercontent.com/al3rez/GlideMouse/main/docs/screenshot.png)

## Getting started

This release candidate targets **Windows 11 x64** and the **2015 Lightning Magic Mouse 2** over Bluetooth. Live gestures require the Apple Wireless Mouse driver. Hardware detection was checked with version 6.1.7700.0 and product ID 0269.

Apple's driver provides native scrolling. Test scrolling in a long document with GlideMouse closed first. If it fails, check **Settings → Bluetooth & devices → Mouse**, choose multiple lines and set the count to 3. Check Bluetooth pairing and the driver in Device Manager. GlideMouse does not install or distribute drivers.

1. Download the ZIP and `SHA256SUMS.txt` from the same release. Compare the result of `Get-FileHash .\GlideMouse-*-win-x64.zip -Algorithm SHA256` with the published hash.
2. Exit any running copy through the tray menu. Extract the ZIP and open `GlideMouse.exe` as a regular user. The executable is unsigned and includes the .NET desktop runtime.
3. Check **Driver Info**. Open **Preview** and scroll to see the vertical and horizontal counters. Switch to your browser to try navigation. Shortcuts pause while a GlideMouse window has focus.

## Controls

| Action | Default behavior |
| --- | --- |
| Scroll vertically | Windows and the Apple driver deliver normal wheel events. |
| Swipe sideways quickly | Back or Forward. Use **Swap swipe direction** to reverse the mapping. |
| Hold F8 and swipe sideways | Switch virtual desktops. The dropdown exchanges the horizontal modes. |
| Hold F8 and scroll up or down | Optional Task View or Show Desktop. Both start disabled. |
| Hold Shift, Ctrl, Alt or the Windows key | Skip GlideMouse shortcuts. |
| Close the window or select Hide | Keep gestures running in the notification area. Use the tray menu to pause or exit. |

Higher horizontal sensitivity means fewer wheel steps are required in a short burst. The foreground app still receives the original scroll and F8 events. Some apps handle horizontal scrolling or F8 themselves. Elevated apps may reject shortcuts.

**Windows wheel lines, pointer speed and button swap affect all mice** and persist after exit. The Apple right-click preference may require reconnecting the mouse. The preview scrolling checkbox never disables Windows scrolling. If the label reads **Windows off**, use the reset arrow in Scrolling to restore three lines.

### What the asterisk means

Controls and groups marked **\*** apply to simulated contacts in **Preview**. Apple's Windows driver does not provide individual contacts through the wheel events used here. Finger count, tap-to-click, lift filtering, per-finger middle clicks, scroll reversal and momentum are simulations. The 2009 and 2024 USB-C dropdown entries edit offline profiles only. Selecting one keeps the 2015 profile active on the connected mouse.

## Local data and removal

Profiles are saved in `%LOCALAPPDATA%\GlideMouse` as JSON. The previous readable profile is used if the current file is damaged. **Settings → Import original settings** optionally reads selected preferences from one existing Magic Mouse Utilities profile and asks before replacing the selected GlideMouse profile.

The app has no telemetry, network client, service, scheduled task or automatic startup entry. It receives mouse reports through Windows Raw Input and checks modifier keys when handling wheel input. Counters stay in memory. Only matching Bluetooth Magic Mouse 2 reports can trigger shortcuts. Start with `--tray` to keep the window hidden. A second normal launch opens the running instance.

To remove GlideMouse, choose **Exit** and delete the extracted folder. Keep the local profile folder to preserve your settings. Restore any changed Windows settings through Mouse settings. The Apple driver is managed separately.

## Build and test

Use Windows x64, PowerShell 7.2 or later and the .NET 10 SDK. A physical mouse is optional for the standard build.

```powershell
./build.ps1
./build.ps1 -CheckDevice  # Also require the Apple driver and a matching Raw Input mouse
```

The script tests input parsing, gesture thresholds, simulated contacts, profile recovery and wheel settings. It publishes a self-contained executable, starts a hidden listener without sending shortcuts and checks the layout at six sizes across three model profiles. Output goes to `artifacts/release`. The sample image uses a generic device and default profile. Hidden dropdowns are drawn from their selected items for export.

For a shorter development cycle, use `dotnet run --project tests/GlideMouse.Tests -c Release`. See [contributing](https://github.com/al3rez/GlideMouse/blob/main/CONTRIBUTING.md) for manual hardware checks.

## License

MIT for the GlideMouse source. The ZIP includes separate .NET runtime notices. This independent project has no affiliation with Apple or Magic Utilities.
