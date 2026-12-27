# Battery Charge Limiter for the MECHREVO Wujie 14 Max

[简体中文](README.md) · [Download v2.0.0 for Windows x64](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/download/v2.0.0/Dove4Daily-v2.0.0-win-x64.zip)

Dove4Daily uses the laptop’s WMI interface to cap charging at 80%. It can check the limit at sign-in and when you plug in the charger, even with the app closed. The desktop app plots battery power and exports readings to CSV.

## Compatibility

This unofficial, unsigned utility has been tested on one laptop with the following configuration.

| Motherboard | BIOS | EC |
| --- | --- | --- |
| `WUJIE Series-Dove4-MRLNL` | `WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02` | 1.08 |

## Usage

Extract the ZIP and run `Dove4Daily.exe`. The interface is in Chinese. Reading or changing thresholds requires administrator privileges.

- **Set the limit once.** Plug in the charger, select **设置 80%**, then select **读取阈值** to verify `79 / 80`.
- **Enable automatic checks.** Use **只读演练** (read-only mode) to check that plugging in the charger triggers the task, then select **自动 80%**. The scheduled task applies the limit only on AC power when it reads `0 / 0`. It preserves both `79 / 80` and `99 / 100`.
- **Disable automation.** **关闭** removes the task and its logs but leaves the firmware settings in place. On the test laptop, a full shutdown on battery restored `0 / 0` once. A restart preserved `79 / 80`.

The manual **设置 100%** option is untested. The expected reading is `99 / 100`. If a write cannot be verified, avoid repeating it.

## Build

Run `.\build.ps1` in Windows PowerShell from a separate checkout with .NET Framework 4.8 installed. The script runs simulated tests and reads the laptop’s battery status.
