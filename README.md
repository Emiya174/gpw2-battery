# GPW2 电量检测

一款给罗技 G PRO X SUPERLIGHT（GPW2）用的 Windows 鼠标电量检测小工具。  
直接通过 LIGHTSPEED 接收器走 **HID++ 2.0** 协议向鼠标固件查询，不依赖 Logitech G HUB。

> **重要：** 如果从带低完整性（Low Integrity）标签的文件夹运行（例如本机的 `D:\deepseekproject`），Windows 会拒绝该进程注册托盘图标。请先把 `GPW2Battery.exe` 复制到桌面或 `%LOCALAPPDATA%\GPW2Battery` 等普通文件夹再运行；此时图标会正常出现在“显示隐藏的图标”里。

![界面截图](screenshot.png)

## 功能

- 主界面大字显示 **当前电量 %**、充放电状态、设备名称、读取协议和上次刷新时间
- 每 5 秒自动刷新（可取消勾选），也可以点“立即刷新”
- 主界面新增 **能耗曲线**：电量 % 随时间变化，点击右上角胶囊按钮切换 近 1 小时 / 近 6 小时 / 近 24 小时 / 全部时段
- 成功的采样自动保存到本地，重启程序后曲线仍然保留
- 最小化后驻留系统托盘（双击托盘图标恢复窗口；右键菜单：显示主窗口 / 立即刷新 / 退出）；关闭窗口即退出
- 电量 ≤ 15% 且未在充电时弹出一次托盘气泡提醒
- 附带命令行版 `gpw2-battery-cli.exe`，支持 `--json` / `--watch`

## 直接使用

1. 把 LIGHTSPEED USB 接收器插到电脑上，确认鼠标已开机并连接。
2. 双击 `GPW2Battery.exe`。
3. 如果提示“接收器已连接，但鼠标没有响应（可能已休眠，请移动鼠标后重试）”，轻轻移动一下鼠标再点“立即刷新”。

无需安装、无需管理员权限、无需 G HUB；只依赖 Windows 自带的 .NET Framework 4.x，适用于 Windows 10 / 11。

实测设备：Logitech LIGHTSPEED Receiver（VID `046D` / PID `C547`）→ `PRO X Wireless`，HID++ 2.0 Unified Battery (0x1004)。  
当前机器实测读数：**21% · 放电中**。

## 能耗曲线

- 每成功读取一次就记一个采样点（随 5 秒自动刷新增长），图表右端圆点表示最新值。
- 历史存在 `%LOCALAPPDATA%\GPW2Battery\history.csv`；该目录不可写时会自动改存程序目录的 `data\history.csv`。
- 最多保留 20000 个采样点（约 27 小时）和最近 30 天的数据。
- 默认显示“全部时段”；点击右上角的胶囊按钮可在 近 1 小时 / 近 6 小时 / 近 24 小时 / 全部时段 之间切换。

## 命令行版

```
gpw2-battery-cli.exe                   # 人性化文本输出
gpw2-battery-cli.exe --json            # 单行 JSON，方便脚本
gpw2-battery-cli.exe --watch --interval 5 --count 10
gpw2-battery-cli.exe --trace           # 打印 HID++ 收发日志，排查问题
gpw2-battery-cli.exe --help
```

`--json` 示例：

```json
{"ok":true,"percent":21,"status":"discharging","statusText":"放电中","charging":false,"device":"PRO X Wireless","protocol":"HID++ 2.0 Unified Battery (0x1004)","time":"2026-12-19T13:04:55+08:00","message":""}
```

退出码：读取成功 0，失败 1（`--watch` 正常结束返回 0）。

## 从源码构建（GitHub Actions）

推送到 `main`、提交 Pull Request 或在 Actions 页手动运行 workflow 时，`.github\workflows\build.yml` 会在 GitHub 托管的 `windows-latest` 上自动执行 `build.ps1`，并把两个 exe 上传为 Actions artifact（`gpw2-battery-windows`）。本项目只在 GitHub Actions 上编译，不在本地编译。

脚本使用系统自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5）编译 `src\*.cs` 生成：

| 文件 | 说明 |
| --- | --- |
| `GPW2Battery.exe` | WinForms 图形界面（`GPW2Battery.Program`） |
| `gpw2-battery-cli.exe` | 命令行版（`GPW2Battery.CliProgram`） |

## 文件说明

| 路径 | 说明 |
| --- | --- |
| `src\HidNative.cs` | Win32 P/Invoke：SetupAPI、HID、`CreateFileW`、OVERLAPPED 读写/事件 |
| `src\HidDiscovery.cs` | 枚举 HID 接口，筛出罗技 HID++ 长报告集合（usage page 0xFF00 / usage 0x0002） |
| `src\HidppConnection.cs` | HID++ 2.0 传输层：20 字节 report 0x11，请求/响应匹配，超时、错误帧处理 |
| `src\BatteryService.cs` | 高层读数：找接收器 → 找设备索引 → Unified Battery 0x1004 → 设备名；旧版 0x1000 兜底 |
| `src\Program.cs` | WinForms 主界面、能耗曲线控件、托盘、定时刷新 |
| `src\BatteryHistory.cs` | 能耗曲线的本地采样记录（CSV 持久化、追加、裁剪） |
| `src\CliProgram.cs` | 命令行前端 |
| `.github\workflows\build.yml` | GitHub Actions：windows-latest 自动编译并上传 artifact |
| `build.ps1` | GitHub Actions 调用的编译脚本（生成两个 exe） |
| `tools\make_icon.py` | 生成 app.ico / assets\app-256.png（开发用） |
| `tools\screenshot_window.py` | PrintWindow 截取窗口（开发用） |
| `probe_*.py` | 最初的 HID++ 协议探测脚本（开发用，保留作参考） |

## 实现原理

1. SetupAPI 的 HID 接口类 GUID 枚举设备，按 `VID_046D`、`UsagePage=0xFF00`、`Usage=0x0002`、`OutputReportByteLength≥20` 筛出接收器的 **HID++ 长报告集合**。
2. HID++ 2.0 报告格式（report id `0x11`，20 字节）：

   ```
   [0]=0x11  [1]=deviceIndex  [2]=featureIndex  [3]=(function<<4)|0x0B  [4..19]=参数
   ```

   响应原样带回 featureIndex / function|swId；`[2]=0xFF` 是 HID++ 错误帧。
3. 用 Root feature（featureIndex 0）的 `getFeatureID(0x0001)` 在 slot 1..6（及 0xFF）里找设备索引，实测为 **1**。
4. 根 feature 查询 `0x1004`（Unified Battery，版本 3）的 featureIndex = **6**。调它的 function 1 `getStatus`，返回：

   ```
   11 01 06 1B 15 02 00 ...   → percent=0x15=21%, level=2, status=0（放电中）
   ```

   `percent==0` 时按 level 粗略估算（8→90、4→50、2→20、1→5，其他 0）。  
   status：0 放电中、1 充电中、2 即将充满、3 已充满、4 慢速充电、5 电池异常、6 温度异常。
5. 用 feature `0x0005`（Device Name）读名字：fn0 返回长度 14，fn1 分页取 14 字节 → **PRO X Wireless**。
6. 若没有 0x1004，则回退旧版 `0x1000` Battery Status（function 0）。
7. 全部 I/O 用 `FILE_FLAG_OVERLAPPED` + 手动重置事件 + `WaitForSingleObject`：同步的 `WriteFile` 在 HID 上可能阻塞数秒到几十秒，OVERLAPPED 方式一次读数约 160 ms。

## 常见问题

- **未找到 Logitech HID++ 设备**：确认 LIGHTSPEED 接收器已插在 USB 口上（不是蓝牙连接），重新插拔后再试。
- **接收器已连接，但鼠标没有响应**：鼠标休眠了，移动鼠标、点击一下，再刷新。
- 需要系统有 .NET Framework 4.x（Windows 10/11 默认自带）。工具只在无线 LIGHTSPEED 接收器上测试过。
- 出现其他错误时可以用 `gpw2-battery-cli.exe --trace` 看 HID++ 收发日志。
