# OGB 参数兼容

实现以 OscToys/OscGoesBrrr 的
[`bridge.ts`](https://github.com/OscToys/OscGoesBrrr/blob/06f34fcaa2763e3bae6f6ac94bf245d354fdb8bc/src/main/bridge.ts)
和 [`GameDevice.ts`](https://github.com/OscToys/OscGoesBrrr/blob/06f34fcaa2763e3bae6f6ac94bf245d354fdb8bc/src/main/GameDevice.ts)
为对照，核对日期为 2026-11-07。

2026-11-28 的深度运动输入另外对照最新版
[`AvatarZone.ts`](https://github.com/OscToys/OscGoesBrrr/blob/96a9aeb86f7b5ba264b5777e8a0fffb66e1724b4/src/plugins/vrchat/main/AvatarZone.ts)
和 [`VrchatPlugin.ts`](https://github.com/OscToys/OscGoesBrrr/blob/96a9aeb86f7b5ba264b5777e8a0fffb66e1724b4/src/plugins/vrchat/main/VrchatPlugin.ts)。
新版深度使用对应 `_SenderVelocityMagnitude` 作为原生速度输入，只有计算深度大于零时
才参与深度/速度权重。速度按 `1.5 / EyeHeightAsMeters` 修正（缺失或无效眼高不修正）。
速度为零保持零，无速度字段时使用原有深度差分。Self/Others 分别计算并竞争；
旧 Pen/Orf、Root/Tip、TPS 参数保持兼容。详见 [深度与速度](channel-controls.md#深度与速度)。

本轮验证：完整后端回归 598 项通过；新增的 9 项原生速度测试覆盖四通道、
OGB/VFH、Self/Others 独立竞争、眼高修正、零/非法速度、几何与分段门控、
HTTP 过期、模型重置、旧格式差分及输出路由。最终零速度边界补充验证也通过。
使用模拟设备和 OSC 报文，未进行真实 VRChat、蓝牙/App 主机回测；未打包。

## 地址格式

下面所有路径均位于 `/avatar/parameters/` 下。模型采用 SPS、TPS 或 DPS
不影响读取，前提是模型确实公开了相应信号；纯着色器变形不能提供 OSC 深度。

| 格式 | 插座 | 插头 | 触摸区域 |
| --- | --- | --- | --- |
| OGB | `OGB/Orf/<部位>/<信号>` | `OGB/Pen/<部位>/<信号>` | `OGB/Touch/<部位>/<信号>` |
| OGB 新版 | `OGB/Socket/<部位>/<信号>` | `OGB/Plug/<部位>/<信号>` | 同上 |
| VFH | `VFH/Zone/Orf/<部位>/<信号>` | `VFH/Zone/Pen/<部位>/<信号>` | `VFH/Zone/Touch/<部位>/<信号>` |
| 旧 TPS | `TPS_Internal/Orf/<部位>/Depth_In` | `TPS_Internal/Pen/<部位>/RootRoot` | 无 |

OSCQuery、OSC UDP 和本地 Avatar JSON 使用相同的地址解析。部位下拉框只列出
具备深度信号的部位。不同格式的同名部位分别保存选择和长度校准，VFH/TPS 的
显示名带格式后缀；原有 OGB 部位选择保持兼容。
新版部位使用独立选择 ID 并显示“新版”后缀，不能与同名旧版区域共享校准。
VFH 的 `Socket/Plug` 别名也使用对应新版算法。

## 深度

- 旧格式 Root/Tip 插座：`PenSelfNewRoot/NewTip`、`PenOthersNewRoot/NewTip` 分别校准长度。
  Tip 大于 0.99 时，以 `1 - (1 - Root) / 已校准长度` 计算，最终限制为 0～1。
- 旧插座：`PenSelf`、`PenOthers` 直接提供深度；存在 `PenOthersClose` 时，
  旧版 Others 深度需要该门控为真。新 Root/Tip 在附近时优先，不能同时叠加旧值。
- 插头：`PenSelf`、`PenOthers` 直接提供深度，二者取较大者。
- 旧 TPS：插座使用 `Depth_In`，插头使用 `RootRoot`。
- 新版 `Plug/Socket`：分别读取 `DepthSelf/DepthOthers` 与对应的
  `_PointSeparation`，接触值大于零、距离非负且长度有效时计算
  `clamp(1 - PointSeparation / 插头长度, 0, 1)`，否则为零。
  插头长度为 `LengthMult1 * LengthMult2`。
- 新版插座收到对应 `_CollisionTag_SPS/Plug/...` 时，将对应
  `_SenderLossyScaleZ` 作为编码长度。没有原生 SPS 标签时，不将缩放当成长度，
  而通过 `PointSeparation - DepthRadius * (1 - DepthSelf/Others)`
  估算旧发送器长度；接近度饱和后保持已估计值，离开后清除。
- OSC UDP 与 OSCQuery 都保留距离、长度、半径、缩放和速度的原始有限数值，
  不在入口截断为 0～1。负距离不会被截断为零后误触发满强度。
- 新版部位发现要求同一部位、同一 Self/Others 的完整距离和长度依赖，
  仅触摸或不完整几何参数不会被列为可计算深度的部位。
- 按 OGB 的规则，当前模型存在 OGB/VFH 区域时忽略旧 `TPS_Internal` 区域，
  即使新的区域当前输出为零，也不改用旧 TPS 值。

深度结果继续经过本软件的映射曲线、动态响应和设备强度限制。

## 触摸与摩擦

这些信号不会自动混入“插座深度/插头深度”。在各通道的“自定义参数”子页面
打开“触摸 / 摩擦”即可自动使用 OGB/VFH 的触摸和摩擦信号；该选项默认关闭，
受“启用自定义参数”控制，不需要手填路径。

“触摸 / 摩擦最大强度”默认跟随通道上限的一半，手动修改后保存为指定的绝对值。
输入值不能超过通道上限，降低通道上限时同步限幅。此限幅在映射曲线之后应用，
也受 App/设备硬件上限约束，不使用深度运动加成。
触摸/摩擦按限幅后的强度与其他输入比较，取较大者，不叠加强度。

仍可添加完整地址或 `*` 部位通配符选用参数，例如：

```text
/avatar/parameters/OGB/Touch/*/Others
/avatar/parameters/VFH/Zone/Pen/*/TouchOthers
/avatar/parameters/OGB/Orf/*/FrotOthers
```

| 区域与信号 | 计算规则 |
| --- | --- |
| Orf / Pen 的 `TouchSelf`、`TouchOthers` | 必须对应 `TouchSelfClose` / `TouchOthersClose` 为真 |
| Orf 的 `FrotOthers` | 直接使用该值，与 OGB 一致 |
| Pen 的 `FrotOthers` | 必须 `FrotOthersClose` 为真 |
| Touch 的 `Self`、`Others` | 直接使用该值 |
| 新版 Plug / Socket 的触摸、摩擦 | 无速度参数时直接使用接近度，不要求旧版 Close |
| 上述接触值的 `_SenderVelocityMagnitude` | 存在时改用接触期间的发送器速度；1 m/s 对应处理前满幅，速度为零不回退接近度 |

软件自动补订阅 Close 和 Root/Tip 依赖，但只让已启用的数值来源参与输出。
Close 门控、版本标志、`OGB_ENABLED` 本身不会触发强度。
在线握手每 5 秒保留发送 `OGB_ENABLED=true`，并在 OSCQuery 发现
`OGB/Enabled` 时同时发送新版握手；不向其他参数发送开关值。
标准 OGB 信号按语义计算后，再应用自定义参数的范围映射；普通自定义参数和
地图参数仍沿用原来的 distance 计算方式。

UDP 状态保留到新值、换模型或重置；仅由 HTTP 查询提供的读数有短期有效期，
失去查询更新后不会永久保持输出。关闭自定义参数、暂停、换模型会清理相应输入。

## 范围与验证

### SPS 插头与 DPS 插座混用

本机 SPS 插头与其他玩家的插座交互时，读取本机插头的 Others 输入：

- 旧格式：`OGB/Pen/<部位>/PenOthers` 直接作为归一化深度。
- 新格式：`OGB/Plug/<部位>/DepthOthers` 必须大于零，
  `_PointSeparation` 非负且本机 `LengthMult1 * LengthMult2` 有效，
  然后计算 `clamp(1 - PointSeparation / 插头长度, 0, 1)`。
  这个方向不要求对方提供“原生 SPS 插头标签”或把对方缩放当作长度。
- 对方使用 DPS 着色器不是判断依据；关键是其插座有没有本机接收器能识别的
  Contact Sender，例如 `TPS_Orf_Root`，以及交互权限和兼容标签是否允许接收。

纯 DPS 灯光也能触发兼容形变，但没有兼容 Contact 时不能据此得到深度。
VRCFury 官方说明了未升级 DPS 对象、缺少 avatar contact pipeline 的地图对象
可能只有形变而没有深度动画／触觉输入：
[SPS Troubleshooting](https://vrcfury.com/sps/#deformation-works-but-depth-animations-or-sounds-do-not)。
给对方插座补兼容 Contact 或升级并重新上传模型，才会改变这类输入能力。
PCS/LMS 接近度作为独立触发，与吸附深度并行取最大值，不能据此宣称获取了真实插入深度。其自身接触遵循游戏内参数设置，软件的 Self 过滤不作用于这两路。

2026-11-11 追加核对 OGB `e84b04ed6119e53cc30321ab036a411ce4fe273d`
的 `src/plugins/vrchat/main/AvatarZone.ts` 与 VRCFury
`c292b5fd50bda3f9bc3e4b64e2da6e4977dd02a5` 的插头接收器和标签生成代码。
混合组合的本机 Others 深度分支一致；这不代替对具体两套模型的实时参数采样。

### 一方能读深度，另一方没有插座部位

两端发送与接收能力不对称时，一方的正常读数不能证明另一方也有本地深度输入。
例如核对到的 VRCFury 1.1429.0 自动兼容模式：
`SpsUpgrader` 把自动生成的部位标为 `fromSpsForAll`，而
`BakeHapticSocketsService` 在 `HapticsToggleMenuItem.Get() && !socket.fromSpsForAll`
条件下才生成插座的 `OGB/Orf/...` 接收参数。
这可以造成 DPS 插座能触发对方 SPS 插头，却没有自己的 OGB 插座深度。
该旧版行为不能直接推断为当前新版构建行为。

插座下拉框没有具体部位，仅说明尚未发现受支持且依赖完整的可读深度区域。
需要检查 DPS 方的实际 OSC JSON／实时 OSCQuery 和运行日志，区分缺少接收参数、
混淆名称、发现失败以及解析遗漏；不能仅凭下拉框就确定模型一定没有接收器。
修复应针对有问题的一端：缺接收参数时补齐触觉接收配置并重新上传；
若参数确实存在，则检查本软件发现、选择和计算链路。

这里兼容的是 OGB 当前源码使用的 Avatar 参数格式和信号含义。它不等于实现
OGB 的 Intiface 输出、音频输入、线性执行器运动或全部输出配置功能。
混淆后无法识别的参数名也不能凭名称自动还原。

回归覆盖三种格式的发现、计算、UDP 回环、HTTP 初始值、门控、参数过期、
同名区域隔离和配置保存。模拟设备测试不能代替真实模型与硬件联机验证。
新版回归另覆盖四通道输出、物理单位、碰撞标签、速度信号和 HTTP 几何参数过期。
对固定版本 OGB 原始 `GameDevice.ts` 进行离线事件重放，比较各来源的数值；
该对照只验证输入计算层，不声称本软件的映射曲线、动态响应与 OGB 输出完全相同。
