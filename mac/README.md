# Entry Plus for macOS (unofficial port)

> **Unofficial and untested on a car.** Entry Plus is by [DeathWalkeR](https://github.com/deathwalker80/entry-plus), who
> did not make or check this Mac version: report Mac problems on this fork, not upstream. It writes to the head unit as
> root; use it at your own risk. [PolyForm Noncommercial 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0): no commercial use.

A native macOS build of Entry Plus. The Windows Forms window is rewritten with [Avalonia](https://avaloniaui.net)
(`src/EntryPlus.Mac`); every head-unit step (SSH, HSFZ, archive checks, install, removal) is compiled from the
**unchanged** upstream files in `src/EntryPlus/Core`.

## Build

```sh
brew install dotnet@8
mac/build-app.sh            # Apple Silicon -> out/mac/osx-arm64/Entry Plus.app
mac/build-app.sh osx-x64    # Intel Macs    -> out/mac/osx-x64/Entry Plus.app
```

The app is self-contained and signed ad hoc, not notarized by Apple. On another Mac, macOS blocks the first start: try to
open it once, then **System Settings > Privacy & Security > Open Anyway**.

## Differences from Windows

- **Network:** plug in the ENET cable and leave the adapter on DHCP; macOS gives itself a 169.254.x.x address. Allow
  the **Local Network** prompt the first time, or nothing on the car will answer.
- **Files:** logs, downloads and backups are in `~/Library/Application Support/Entry-Plus`, diagnostics ZIPs in `~/Documents/Entry-Plus`.
- **Updates:** the app only reports a newer upstream release, because upstream releases ship the Windows `.exe`. To
  update, run `git pull upstream main` and then `mac/build-app.sh`.
- **Layout:** the window does not shrink text to fit the screen; make the window bigger or drag the log divider instead.
