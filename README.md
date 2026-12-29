# Logitech Profiler 5.10 for the Driving Force GT, with Memory Integrity on

Logitech Gaming Software 5.10 installs kernel drivers from 2010 (`WmBEnum.sys`, `WmFilter.sys` and others) that
Windows refuses to load while Memory Integrity is on. This project repackages LGS 5.10 without those drivers and
replaces the parts the Driving Force GT needs with ordinary programs, so Memory Integrity can stay on.

Unofficial, and not affiliated with Logitech. Logitech's software is not in this repository: you build the installer
yourself from [`lgs510_x64.exe`](https://support.logi.com/hc/en-gb/articles/360024699474--Downloads-Driving-Force-GT),
which you can download from Logitech.

## What works

- Force feedback, using Logitech's own DLLs, in 64-bit and 32-bit programs
- Native mode, and 40 to 900 degrees of rotation
- Logitech Profiler, including the rotation and force settings under **Options > Global Device Settings**

Tested on one Windows 11 PC with one Driving Force GT.

## What doesn't

- Keyboard and mouse commands assigned to wheel buttons
- "Report Combined Pedals"
- Logitech's old updater, which is left out
- Other wheels: only the Driving Force GT is set up

## Build

You need 64-bit Windows, [7-Zip](https://www.7-zip.org/) and Logitech's
[`lgs510_x64.exe`](https://support.logi.com/hc/en-gb/articles/360024699474--Downloads-Driving-Force-GT)
with this SHA-256 (the script checks it):

```
e07a278eab65df9fa50b3c454627c7169beb41824015839d2a0368caf284ca76
```

Put it in a folder named `original` next to `build.ps1`, then run this. The C# compiler that comes with Windows is used.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The result is `build\LGS510.msi`. Each build gets a new product ID, so uninstall an earlier build before you open a new one.

## Install

1. If the original LGS 5.10 was installed before, uninstall it. Its blocked drivers can stay behind; list them with
   `powershell -ExecutionPolicy Bypass -File .\Remove-BlockedDrivers.ps1 -DryRun`, then run the same command without
   `-DryRun` as administrator to remove them. It saves a copy in `removed-drivers` first.
2. Open `build\LGS510.msi`. It is unsigned, so Windows shows "Unknown publisher".
3. Plug in the wheel. To change the rotation, open **Logitech Gaming Software** from the Start menu and go to
   **Options > Global Device Settings**.

Don't run `lgs510_x64.exe` itself; it would try to install the blocked drivers.

## How it works

| File | Purpose |
| --- | --- |
| `helper-source/DfgtHelper.cs` | Runs at sign-in. Switches the wheel to native mode and applies the rotation, using plain USB HID reports. Logs to `%LOCALAPPDATA%\DfgtHelper\DfgtHelper.log`. |
| `helper-source/DfgtProfilerBridge.cs` | Sits in front of Logitech's `W2kDAPI.dll`, tells the Profiler which wheel is attached and passes rotation changes to the helper. |
| `helper-source/dfgt-ffb.json` | The wheel's force feedback registration, taken from Logitech's `wmjoyhid.inf`. |
| `helper-source/build-msi.ps1` | Turns Logitech's `LGSInst.msi` into the driver-free one. Also corrects the pedal order, which Logitech's filter driver used to rearrange. |
| `build.ps1` | Unpacks Logitech's installer, compiles the helpers and runs `build-msi.ps1`. |
| `Remove-BlockedDrivers.ps1` | Removes the blocked drivers left by the original installer. |

## Licence

[MIT](LICENSE) for the code in this repository. It does not cover Logitech's software, including the files that end up
in the `LGS510.msi` you build.
