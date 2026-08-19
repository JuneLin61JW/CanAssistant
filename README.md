# CAN 调试助手

Windows 下的 CAN 总线调试工具。上层提供统一的收发、命令库与自动应答；底层通过适配器对接各厂商 USB-CAN 库。

## 适配状态

| 厂商 / 型号 | 状态 | 说明 |
|-------------|------|------|
| 珠海创芯科技 USBCAN-2A / 2C / CANalyst-II | **已适配** | `ControlCAN.dll`，设备类型 `VCI_USBCAN2 = 4` |
| 其他厂商 | 规划中 | 通过新增后端适配接入，见 [开发说明](docs/开发说明.md#扩展新厂商) |

当前发行与调试均按创芯科技 x64 库构建；接入新厂商后，文档与运行依赖会再补充。

## 功能

- 枚举、打开、复位设备，支持多通道（创芯为 CAN1 / CAN2）
- 收发标准帧 / 扩展帧 / 远程帧，支持周期发送
- 保存常用命令、按 ID 或数据前缀自动应答
- 帧日志筛选、暂停、导出 CSV / TXT
- 配置保存在 `%APPDATA%\CanAssistant\config.json`

## 环境（当前：创芯科技）

- Windows 10/11 x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- 创芯科技 USBCAN 驱动
- `x64(64bit)/ControlCAN.dll`（构建时复制到输出目录）

必须使用 **x64** 运行，32 位进程无法加载随仓库提供的 64 位 DLL。其他厂商的位数与驱动要求以各自适配说明为准。

## 构建与运行

```powershell
dotnet build CanAssistant.sln -c Debug -p:Platform=x64
dotnet run --project CanAssistant\CanAssistant.csproj -c Debug -p:Platform=x64
```

Visual Studio 打开 `CanAssistant.sln` 后，将平台选为 **x64** 再调试。Cursor / VS Code 可使用 `.vscode/launch.json` 中的 `CanAssistant` 配置。

## 快速使用

1. 插入已适配的 USB-CAN 适配器并安装对应驱动（当前为创芯科技）
2. 点击 **刷新**，选择设备、通道、波特率与工作模式
3. 打开设备后即可收发。多节点通信请使用 **正常发送**
4. **只听模式**仅接收，不影响总线；**自发自收**用于单机环回

ID 使用十六进制（如 `123`、`0x18FF50E5`）。标准帧 `0~7FF`，扩展帧 `0~1FFFFFFF`。数据为 HEX，空格分隔或连续均可，最多 8 字节。

更完整的操作说明见 [docs/使用说明.md](docs/使用说明.md)。

## 仓库结构

```
CanAssistant.sln
CanAssistant/              WPF 应用源码
x64(64bit)/                创芯科技 x64 二次开发库（当前后端）
docs/                      使用说明、开发说明、厂商说明书
```

| 路径 | 说明 |
|------|------|
| `CanAssistant/Native/ControlCanNative.cs` | 创芯 ControlCAN.dll P/Invoke（当前唯一后端） |
| `CanAssistant/Services/CanBusService.cs` | 打开 / 收发 / 关闭（目前直接调用创芯接口） |
| `CanAssistant/DeviceProbe.cs` | 独立进程枚举设备，避免无设备时 DLL 原生崩溃 |
| `CanAssistant/ViewModels/MainViewModel.cs` | 界面逻辑、命令库、自动应答（与厂商无关） |

## 文档

| 文档 | 内容 |
|------|------|
| [docs/使用说明.md](docs/使用说明.md) | 界面操作、帧格式、配置文件、已支持设备 |
| [docs/开发说明.md](docs/开发说明.md) | 架构、创芯后端细节、扩展新厂商指引 |
| [docs/ControlCAN二次开发说明书.pdf](docs/ControlCAN二次开发说明书.pdf) | 创芯科技接口函数库说明书（V2.10） |
