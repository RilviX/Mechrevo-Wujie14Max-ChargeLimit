# 机械革命无界 14 Max 充电上限配置软件

[English](README.en.md) · [下载 v2.0.0 · Windows x64](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/download/v2.0.0/Dove4Daily-v2.0.0-win-x64.zip)

Dove4Daily 通过厂商 WMI 接口将充电上限设为 80%。支持登录和接电时自动检查，提供电池功率曲线和 CSV 导出。主程序无需常驻。

## 适配范围

仅在以下配置上实测。非官方工具，程序未签名。

| 主板 | BIOS | EC |
| --- | --- | --- |
| `WUJIE Series-Dove4-MRLNL` | `WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02` | 1.08 |

## 使用

解压后运行 `Dove4Daily.exe`。读取和设置阈值需要管理员权限。

- **单次限充**　插电后选择「设置 80%」，再点「读取阈值」确认 `79 / 80`。
- **自动限充**　先用「只读演练」验证接电触发，再启用「自动 80%」。计划任务仅在插电且阈值为 `0 / 0` 时写入，保留已有的 `79 / 80` 或 `99 / 100`。
- **停用**　「关闭」会移除计划任务和日志，保留硬件阈值。测试机拔电完整关机后曾恢复 `0 / 0` 一次，普通重启仍为 `79 / 80`。

手动「设置 100%」预计写入 `99 / 100`，尚未实测。读回异常时请勿重复写入。

## 构建

在独立源码目录中用 Windows PowerShell 运行 `.\build.ps1`。需要 .NET Framework 4.8。脚本会执行模拟测试并读取本机电池状态。
