# 剩余 64 个代码对象逐项复核

基线：`e8e6a03` 的 `release-bytecode-audit.json`。64/64 已记录结论，无待核对项。每项证据关联 `tests/test_recovered_object_review.py` 的场景组、既有回归或明确的指令/跳转检查。

本轮修复 4 处行为遗漏：禁用插座接收、畸形 SPS 地址提前返回、IPC 校验失败保留请求 ID、动态响应极大整数的异常类型。另修复消息构造器及两个 SPS 数据类的注解，以及默认值初始化的 tuple 键。

16 组原版行为对照共有 1449 条顶层记录；IPC 组内另含 8 条请求及 EOF/超长输入。参考模块取自已核验的官方 EXE，相关依赖来自当前工程（模块隔离测试），不是原始 EXE 整进程测试。

| # | 代码对象 | 结论 | 原因与证据 |
| --- | --- | --- | --- |
| 1 | `shocking_vrchat.py::_world_response` | 等价控制流/有效配置域 | 条件表达式展开为两个 return，HTTP 200/503、JSON 与 no-store 相同。 证据：`web_and_repeat`。 |
| 2 | `shocking_vrchat.py::broadcast_repeated_wave` | 等价控制流/有效配置域 | 调用与循环相同，列表推导的失败分支经回跳指令或直接回到循环头。 证据：`web_and_repeat`。 |
| 3 | `shocking_vrchat.py::broadcast_repeated_wave.<listcomp>` | 等价控制流/有效配置域 | 三重过滤的短路目标不同，但最终回到同一 FOR_ITER，非匹配 handler 均跳过。 证据：`web_and_repeat`。 |
| 4 | `shocking_vrchat.py::DeviceRuntime` | 子对象差异传播 | 类体自身构造指令无差异；递归指纹受 _run_services 与列表推导影响。 证据：`service_lifecycle; existing RuntimeTests`。 |
| 5 | `shocking_vrchat.py::DeviceRuntime._run_services` | 等价控制流/有效配置域 | 独立 task 变量改为列表统一 cancel/gather；正常退出、端口回退及五类失败后的资源状态对照相同。 证据：`service_lifecycle; existing RuntimeTests`。 |
| 6 | `shocking_vrchat.py::main` | 既有授权差异 | 保留已授权的恢复版启动路径，避免启动旧版 Debug 前端；这是明确功能适配。 证据：`ValidationTests.test_source_launcher_selects_recovered_product`。 |
| 7 | `srv/channel_modulation.py::maximum_addition` | 等价控制流/有效配置域 | 随机增量与定时增量的条件求和被展开；合法配置域内结果相同。 证据：`expressions`。 |
| 8 | `srv/config_manager.py::<dictcomp>#2` | 已修复初始化 | 修复 device_kind 被包装为单元素 tuple 的键。此前运行时被 recovered_defaults 覆盖，现初始化代码本身也与参考匹配。 证据：`current bytecode exact match; prior 154-constant audit`。 |
| 9 | `srv/config_manager.py::validate_config` | 既有授权差异 | 保留既有严格整数校验：通道上限与频率不接受 bool。与原版 isinstance(int) 接受 bool 的边界差异显式保留。 证据：`SourceContractTests.test_integer_fields_reject_booleans`。 |
| 10 | `srv/connector/bluetooth.py::BLEHost` | 子对象差异传播 | 类体自身构造指令相同；差异来自 _write_output 和 _run 子对象。 证据：`protocol; ble_worker; existing BLERecoveryTests`。 |
| 11 | `srv/connector/bluetooth.py::BLEHost._write_output` | 等价控制流/有效配置域 | 原始代码对象仅将 now/needs_report 和 pending/zero_override 改为并行赋值，期间无 await。运行时强度修补是独立包装层，不以该对象指纹代替其验证。 证据：`existing tests.test_recovery_source.BLERecoveryTests; own-instruction diff`。 |
| 12 | `srv/connector/bluetooth.py::BLEHost._run` | 等价控制流/有效配置域 | 源码删除了循环正常 return 之后不可达的第二段 return；异常关闭与取消重抛相同。 证据：`ble_worker`。 |
| 13 | `srv/connector/coyotev3ws.py::DGWSMessage` | 已修复元数据 | 补回 __init__ 的 return: None 注解；原始类体现在完全匹配。 证据：`metadata; current bytecode exact match`。 |
| 14 | `srv/connector/coyotev3ws.py::DGConnection` | 子对象差异传播 | 类体自身构造指令相同；三个发送/有效期方法的子对象差异向上传播。 证据：`protocol; send_wave`。 |
| 15 | `srv/connector/coyotev3ws.py::DGConnection.send_text` | 等价控制流/有效配置域 | 正常发送均返回 True；差异是 async with 吞异常后的落点。实际 asyncio.Lock.__aexit__ 不吞异常，失败仍向上传递。 证据：`protocol`。 |
| 16 | `srv/connector/coyotev3ws.py::DGConnection._wave_current` | 等价控制流/有效配置域 | 短路指令写法不同，仍必须同时满足 active、epoch 匹配和 deadline 未到。 证据：`protocol`。 |
| 17 | `srv/connector/coyotev3ws.py::DGConnection.send_wave` | 等价控制流/有效配置域 | valid() 的 return 在 try 内外位置有差别；初始化状态下 valid 只读 epoch/deadline，过期、拒发、失败及正常发送行为相同。 证据：`send_wave; protocol`。 |
| 18 | `srv/connector/coyotev4ws.py::DGV4Connection` | 子对象差异传播 | 类体自身构造指令相同；_wave_current 与 send_wave 子对象导致递归差异。 证据：`protocol; send_wave`。 |
| 19 | `srv/connector/coyotev4ws.py::DGV4Connection._wave_current` | 等价控制流/有效配置域 | 保留 active、epoch、deadline 三项合取，短路落点不同。 证据：`protocol`。 |
| 20 | `srv/connector/coyotev4ws.py::DGV4Connection.send_wave` | 等价控制流/有效配置域 | 原版拒发后 continue 与源码 else 后 continue 回到同一设备迭代头；失效与发送异常均不再追加输出。 证据：`send_wave; prior integration`。 |
| 21 | `srv/desktop_backend.py::BackendAPI` | 子对象差异传播 | 类体自身构造指令相同；日志格式函数与其内层 pair 导致递归差异。 证据：`SourceContractTests.test_diagnostic_display_keeps_target_output_feedback`。 |
| 22 | `srv/desktop_backend.py::BackendAPI._append_log` | 既有授权差异 | 保留已授权的目标/输出/反馈诊断展示，区别于原版计算/实际文字。 证据：`SourceContractTests.test_diagnostic_display_keeps_target_output_feedback`。 |
| 23 | `srv/desktop_backend.py::BackendAPI._append_log.pair` | 既有授权差异 | 保留 target/output/feedback 三字段及未反馈标记，属于既有诊断需求。 证据：`SourceContractTests.test_diagnostic_display_keeps_target_output_feedback`。 |
| 24 | `srv/desktop_ipc.py::serve_stream` | 已修复行为遗漏 | 恢复先解析并保留 request，再校验；无效字段的回复继续携带原始请求 id，避免前端等待无法关联的响应。 证据：`ipc; ObjectReviewOracleTests.test_invalid_ipc_request_keeps_its_id`。 |
| 25 | `srv/desktop_ipc.py::serve_stream.read_loop` | 等价控制流/有效配置域 | EOF 和超长请求的 break 合并为 or；关闭通知、None 哨兵及 api.close 仍执行。 证据：`ipc`。 |
| 26 | `srv/device_router.py::DeviceRouter` | 子对象差异传播 | 类体自身构造指令相同；锁清理和设备快照推导子对象影响递归指纹。 证据：`routing_locks; prior integration`。 |
| 27 | `srv/device_router.py::DeviceRouter.settings_update` | 等价控制流/有效配置域 | 源码在释放锁前清除 updating 标记，原版在后；该段无 await，同一事件循环的输出任务无法在两条同步语句之间执行。失败/取消后暂停、锁所有权和标记清理一致。 证据：`routing_locks`。 |
| 28 | `srv/device_router.py::DeviceRouter.device_states` | 等价控制流/有效配置域 | 函数自身序列相同，差异来自蓝牙设备列表生成器的回跳落点。 证据：`own-instruction diff; prior device/router regression`。 |
| 29 | `srv/device_router.py::DeviceRouter.device_states.<genexpr>#2` | 等价控制流/有效配置域 | host.connected 与 transport 条件连续过滤的回跳经中间无条件跳转或直接抵达 FOR_ITER。 证据：`jump-target inspection; prior device/router regression`。 |
| 30 | `srv/handler/shock_handler.py::ShockHandler` | 子对象差异传播 | 类体自身构造指令相同；受参数清理、接收校验、深度分段与胜出源生成器影响。 证据：`receiver; winner_and_avatar; expressions`。 |
| 31 | `srv/handler/shock_handler.py::ShockHandler.set_avatar_parameters` | 等价控制流/有效配置域 | 在 _track_task 的参数中选择协程，改为先分支再调用；两种路径均只创建一个对应协程并返回 None。 证据：`winner_and_avatar`。 |
| 32 | `srv/handler/shock_handler.py::ShockHandler._receive_value` | 已修复行为遗漏 | 修复两个遗漏：禁用插座仍接收；无法解析或非深度 SPS 参数没有提前返回。异常速度参数归零分支的布尔反写等价。 证据：`receiver`。 |
| 33 | `srv/handler/shock_handler.py::ShockHandler._channel_depth` | 等价控制流/有效配置域 | 分段公式内的 B 通道条件改为外层 if；A=clamp(2d)，B=clamp(2d-1)，其他来源保持原值。 证据：`expressions`。 |
| 34 | `srv/handler/shock_handler.py::ShockHandler._winner` | 等价控制流/有效配置域 | 自身指令相同，生成器中 extra.enabled 短路经无条件回跳或直接回到循环头。 证据：`winner_and_avatar`。 |
| 35 | `srv/handler/shock_handler.py::ShockHandler._winner.<genexpr>` | 等价控制流/有效配置域 | extra 未启用或值已过期均不产生候选；差异仅回跳路径。 证据：`winner_and_avatar`。 |
| 36 | `srv/ogb_parameters.py::custom_parameter_patterns` | 等价控制流/有效配置域 | 有效配置下条件拼接、去重顺序与输出相同；无效缺字段配置应先由配置入口拒绝。 证据：`expressions; prior depth_and_ogb`。 |
| 37 | `srv/ogb_parameters.py::contact_strength_limit` | 等价控制流/有效配置域 | 可选上限的内层条件表达式改为两个 return；百分比、显式上限、默认半上限结果一致。 证据：`expressions`。 |
| 38 | `srv/ogb_parameters.py::OGBParameter` | 子对象差异传播 | 类体自身构造指令相同；address 方法的条件表达式差异向上传播。 证据：`expressions`。 |
| 39 | `srv/ogb_parameters.py::OGBParameter.address` | 等价控制流/有效配置域 | signal 为 None 时使用原信号，空字符串仍作为显式信号，不会被 or 错误替换。 证据：`expressions`。 |
| 40 | `srv/ogb_parameters.py::has_native_ogb_parameters` | 等价控制流/有效配置域 | 跳过非 advanced kind 的 continue，改为只在 advanced kind 时进入内层循环。 证据：`prior depth_and_ogb; own-instruction diff`。 |
| 41 | `srv/oscquery.py::parse_vrchat_avatar_node` | 等价控制流/有效配置域 | observed_at 的条件参数改为分别构造结果；显式时间（包括 0）与缺省 perf_counter 分支保持语义。 证据：`prior tests.test_oscquery_recovery; own-instruction diff`。 |
| 42 | `srv/output_feedback.py::OutputFeedback` | 子对象差异传播 | 类体自身构造指令相同；observe 的局部并行赋值导致递归差异。 证据：`feedback`。 |
| 43 | `srv/output_feedback.py::OutputFeedback.observe` | 等价控制流/有效配置域 | reported/reported_at/revision 由顺序赋值改为并行赋值，值均为已计算的局部变量；新鲜度、修订号和确认状态相同。 证据：`feedback`。 |
| 44 | `srv/soundpad.py::SoundPadInput` | 子对象差异传播 | 类体自身构造指令相同；strength 与 receive 的等价展开向上传播。 证据：`prior soundpad 4000-step oracle`。 |
| 45 | `srv/soundpad.py::SoundPadInput.strength` | 等价控制流/有效配置域 | fire 条件表达式改为分支返回，仍先 tick，再以 limit 限幅，禁用返回 0。 证据：`prior soundpad 4000-step oracle`。 |
| 46 | `srv/soundpad.py::SoundPadInput.receive` | 等价控制流/有效配置域 | 范围链比较拆为嵌套判断；有效域外返回 False，按钮/长按/查询边沿状态保持一致。残留裸 value 表达式无副作用。 证据：`prior soundpad 4000-step oracle`。 |
| 47 | `srv/sps_depth.py::SPSZone` | 已修复元数据 | 在 future annotations 下去掉多余引号，字段注解不再成为带引号的二次字符串。 证据：`metadata; current bytecode exact match`。 |
| 48 | `srv/sps_depth.py::AvatarSPSConfig` | 已修复元数据 | 恢复 str、Path 和 tuple 字段注解的原始字符串表示。 证据：`metadata; avatar_file_and_library; current bytecode exact match`。 |
| 49 | `srv/sps_depth.py::load_avatar_sps_config` | 等价控制流/有效配置域 | 自身序列相同，两个列表过滤生成器使用连续 if，结果与原版 and 短路相同。 证据：`avatar_file_and_library`。 |
| 50 | `srv/sps_depth.py::load_avatar_sps_config.<genexpr>` | 等价控制流/有效配置域 | socket 类型和已发现深度区域的两项过滤相同。 证据：`avatar_file_and_library`。 |
| 51 | `srv/sps_depth.py::load_avatar_sps_config.<genexpr>#2` | 等价控制流/有效配置域 | plug 类型和已发现深度区域的两项过滤相同。 证据：`avatar_file_and_library`。 |
| 52 | `srv/sps_depth.py::discover_depth_zones` | 等价控制流/有效配置域 | advanced Plug 分支 break 的清栈路径不同，多余 POP_TOP 对应退出内层循环，不丢区域。 证据：`prior depth_and_ogb 1648-scenario oracle`。 |
| 53 | `srv/sps_depth.py::SPSDepthCalculator` | 子对象差异传播 | 类体自身构造指令相同；仅 _socket_plug_length 的范围判断展开导致递归差异。 证据：`prior depth_and_ogb`。 |
| 54 | `srv/sps_depth.py::SPSDepthCalculator._socket_plug_length` | 等价控制流/有效配置域 | 0 < estimate <= 3 展开为两层 if，缓存返回、无效估计清除与长度结果相同。 证据：`prior depth_and_ogb`。 |
| 55 | `srv/steamvr_autostart.py::configure_steamvr_autostart` | 等价控制流/有效配置域 | 结果消息的条件表达式展开为两个 return；注册调用、异常包装和 pending_restart=False 不变。 证据：`own-instruction diff; existing launcher tests; expanded Windows UI rollback smoke`。 |
| 56 | `srv/strength_response.py::validate_response` | 已修复行为遗漏 | 恢复范围检查先于 isfinite；极大整数不再在浮点转换时抛 OverflowError，而按原版拒绝为 ValueError。 证据：`expressions; current bytecode exact match`。 |
| 57 | `srv/waveform_library.py::WaveformLibrary` | 子对象差异传播 | 类体自身构造指令相同；attach 的并行赋值导致递归差异。 证据：`avatar_file_and_library; existing LibraryTests`。 |
| 58 | `srv/waveform_library.py::WaveformLibrary.attach` | 等价控制流/有效配置域 | 有效库数据下同时计算 frames/names 与分两次写入最终结果相同；库记录由 _validate 保证包含 name/frames。 证据：`avatar_file_and_library; existing LibraryTests`。 |
| 59 | `srv/windows_timing.py::ProcessTimingPolicy` | 子对象差异传播 | 类体自身构造指令相同；__enter__ 的 with 内返回位置导致递归差异。 证据：`timing`。 |
| 60 | `srv/windows_timing.py::ProcessTimingPolicy.__enter__` | 等价控制流/有效配置域 | with 内外返回 self 的清栈路径不同，嵌套用户计数、策略降级、begin/end 和恢复状态的 16 组结果一致。 证据：`timing`。 |
| 61 | `srv/world_game_bridge.py::WorldGameBridge` | 子对象差异传播 | 类体自身构造指令相同；ingest/execute/run 的重写子对象导致递归差异。 证据：`existing BridgeTests; world_execution; world_reader`。 |
| 62 | `srv/world_game_bridge.py::WorldGameBridge.ingest` | 等价控制流/有效配置域 | 此前校验/控制流恢复后仍有表达式展开差异；作用域、钱包、序列、总时长与撤销契约由原版对照和现有专用测试覆盖。 证据：`existing tests.test_recovered_world_bridge.BridgeTests`。 |
| 63 | `srv/world_game_bridge.py::WorldGameBridge.execute` | 等价控制流/有效配置域 | 此前 cooperative/non-cooperative 执行与 finally 清理重写；两种路径、撤销、零/半/全比例和输出记录的账本/状态结果逐项对照一致。 证据：`world_execution`。 |
| 64 | `srv/world_game_bridge.py::WorldGameBridge.run` | 等价控制流/有效配置域 | 读错误后的直接循环回跳，改为越过 else 后回跳；不会处理旧 lines，禁用与读取失败仍取消、清租约和关读句柄。 证据：`world_reader`。 |

原版指令规范化工具未修改比较规则；修复后的全量清单见 `recovery-evidence/release-bytecode-after-object-review.json`，详细机读结论见 `recovery-evidence/code-object-review-64.json`。仍不匹配的指令不自动算通过，结论以本表的具体说明和验证范围为准。

实机边界仍在：真实 BLE/App 设备、VRChat 和 SteamVR/头显尚未验证。类容器行不替代子对象的独立检查；有效配置域内的等价也不声称对任意人为损坏的内部对象都等价。

本轮 CI 回归入口扩展到 74 项；原有完整界面、四类专项界面、原生驱动与安装升级卸载检查继续执行。

复查行为摘要：`python tools/capture-release-oracles.py --suite objects --reference <原版字节码目录> --output <对象摘要.json>`。
