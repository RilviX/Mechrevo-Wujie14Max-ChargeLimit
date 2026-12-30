# MECHREVO Wujie 14 Max Charge Limiter

[简体中文](README.md) · [Download for Windows x64](https://github.com/RilviX/Mechrevo-Wujie14Max-ChargeLimit/releases/latest)

Tested only on Dove4-MRLNL LCD Rev02 (EC 1.08). Unofficial and unsigned.

Run `Dove4Daily.exe` and select **自动 80%**. Upgrading from 2.0? Select **关闭** in the old app first.

Checks run at sign-in, on AC connection, at sleep transitions and every 10 minutes. Only `0 / 0` changes to `79 / 80`, even on battery. Checks cannot run during hibernation.

**关闭** removes the task and logs but keeps firmware settings. Manual 100% mode is untested. Stop if verification fails.
