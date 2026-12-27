# Battery Charge Limiter for the MECHREVO Wujie 14 Max

[简体中文](README.md) · **English** · [Download v2.0.0 for Windows x64](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/download/v2.0.0/Dove4Daily-v2.0.0-win-x64.zip) · [Release notes](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/tag/v2.0.0)

Dove4Daily lets you cap charging at 80% while your laptop is plugged in. You can set the limit once or have Windows check it when you sign in or connect the charger. The live power graph shows when the battery stops charging.

> **Check your hardware first.** This unofficial utility changes charging thresholds in firmware. It has been tested on one laptop with the LCD panel and Rev02 BIOS. Disabling the scheduled task leaves the current thresholds in place.

## Check compatibility

Open PowerShell and run these read-only commands to identify your board, BIOS and embedded controller (EC).

```powershell
Get-CimInstance Win32_BaseBoard | Select-Object Product
Get-CimInstance Win32_BIOS | Select-Object SMBIOSBIOSVersion, EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion
```

| Component | Tested configuration |
| --- | --- |
| Motherboard | `WUJIE Series-Dove4-MRLNL` |
| BIOS | `WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02` |
| EC | 1.08 (major 1, minor 8) |
| Software | 64-bit Windows with .NET Framework 4.8 and administrator access |

If any hardware value differs, stop here. The OLED model and the Wujie 14 SE use different configurations. The app also [checks the ACPI table and WMI interface](Firmware.cs) before accessing the thresholds. Keep those checks in place and use only one charge limiter at a time.

## Set an 80% limit

Download `Dove4Daily-v2.0.0-win-x64.zip` and extract it. The executable is unsigned. To verify it, run `Get-FileHash .\Dove4Daily.exe` in the extracted folder and compare the SHA-256 value with the one below.

```text
D1BBEB929A03A638680E4EAA18F181204FD07DA503FB84988A0773978106CF72
```

Open `Dove4Daily.exe`. The interface is in Chinese. The labels below match the buttons in the app.

1. **Read the thresholds** — Select **读取阈值** and approve the Windows prompt. This checks the lower and upper thresholds once. The test laptop initially reported `0 / 0`. If you see an error or an unfamiliar pair, stop before making changes.
2. **Choose how to apply the limit.** For a one-time change, plug in and select **设置 80%** (Set to 80%). For automatic checks, select **只读演练** (Read-only trial) first. This installs a scheduled task that reads the thresholds without writing them. Connect the charger and open **查看记录** (View log) to check for a new entry. Once the check succeeds, select **自动 80%** (Automatic 80% limit) and confirm.
3. **Check the result** — Select **读取阈值** again. After the change, expect `79 / 80`. If the battery is already above 80%, the app will not force it to discharge.

| Current reading | What automatic mode does on AC power |
| --- | --- |
| `0 / 0` | Checks the readings for consistency, requests 80% once, then reads the result twice. |
| `79 / 80` | Keeps the existing 80% limit. |
| `99 / 100` | Preserves the manual 100% setting. To return to 80%, use **设置 80%** while plugged in. |

If a write cannot be verified, save the log, read the thresholds again and avoid repeated writes. Contact the manufacturer if the readings remain inconsistent.

## How to tell when charging stops

With the app open, start charging below 80%. Look for the battery to reach 80% and stay at **0 W for at least two minutes** while still plugged in. Windows may continue to say “Charging.” A single zero reading is inconclusive.

The graph shows power flowing into or out of the battery. It cannot tell you how much power the laptop draws from the wall. The app samples about every 20 seconds and plots up to 30 minutes. **导出记录** (Export readings) saves up to 24 hours from the current session. In the CSV, positive milliwatts mean charging and negative values mean discharging.

**Test result.** The test laptop charged from 77% to 80%. All 27 readings over the next 138 seconds showed 80% and 0 W on AC power. After a restart, the sign-in task found `79 / 80` and skipped the write. Repeated cold starts have yet to be tested.

## Turn off automation or charge to 100%

**关闭** (Turn off automation) removes the task, its executable and its logs. Copy any logs you need first. Closing the window only stops monitoring. Neither action resets the firmware.

- **Try to restore the initial state.** Disable automation, save your work, unplug the charger and shut down fully. Power on and select **读取阈值** before reconnecting. This restored `0 / 0` once on the test laptop. A restart retained `79 / 80`.
- **Manual 100% is experimental.** With automation off and `79 / 80` confirmed, plug in and select **设置 100%**. The expected reading is `99 / 100`. Neither the write nor a full charge has been verified on hardware. Never send zero to the firmware setter. It may produce `255 / 0`.
- **Before upgrading**, use the current version to turn off automation. The app checks the installed agent against the copy embedded in the executable.

## Scheduled checks

[Windows Task Scheduler](Setup.cs) runs `Dove4Charge-Rev02` with elevated privileges under your account. It runs once when enabled, about 20 seconds after sign-in and about 6 seconds after Windows records an AC connection. The [agent](Agent.cs) exits after each check. The app can stay closed. Checks depend on your Windows session and power events.

The agent, its configuration and the last 100 log entries are stored in `%ProgramFiles%\Dove4Charge`. To [report a problem](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/issues), include your board, BIOS, EC version and threshold readings. Remove personal details from logs before sharing them.

## Build and test

Run `.\build.ps1` in Windows PowerShell from a separate source checkout. The script uses the .NET Framework x64 compiler and builds `Dove4Daily.exe`, the embedded `Dove4Agent.exe` and `Check.exe`. Local builds can have different hashes.

The tests cover 27 simulated firmware transactions, charging observations and reminders. The final check reads the actual battery level and AC status. If Windows cannot supply either value, the script reports a failure even if the simulations pass. The tests do not write charging thresholds.

## Related work

[Dove4 OLED Rev05 ACPI analysis](https://github.com/YChen0317/Mechrevo-Control/blob/main/docs/research/dove4-aml-controls.md) · [Wujie 14 SE interface notes](https://github.com/OutlinedArc217/MechrevoWUJIE14SEChargeControl/blob/main/FORENSICS.md) · [mechrevo-wmi](https://github.com/maning00/mechrevo-wmi) · [Windows event triggers](https://learn.microsoft.com/en-us/windows/win32/taskschd/eventtrigger)
