# 强度输出诊断日志

启动后自动写入运行日志同目录的 `output-trace.jsonl`，无需开启 DEBUG。
保留当前文件及 `.1`～`.4` 四份轮转文件，每份最大约 8 MiB，总量约 40 MiB。
重启会生成新的 session 编号，旧记录在轮转容量内继续保留。

复现问题后正常退出程序，将 `output-trace.jsonl` 和全部轮转文件、同次运行的
`neko-vrc-*.log` 一起提供。诊断文件含蓝牙设备标识、通道数值及配置的触发参数路径。

## 记录内容

| 事件 | 用途 |
| --- | --- |
| `config.initial` / `config.apply_requested` / `config.applied` / `config.apply_failed` | 区分界面修改、实际生效和保存失败回退 |
| `output.envelope` | 触发来源、归一化强度、软件上限、波形和调制后的帧 |
| `app.strength_decision` | 增量计算基准、设备反馈、未确认目标、有效上限、目标和增量 |
| `app.tx_attempt` / `app.tx_result` / `app.response` / `app.send_error` | 使用 reqId 串联发送尝试、App 回应、操作内容和耗时 |
| `app.channel_feedback` / `app.rx` | 实际反馈、超限标志、App 原始通道状态及事件摘要 |
| `app.v3.*` | 兼容旧版 App 的强度决策、反馈和发送内容 |
| `ble.strength_request` | 请求强度、旧目标、反馈、序列等待时间、是否降强度或重试 |
| `ble.tx` / `ble.rx` / `ble.feedback` / `ble.write_error` | 蓝牙线上的十六进制数据、反馈、上限及写入失败 |
| `ble.output` / `ble.limits_changed` | 帧年龄、过期归零、实际选择的目标及上限变更 |
| `output.emergency_stop*` | 急停及部分设备归零失败 |
| `trace.health` | 队列深度、丢弃总数、写盘/采集错误总数、待汇总的抽样次数 |

每行一个 JSON 对象，包含 session、UTC 时间、Unix 纳秒及单调时钟纳秒。
常规事件还带 seq；序号用于排查队列丢失，health 和 session.end 不占序号。
`over_limit` 只表示报告的通道强度超过当时的有效上限，不代表测量到的电流。
发送记录表示软件尝试发送，App RPC 回应也不等于硬件完成；应同时核对后续设备反馈。
保护原因只记录设备/App 实际上报的字段，不能把未知原因的归零直接认定为保护。

## 性能和可靠性

- 文件编码、写盘和轮转由专用后台线程执行，输出线程只提交到有界队列。
- 队列最多 2048 条；磁盘慢或日志过载时丢弃新记录并累计计数，不等待磁盘。
- 强度决策、配置变更和异常不主动抽样；重复波形通常每秒抽取一次，触发包络每 0.5 秒一次。
- 反馈数值或通道状态变化立即记录；相同反馈只每秒保留一条。
- `sampled_out` 汇总上次样本后略过的记录。抽样缓存、单条数据深度、项目数和字符串长度均有限制，截断会带标记。
- 正常退出等待后台队列排空，最多等待 5 秒。强制终止、掉电或磁盘故障仍可能丢失末尾记录；不执行影响性能的逐条 fsync。
- `trace.health` 每约 5 秒和关闭时写入，Backend 的 `output_trace` 状态也会暴露日志路径及丢弃/写盘错误计数。

诊断不改变强度计算、设备指令或保护行为。没有日志能够保证零开销；抽样和有界队列用于限制开销。


## v2.0.3 恢复构建

恢复版由 `neko_recovery_patch.py` 在后端入口安装补丁；源码启动入口同样安装补丁。
V4 使用 `app.tx_attempt` 和 `app.tx_result` 区分尝试发送与发送函数返回，
通过 `request_id` 对应帧内 `reqId`，`app.response.operation` 保留关联的请求内容。
请求关联缓存最多保留 256 项；没有找到关联时字段为 null，不推断设备已经执行。
`app.channel_feedback.channel_state` 保存上报通道字段，`observed` 标记本次是否包含该通道反馈。
多输入混合通过 `output.envelope.sources` 记录；原生反馈监督与动态响应上限继续保留。

Windows 构建中的 `xaml-build.log` 仅在显式隔离测试目录产生，用于定位恢复 XAML 的加载、绑定和布局失败；它与设备输出 JSONL 日志分开。
