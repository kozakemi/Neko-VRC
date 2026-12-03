# v2.0.3 功能等价恢复版

本分支恢复对象是上游 v2.0.3 发布安装包，而非仍标记 2.0.1 的公开源码快照。上游 EXE 对应的提交 `0eee698dc90365a0f7350947c79f92e6252fd573` 未能从公开仓库取得。

安装包 SHA256：`0a528b285dd2eda9c532dcb39ffb8cc8dff33392450780cc6d3b669254c61b70`。

这是功能等价恢复工程，不能证明与作者原始源码或二进制逐字节一致。Python 业务源码从发行版字节码恢复并修正控制流；WinUI C# 从发行程序集恢复；14 个 XAML 从 XBF 恢复并用随仓库提供的 MIT 许可 XbfKit 编译。SteamVR launch-only 驱动以 C++ 重新实现，SDK 头文件保留 Valve 许可证。应用构建不引用原版应用 DLL、EXE 或 pyc。

## Windows 构建

需要 Python 3.10、.NET 10 SDK、Visual Studio C++ 工具链与 Windows SDK。

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements-build.txt
./build-recovered.ps1
./build-recovered-installer.ps1 -SkipAppBuild -ISCC path/to/ISCC.exe
```

恢复前端项目为 `desktop/NekoVRC.Recovered/Neko-VRC.csproj`，后端由 `neko_recovered.spec` 从当前 Python 源码构建。兼容入口 `build-winui.ps1` 与 `build-installer.ps1` 也转到恢复构建流程，避免意外构建旧 2.0.1 前端。旧脚本和 spec 的原文保存在 `doc/legacy-build/`，旧前端项目仍保留供对照。

工作流 `.github/workflows/windows.yml` 执行恢复回归、原生驱动编译、XAML 连接标识校验、应用启动/关闭测试及安装包验证；失败时保留诊断。

## 验证边界

`recovery-evidence/*outcomes.json` 保存同一批旧测试在原版字节码与恢复源码上的结果，用于区分旧测试预期差异与新增回归。旧版整套测试并非全部适用于 v2.0.3，不能将其失败静默视为通过。恢复专用测试覆盖强度下调、有效上限、过期输出、协议反馈关联、诊断日志与后台任务持续运行。另以原版字节码生成的确定性摘要核对 300 次输出规划和 600 次运动/增量调节采样；摘要不依赖原版二进制即可在 CI 验证。Windows 工作流和实机验证结果应分别记录，模拟测试不能证明设备实机行为。

资源索引构建按 [Microsoft PRI indexer 文档](https://learn.microsoft.com/en-us/windows/uwp/app-resources/makepri-exe-format-specific-indexers#pri) 合并所选 NuGet 依赖的 PRI，避免将相同依赖的嵌入资源与松散文件重复收录。

Chatbox 另有 2048 组原版字节码输出对照，覆盖显示开关、多设备、空闲/禁用通道、波形名、面板网格和长度限制；OSC 刷新、断连清空、发送失败重试序列也与原版对照。结果见 `recovery-evidence/chatbox-parity.json`，CI 持续核验输出摘要。此前 `2bf85f6` 产物存在通道文本被跳过的问题，不应作为 Chatbox 一致性依据。

全面发行版对照与本轮控制流遗漏修复见 [恢复排查记录](release-recovery-audit.md)，包含模块清单、行为摘要和验证边界。

剩余 64 个差异对象的逐项结论与本轮修复见 [代码对象复核](code-object-review-64.md)，包含等价、授权差异、子对象传播和已修复项。
