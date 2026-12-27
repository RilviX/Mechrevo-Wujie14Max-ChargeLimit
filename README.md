# 机械革命无界 14 Max 充电上限配置软件

**简体中文** · [English guide](README.en.md) · [下载 Windows x64 版](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/download/v2.0.0/Dove4Daily-v2.0.0-win-x64.zip) · [v2.0.0 发布说明](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/tag/v2.0.0)

无界电池管家（Dove4Daily）可以把充电上限设为 **80%**。你可以只设置一次，也可以让 Windows 在登录和接通电源时自动检查。想确认是否真的停充，可以直接看电池功率曲线。

> **请先核对机型。** 这是非官方工具，会修改固件中的充电阈值。目前仅在一台 LCD Rev02 机器上验证。关闭自动任务后，已经写入的阈值仍会保留。

## 我的电脑能用吗？

在 PowerShell 里运行以下只读命令，核对主板、BIOS 和嵌入式控制器（EC）版本。

```powershell
Get-CimInstance Win32_BaseBoard | Select-Object Product
Get-CimInstance Win32_BIOS | Select-Object SMBIOSBIOSVersion, EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion
```

| 项目 | 实测配置 |
| --- | --- |
| 主板 | `WUJIE Series-Dove4-MRLNL` |
| BIOS | `WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02` |
| EC | 1.08（主版本 1，次版本 8） |
| 系统环境 | 64 位 Windows、.NET Framework 4.8、管理员权限 |

硬件信息有一项不符就请停止。OLED 版和无界 14 SE 不在适用范围内。程序还会[校验 ACPI 表和 WMI 接口](Firmware.cs)。请保留这些检查，避免同时运行其他限充工具。

## 第一次使用

下载并解压 `Dove4Daily-v2.0.0-win-x64.zip`。主程序未经数字签名。可在解压目录中运行 `Get-FileHash .\Dove4Daily.exe`，与下面的 SHA-256 校验值核对。

```text
D1BBEB929A03A638680E4EAA18F181204FD07DA503FB84988A0773978106CF72
```

打开 `Dove4Daily.exe`，按下面的顺序操作。

1. **先读一次。** 点「读取阈值」，确认管理员权限。程序会显示下限和上限，测试机的初始值为 `0 / 0`。遇到报错或未知组合时，请停止设置。
2. **选择限充方式。** 只想设置一次，插电后点「设置 80%」。想长期使用，先点「只读演练」。这会安装计划任务，只读取和记录阈值。接通电源后点「查看记录」，确认检查成功，再点「自动 80%」并确认。
3. **检查结果。** 再点「读取阈值」，预期看到 `79 / 80`。如果电量已高于 80%，程序不会强制放电。

| 当前下限 / 上限 | 开启自动模式并插电后 |
| --- | --- |
| `0 / 0` | 确认读数稳定后尝试设置一次 80%，再读取两次核对结果。 |
| `79 / 80` | 已限充到 80%，跳过写入。 |
| `99 / 100` | 保留手动充满设置。想恢复限充，插电后点「设置 80%」。 |

如果程序无法确认写入结果，请先保存记录并重新读取阈值，避免反复写入。读数持续异常时，请联系厂商售后。

## 怎么判断是否停充？

打开程序，从低于 80% 的电量开始充电。到达 80% 后，保持插电，观察电池功率能否**连续两分钟保持在 0 W**。这时 Windows 仍可能显示“正在充电”。单次看到 0 W 还不足以判断已经停充。

曲线显示电池充放电功率，无法据此推算整机插电时的功耗。程序约每 20 秒采样一次，图表最多显示近 30 分钟。点「导出记录」可保存本次运行最近 24 小时的采样。CSV 以毫瓦为单位，正值表示充电，负值表示放电。

**实测结果**　测试机从 77% 充到 80%，随后约 138 秒内的 27 次采样均为插电、80%、0 W。重启后的登录任务读到 `79 / 80`，跳过了写入。尚未验证连续多次冷启动后的表现。

## 关闭自动限充、充满和升级

点「关闭」并确认，会移除计划任务、后台组件和任务日志。请先复制需要保留的记录。直接退出窗口只会停止采样。两种操作都会保留当前硬件阈值。

- **尝试恢复初始状态。** 先关闭自动限充，保存工作，拔下电源，完整关机后再开机。接电前点「读取阈值」。测试机曾用这个方法恢复到 `0 / 0` 一次，普通重启则保留了 `79 / 80`。
- **手动设置 100% 仍是实验功能。** 关闭自动限充，确认当前为 `79 / 80`，插电后点「设置 100%」。预期读回 `99 / 100`，尚未实机验证写入和充满。请勿向固件设置接口写入 0，可能得到 `255 / 0`。
- **准备升级时**，先用当前版本关闭自动任务。程序会核对已安装组件与主程序内嵌组件的哈希值。

## 自动任务何时运行？

[计划任务](Setup.cs) `Dove4Charge-Rev02` 以当前账号的管理员权限运行。启用时、登录约 20 秒后、Windows 记录接电事件约 6 秒后各执行一次。[后台组件](Agent.cs) 检查完就退出，主窗口无需常驻。自动检查依赖登录会话和系统电源事件。

程序把后台组件、配置及最近 100 条任务日志保存在 `%ProgramFiles%\Dove4Charge`。[反馈问题](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/issues)时，请附上主板型号、BIOS、EC 版本和阈值读数。公开日志前请删除个人信息。

## 构建和测试

在独立的源码目录中用 Windows PowerShell 运行 `.\build.ps1`。脚本使用 .NET Framework x64 编译器生成主程序 `Dove4Daily.exe`、内嵌组件 `Dove4Agent.exe` 和检查工具 `Check.exe`。自行构建的文件哈希可能与发布版不同。

测试涵盖 27 个模拟固件操作场景、充电观察和提醒逻辑。最后一步会读取实际电量和外接电源状态，任一读数缺失都会让脚本返回失败。测试过程不会写入充电阈值。

## 相关资料

[Dove4 OLED Rev05 固件分析](https://github.com/YChen0317/Mechrevo-Control/blob/main/docs/research/dove4-aml-controls.md) · [无界 14 SE 接口记录](https://github.com/OutlinedArc217/MechrevoWUJIE14SEChargeControl/blob/main/FORENSICS.md) · [mechrevo-wmi](https://github.com/maning00/mechrevo-wmi) · [Windows 事件触发器](https://learn.microsoft.com/en-us/windows/win32/taskschd/eventtrigger)
