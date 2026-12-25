# Contributing to GlideMouse

Please describe the mouse model, Windows version, driver version, steps to reproduce, observed behavior and expected behavior. Remove Bluetooth addresses, device names, account paths and personal information from screenshots. Keep proprietary binaries and raw device captures out of the repository.

Use the .NET 10 SDK on Windows x64. Run `./build.ps1` from PowerShell 7.2 or later before opening a pull request. Add deterministic tests to `tests/GlideMouse.Tests` for new input paths. Keep simulated contacts separate from shortcut output. Limit system setting writes to explicit user actions.

## Hardware release checklist

- Start with a Bluetooth Magic Mouse 2 using the Apple driver. Confirm scroll up, scroll down and clicks with GlideMouse closed, running, paused and after exit.
- Check the input counters with a second mouse. Only the Magic Mouse should increment them.
- In a browser with history, test both horizontal directions, sustained scrolling, diagonal motion and Shift bypass. Check F8 on two virtual desktops.
- Disconnect and reconnect Bluetooth, then repeat after sleep and resume. Verify the tray icon, pause, exit, silent startup and opening a second instance.
- Change the model dropdown and return to 2015. Check that preview changes leave Windows settings untouched. Test the smallest window, maximize and moving between monitors with different scaling.
- Record hardware results and remaining gaps in the release notes. Publish the tested ZIP and its SHA-256 file together.
