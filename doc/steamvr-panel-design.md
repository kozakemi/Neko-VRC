# SteamVR 仪表盘面板

2026-11-20：设备聚焦方案已接入 WinUI 前端，通过 Valve OpenVR 创建仪表盘覆盖层。之前的 HTML 文件仍是示例预览，不是运行时界面。

## 开启与操作

安装时可在“SteamVR 启动支持”页面选择目录并启用跟随启动，也可稍后在基本设置中开启“跟随 SteamVR 启动”，不必先启动 SteamVR。同一个开关控制启动辅助驱动的本地配置及仪表盘面板；保存失败时不会显示为已开启。SteamVR 运行后打开仪表盘，选择 Neko-VRC 入口。不会强制打开仪表盘或自行启动 SteamVR。

默认深色，与桌面主题分开。郊狼／负鼠切换后分别显示连接状态、A/B 计算强度整数、触发来源及上限。可使用控制器射线拖动上限、点击加减、开关通道、切换 Chatbox 及全局暂停／恢复。显示的是计算强度，不是测得的物理输出。没有连接、暂停、通道关闭或后台数据超过 2.5 秒未更新时显示零；过期时禁止配置写入和恢复，暂停始终可用。

每种设备各有一个 **A/B 同步** 开关：开启后把 A 的完整配置持续同步给 B，包含部位、波形、触发来源、映射曲线、动态响应及随机／自增设置。B 不可单独编辑。同步只复制配置，运行时计时和主机反馈仍独立；郊狼与负鼠互不影响。关闭同步后保留 B 最后配置并恢复独立编辑。

桌面和仪表盘复用同一个 MainViewModel、配置校验、即时保存及同步逻辑。进入托盘后轮询和面板继续工作；彻底退出时先隐藏窗口并暂停输出，再清理覆盖层和后台。波形库、配对和高级曲线编辑仍在桌面操作。

## 实现

- `desktop/NekoVRC.WinUI/SteamVR/`：不可变状态快照、统一渲染／命中坐标、输入处理和独立 OpenVR 工作线程。
- `ViewModels/SteamVRPanel.cs`：与桌面模型之间的状态投影和操作，不新增通信端口。
- `MainWindow.SteamVR.cs`：有界合并待处理操作，避免滑动堆积；暂停直接走已有停止事件，绕过主 IPC 队列。
- `OpenVRDashboardBackend`：所有面板 OpenVR 调用在单一工作线程中完成；SteamVR 关闭、重开、选项关闭与程序退出均清理自己拥有的句柄。
- `native/steamvr-launcher/`：原生 x64 启动辅助驱动，仅实现标准 provider 接口。首次 RunFrame 读取当前用户的 UTF-16 `launch.ini`，通过显式应用路径和工作目录调用 `CreateProcessW`；已有实例不重复启动，不创建追踪设备，不阻止待机。
- `srv/steamvr_launcher.py`：通过官方 `vrpathreg adddriver/removedriver` 离线登记外部驱动、发布开关配置、迁移本软件旧自启动标记及限定范围清理。Python 不初始化 OpenVR；驱动不依赖前端或 Python 常驻监听。
- 安装包包含目录检测／选择和启动选项；升级使用按 DLL 内容哈希区分的目录，登记新版后仅移除记录中本软件的旧路径，失败的清理保留票据以便重试。旧 DLL 不被强制卸载。卸载先停用自己对应的启动配置并移除自己的登记，不删除用户数据。
- 1280×880 RGBA 表面，最多每秒上传 10 帧；隐藏面板或画面未变化时不重复上传，注册时提供首帧。射线输入遵循 OpenVR 左下角原点，统一转换为绘制坐标。
- 2026-11-22：动态面板改为持久 D3D11 纹理，经 `SetOverlayTexture` 提交，停止每次刷新调用 `SetOverlayRaw` 的异步原始图像加载路径。按 SteamVR 的适配器 LUID 选择同一 GPU，无 LUID 时使用其 DXGI 索引；找不到目标不擅自选择另一显卡。每个覆盖层会话只创建一次纹理，更新前后提交 GPU 命令，逐帧不清空或释放纹理。关闭时先解除覆盖层引用，再释放自有 D3D11 资源。
- `D3D11OverlayTexture` 直接调用 Windows D3D11/DXGI ABI，无新增 NuGet 依赖。CPU 图像、D3D11 上传、OpenVR 提交和销毁仍在同一工作线程，设备丢失沿用有退避的重建路径。
- Valve OpenVR v2.12.14 官方 C# 绑定及匹配 x64 DLL。来源及 SHA-256 见 `assets/openvr/provenance.json`，完整 BSD-3-Clause 许可随产物复制到 `licenses/OpenVR.txt`。

官方接口参考：[OpenVR 头文件](https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr.h)、[C# 绑定](https://github.com/ValveSoftware/openvr/blob/v2.12.14/headers/openvr_api.cs)。

闪烁排查对照：[Valve 纹理接口](https://github.com/ValveSoftware/openvr/wiki/IVROverlay::SetOverlayTexture)、[Microsoft UpdateSubresource](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-updatesubresource)、[Flush](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-flush)。反复原始图像加载是当前代码中的嫌疑路径，不能在没有头显复测时宣称已确认其为唯一原因。

本次核对 Cymple 公开 HEAD `41362729fb5cc488c4fc0f41b6fd09057045203a`：仓库及已提取安装文件中有叠加相关二进制，但未找到对应前端叠加渲染源码。本实现独立依据 Valve/Microsoft 接口编写，没有移植 Cymple 二进制。

## 验证

- WinUI 发布编译。
- `tests/SteamVRPanel.Checks`：原生 DLL 加载及导出、渲染图、GL 坐标换算、拖动限值、按设备同步操作及 B 锁定、过期状态与暂停、启停／退出／重注册／失败重试、隐藏和相同画面的上传抑制。使用模拟运行时，不连接硬件。
- D3D11 实际验证：WARP 与可用硬件适配器上反复上传/独立 staging 回读，检查 RGBA/透明度、行跨度、稳定句柄、CPU 缓冲可重用、LUID 选择、线程所有权及重复销毁。此项使用真实 Windows 图形接口，但不初始化 OpenVR、不驱动头显或刺激设备。
- WinUI 隔离完整窗口测试：四通道状态、桌面／面板共同编辑、完整 A/B 同步、持久化、设备隔离及 SteamVR 开关保存失败回滚。
- 464 项 Python 后端回归测试，包括离线开关、损坏驱动、保存失败回滚、换目录升级、旧路径清理重试、其他安装保护及旧标记迁移。
- MSVC 构建、原生隔离检查及真实的被动子进程启动，覆盖中文路径、命令行与工作目录。
- 使用独立 AppId、独立配置目录和被动 vrpathreg 的真实安装／升级／卸载回归；本机 OpenVR 配置未改动。

本机没有运行中的 SteamVR，尚未验证真实头显的清晰度、控制器射线、仪表盘首次注册、运行时重启及实际设备联动。模拟和窗口验证不能替代这些实测。

单独运行面板检查：

```powershell
.\.tools\dotnet\dotnet.exe run --project tests/SteamVRPanel.Checks -c Release -r win-x64 --self-contained true -- .validation/steamvr-panel-checks
```
