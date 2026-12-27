# 机械革命无界 14 Max 充电上限配置软件 | MECHREVO Wujie 14 Max Charge Limit

Windows x64 · 无界电池管家 2.0 · 非官方实验项目

**仅在一台 Dove4-MRLNL LCD Rev02、EC 1.08 上验证。** 同名机型可能使用不同主板。请先核对版本，再使用只读功能。手动设置和自动限充会通过厂商 WMI 接口修改硬件充电阈值，关闭程序不会撤销写入。

[下载 Windows x64 版 / Releases](https://github.com/michael-ma09/Mechrevo-Wujie14Max-ChargeLimit/releases) · [固件检查代码](Firmware.cs) · [自动任务](Setup.cs)

## 兼容性

| 项目 | 目标版本 |
| --- | --- |
| 主板 | `WUJIE Series-Dove4-MRLNL` |
| BIOS | `WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02` |
| EC | 1.08 |
| 系统 | 64 位 Windows，.NET Framework 4.x，需管理员确认 |

程序还检查 ACPI DSDT 表及方法片段、WMI 方法签名和两次读数。请勿绕过检查或与其他限充程序同时使用。其他 BIOS、OLED 版本和无界 14 SE 不在本次验证范围内。

## 第一次使用

1. 在 Releases 的 Assets 下下载 `Dove4Daily-v2.0.0-win-x64.zip`，解压后运行 `Dove4Daily.exe`。程序未经数字签名。可用 PowerShell 的 `Get-FileHash .\Dove4Daily.exe` 核对 SHA-256。
2. 点「读取阈值」。测试机初始值为 0 / 0。遇到不支持或异常读数时停止操作。
3. 先选「只读演练」，插电后查看最近记录。确认正常后再选择「自动 80%」。启用时、登录约 20 秒后和接电事件约 6 秒后各检查一次。仅在插电且读数稳定为 0 / 0 时自动设置 79 / 80。已有 79 / 80 或 99 / 100 会保留。
4. 从低于 80% 开始观察，检查电量到达 80% 后充电功率是否持续为 0 W。高于上限时不会强制放电。Windows 的充电标志可能仍为真。

自动功能使用当前账号的高权限计划任务 `Dove4Charge-Rev02`。组件及最近 100 条执行记录位于 `%ProgramFiles%\Dove4Charge`。主程序无需常驻。后台任务依赖登录和系统接电事件，关机期间不会运行。界面可查看功率曲线和导出本次运行最近 24 小时的采样。

## 取消、充满和升级

- 点「关闭」并确认会移除自动任务、组件及其记录。**硬件阈值仍可能保留**。如需日志请先复制。
- 测试机曾在拔电完整关机后开机恢复到 0 / 0，仅成功验证一次。先保存工作并关闭自动功能，再尝试上述操作并读取阈值。普通重启曾保留 79 / 80。
- 从 79 / 80 也可在关闭自动功能后插电选择「设置 100%」。预计写成 99 / 100，**尚未实机验证写入及充满**。没有直接恢复 0 / 0 的按钮。不要向该接口写入 0，可能得到 255 / 0。
- 从 99 / 100 恢复限充时，插电点「设置 80%」，确认 79 / 80 后再启用自动功能。写入结果不明时请停止尝试，保留记录并联系厂商。
- 升级或更换自行编译的版本前，先用原版关闭自动任务。程序会核对组件哈希。

## 实测与构建

一台样机从 77% 充到 80%，随后约 138 秒内 27 次采样均为外接电源在线、80%、0 W。实际接电触发只读检查，启用自动模式后写入并两次读回 79 / 80。重启后登录任务识别已有设置并跳过写入。尚未验证反复冷启动后的自动恢复。

在独立源码目录中用 Windows PowerShell 运行 `.\build.ps1`。脚本使用系统 .NET Framework x64 编译器，生成主程序、内嵌的任务组件和检查工具，运行 27 个模拟事务、观察逻辑测试和一次只读电源采样。重新构建的二进制哈希可能不同。

发布版 Dove4Daily.exe SHA-256

```text
D1BBEB929A03A638680E4EAA18F181204FD07DA503FB84988A0773978106CF72
```

## English

Unofficial Windows x64 battery charge limiter for the MECHREVO Wujie 14 Max. Tested on one **Dove4-MRLNL LCD Rev02, EC 1.08** laptop only. The interface is in Chinese. Check the exact board and BIOS above. Start with 读取阈值 (read thresholds) and 只读演练 (read-only mode). 自动 80% enables a scheduled task that can change firmware thresholds on AC power. 关闭 removes the task and its logs but leaves hardware settings in place. A full shutdown on battery restored 0 / 0 once. Manual 100% charging is unverified. The executable is unsigned.

## 相关资料 / References

[Dove4 AML 研究](https://github.com/YChen0317/Mechrevo-Control/blob/main/docs/research/dove4-aml-controls.md) · [无界 14 SE 接口分析](https://github.com/OutlinedArc217/MechrevoWUJIE14SEChargeControl/blob/main/FORENSICS.md) · [mechrevo-wmi](https://github.com/maning00/mechrevo-wmi) · [Windows EventTrigger](https://learn.microsoft.com/en-us/windows/win32/taskschd/eventtrigger)
