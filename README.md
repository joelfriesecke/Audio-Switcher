# Audio Switcher Plugin for Loupedeck & Logi

**Audio Switcher** is a plugin for Loupedeck and Logitech devices running on the Logi Plugin
Service. It switches your default audio **output** and **input** device with a single button press
or a dial, on **Windows and macOS**. Use it to move quickly between headphones, speakers and
microphones during streams and calls.

![License](https://img.shields.io/badge/license-Proprietary-red.svg)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20macOS-lightgrey.svg)
![Logi Plugin Service](https://img.shields.io/badge/Logi%20Plugin%20Service-6.4%2B-green.svg)

## Actions

The plugin adds the following actions to the **Audio** group:

| Action | Type | What it does |
| --- | --- | --- |
| **Audio Output** / **Audio Input** | Button | Pick a specific device in the action editor. Pressing the button makes it the default, and the button shows that device's name. |
| **Cycle Audio Output** / **Cycle Audio Input** | Button | Switches to the next active device. The button shows the current default device. |
| **Audio Output (Dial)** / **Audio Input (Dial)** | Dial | Turn the dial to step forwards or backwards through the devices. The dial shows the current default device. |

Labels update right away when devices are plugged in or removed, or when the default changes
somewhere else, such as in system settings or another app.

On Windows, switching sets the device as default for all three roles: console, multimedia and
communications. On macOS, if alert sounds were following the default output, they follow it to
the new device too.

On devices with haptic feedback, such as the MX Master 4, a switch of the output or input device is
confirmed with a short pulse, and a failed switch with a distinct alert. You can change or turn
off these effects for each event under *Haptic Feedback* in Logi Options+.

## Installation

1. Install **Audio Switcher** from the
   [Logitech Marketplace](https://marketplace.logi.com/plugin/AudioSwitcher/en), either in the
   browser or from the Marketplace tab in Logi Options+ or the Loupedeck software.
2. Drag one of the **Audio** actions onto a button or dial.

You can also download `AudioSwitcher_<version>.lplug4` from the
[Releases page](https://github.com/joelfriesecke/Audio-Switcher/releases) and double-click it. A
release appears there once the same version is available on the Marketplace.

## Requirements

- **OS:** Windows 10 or 11, or macOS
- **Software:** Logi Plugin Service **6.4 or later** (installed with Logi Options+ or the Loupedeck software)
- **Hardware:** Loupedeck CT, Live, Live S, Razer Stream Controller / Stream Controller X, or the
  Logitech MX Creative Console family

## Development

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download). `global.json` pins the SDK line.
- Logi Plugin Service, only for running the plugin locally. You don't need it to build:
  `PluginApi` comes from the official [`LogiPluginApi`](https://www.nuget.org/packages/LogiPluginApi)
  NuGet package, and `logiplugintool` is a local .NET tool pinned in `dotnet-tools.json`.

### Commands

Build and run the tests:

```bash
dotnet build
```

```bash
dotnet test
```

On Windows, the tests also call the real Windows audio service. On macOS, they also call CoreAudio.
They read the devices. The macOS tests also write the current default output and input back
unchanged, so your selected devices stay as they are. A further test loads the built plugin through the plugin
loader of `logiplugintool`, the same loader the Logi Plugin Service uses, to catch packaging
mistakes before a release.

A **Debug** build also registers the build output with a locally installed Logi Plugin Service via
a `.link` file and asks the service to reload the plugin. Attach a debugger with the
*Attach to Logi Plugin Service* configuration in `.vscode/launch.json`.

Create and verify a release package in `artifacts/`:

```bash
dotnet build src/AudioSwitcherPlugin -c Release -t:PackagePlugin
```

Package and install it into the local Logi Plugin Service, or remove it again:

```bash
dotnet build src/AudioSwitcherPlugin -c Release -t:InstallPlugin
```

```bash
dotnet build src/AudioSwitcherPlugin -t:UninstallPlugin
```

The version comes from `version` in
[`LoupedeckPackage.yaml`](src/AudioSwitcherPlugin/package/metadata/LoupedeckPackage.yaml) and is
applied to every assembly.

### Architecture

```
src/
  AudioSwitcher.Core/        platform-independent switching logic, no Logi dependency
    AudioDeviceSwitcher      the only entry point: list, read default, switch, step, Changed event
    Windows/                 Core Audio (MMDevice API, IPolicyConfig, IMMNotificationClient)
    MacOS/                   CoreAudio HAL (AudioObject properties and listeners)
  AudioSwitcherPlugin/       thin Logi Actions SDK layer: plugin lifecycle, six actions, haptic events
tests/
  AudioSwitcher.Core.Tests/  behaviour tests against an in-memory adapter plus OS integration tests
  AudioSwitcherPlugin.Tests/ loads the built plugin through the Logi plugin loader
```

- `AudioDeviceSwitcher` holds all the behaviour: alphabetical ordering, wrap-around stepping,
  caching, coalescing bursts of system notifications into one `Changed` event, and logging a
  repeated failure only once. Actions never talk to the operating system directly.
- `IAudioEndpoints` is the seam between this logic and the operating system. It has one adapter
  per platform and an in-memory adapter for tests. The factory picks the platform adapter at
  runtime, so one package and one binary serve both platforms (`pluginFolderWin` and
  `pluginFolderMac` both point to `bin`).
- On Windows, all COM calls run on one long-lived STA thread.
- On macOS, the adapter calls the system CoreAudio framework through source-generated P/Invoke
  (`LibraryImport`). No native binaries are shipped.
- Device ids that earlier versions saved in actions (the endpoint GUID on Windows) are unchanged,
  so existing layouts keep working.

CI builds and tests on Windows and macOS for every pull request and every push to `main`, and
attaches the packaged plugin as a build artifact.

## License

**Proprietary**: personal, non-commercial use only. See [LICENSE](LICENSE) for the full End User
License Agreement.

---

*This plugin is a community project and is not affiliated with Logitech or Loupedeck.*
