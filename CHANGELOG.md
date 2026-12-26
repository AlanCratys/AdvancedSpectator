# 1.0.5

## 中文

- **室内 F1 跟拍重构与零过冲云台**：改用足迹纯追踪与零过冲临界阻尼云台，紧致死区过滤细微晃动、停步自然归中且急停折返不甩头；楼梯间与矿井主动绕开护栏和铁丝网、不钻入金属格栅下方，鼠标临时微调视角抗手抖且松手约 `0.75s` 平滑回正。
- **F1 定点监视与室外航拍预判升级**：沿行进走廊及前方连通房间提前预判落位，采用近距滑移、跨房远距利落切镜与飞船四角防贴脸池，大幅提升监控稳定度与视野时长。
- **新增“长按 Tab 观战选人面板”**：短按 `Tab` 维持原存活名单折叠/展开；长按 `Tab` 弹出多列自适应存活船员选人面板，支持鼠标左键点选或数字键 `1–9` 一键直切观战目标，大房找人无需逐个左键轮询。
- **48 人大房返航结算与稳定性修复**：结算与观战名单支持最多 `48` 人（自适应多列布局、全员计数摘要、自动清理孤立空评语标题）；修复断线退房导致跨房结算画面消失的 Dissonance 空引用竞态、修复复用槽位阵亡后观战人数与名单不一致，以及远端队友 `isInsideFactory` 漏同步导致的室内全黑问题。
- **无模组房主观战聊天互通**：保留与 `Enhanced Spectator` 的房主主通道兼容；当房主未安装观战模组时，在 Steam 联机房自动切换至 Steam 大厅互通兜底通道（局域网无房主模组时给出清晰提示），让已装本模组的队友仍可实时观战聊天。
- **转场、载具、电梯与 F2 第一人称打磨**：飞船起飞自动回归原版视角；消除切区转场 360° 原地打转、飞船舱内硬切、泰坦纵轴高速锯齿与陡坡天顶翻转；矿井电梯升级为 4 上角动态择优；重做公司巡洋舰驾驶/飞车追拍并修复远端上车识别；优化 `F2` 进出过渡、远端转头平滑与头饰隐藏。
- **局部透视清晰度与跨模组软兼容**：局部透视窗（`LocalReveal`）升级为半分辨率同比例清晰度（上限 `1280×720`）；新增 `CullFactory`、`HostRandomSize` 体型自适应、`FOV Adjust` F2 实时视野、`OpenBodyCams` 最小侵入隐藏、`FontUpdate` 观战回车软桥接与宽幅左上时钟（如 `PikminStyledClock`）避让。

## English

- **Reworked indoor F1 tracking & zero-overshoot gimbal**: Switched to footprint pure-pursuit with a strictly monotonic critically-damped gimbal—calmer micro-sway, clean idle recentering without overshoot on hard stops, handrail/mineshaft fence avoidance, and tremor-filtered mouse look that recenters smoothly after ~`0.75s`.
- **Predictive F1 fixed-monitor & outdoor aerial v2**: Deploys ahead along corridors and downstream connected rooms with smooth same-room glides, crisp cross-room CCTV cuts, and dedicated anti-close ship corner pools.
- **Hold-Tab interactive spectator target picker**: Short-pressing `Tab` keeps the living-roster toggle; holding `Tab` opens a centered multi-column crew selector (LMB click or `1–9` hotkeys) for quick switching in large lobbies.
- **48-player round reports & stability fixes**: Expands crew HUD and round reports up to `48` players (multi-column layout, crew summary header, stripped bare empty note headers); fixes missing round reports after prior-lobby Dissonance teardown NRE, dead/spectator count mismatches on reused slots, and missing indoor fill light when remote `isInsideFactory` desyncs.
- **Hostless Steam Lobby spectator chat fallback**: Keeps full `Enhanced Spectator` host channel compatibility and automatically falls back to a Steam Lobby member-data channel when the host has no spectator mod installed (with an explicit notice in LAN-only non-mod lobbies).
- **Transitions, Cruiser, elevator & F2 POV polish**: Restores vanilla camera on ship takeoff; eliminates mid-blend 360° spin windup, ship cabin hard snaps, vertical drop sawtooth, and steep-slope zenith flips; upgrades Mineshaft elevator framing to dynamic 4-corner selection; reworks Cruiser driving/flying chase detection; polishes `F2` blend transitions and remote yaw smoothing.
- **Sharper LocalReveal & soft mod interoperability**: Upgrades `LocalReveal` to half-resolution aspect-matched detail (capped at `1280×720`); adds zero-hard-dependency compatibility for `CullFactory`, player-scale mods (e.g. `HostRandomSize`), live `FOV Adjust` inheritance in `F2`, `OpenBodyCams` hide-state preservation, `FontUpdate` dead-chat submission, and wide top-left clocks (e.g. `PikminStyledClock`).

# 1.0.4

## 中文

- **室内 F1 松弛跟拍重构**：引入滞回驻守泡、地面微震过滤与宽高比无关的屏幕空间宽死区软云台。队友在房间内踱步、转身、拾物或小跳时镜头保持静止不抖动；停步 1–2 秒后执行一次极轻微缓慢的构图归中并锁定零漂移，冲刺与拐弯时平滑加速跟进。
- **楼梯与矿井视线优化**：新增 V81 护栏与铁丝网图层视线感知，室内跟拍会主动绕开楼梯扶手与矿井铁丝网停到玩家同侧，同时保持实墙碰撞边界并加入有序足迹地面支撑，避免镜头卡在金属格栅下方仰拍；修复进出设施大门时的入室打转问题。
- **鼠标临时微调视角与实墙兜底透视**：室内 F1 跟拍支持移动鼠标临时环顾四周，松手 3 秒后平滑回正且不干扰机位走位；局部透视（`LocalReveal` / `IndoorCutaway`）收束为仅在实墙瞬间遮挡时的兜底补偿，视线通畅时自动关闭以降低额外渲染开销。
- **定点监视与船舱优化**：固定监视机位会忽略短时遮挡，仅在持续失去视野或距离过远时顺畅换位；在飞船舱内及极窄室内走廊自动启用平滑近距广角视野。
- **第三方 UI 与常用模组兼容（零热路径反射与每帧文本分配）**：
  - **AntiCheat / QuickerVote**：右上角返航投票卡自动展示房主「一票直接起飞」提示、第三方投票文案与长按百分比进度，并补齐无时间星球判定。
  - **SpectateEnemies**：观察怪物时自动交还相机控制权，左上角目标卡无缝切换展示怪物名称、缩放倍率、鬼女孩追击目标与操作提示，并在打开其配置窗口时暂停本模组快捷键。
  - **Coroner**：修复返航结算卡片忽略延迟写入死因评语的问题，并在卡片高度充足时开启自动换行。
  - **时钟避让与层级优化**：左上角目标卡自动检测并避让可见的常驻时钟（如 `BetterClock` / `LCBetterClock`）；将观战 HUD 与聊天面板的 `Canvas.sortingOrder` 调整至 `100 / 110`，不再遮挡非 ESC 独立弹窗。

## English

- **Relaxed indoor F1 tracking**: Reworked indoor F1 path tracking with a hysteretic stationary holding bubble, vertical micro-bob filtering, and an aspect-invariant screen-space wide deadzone/softzone gimbal. Room micro-pacing, turns, looting and small hops keep the camera rock-steady, followed by a gentle idle recenter 1–2 seconds after stopping and zero-drift lock, while sprints and turns ease smoothly into follow.
- **Stairwell & mineshaft sight routing**: Added V81 railing and chain-link fence awareness to sight planning while keeping solid-only camera collision and ordered-trail ground-band guards, actively routing around mineshaft fences and handrails without dropping underneath metal grating; eliminated facility-entry camera spin loops.
- **Temporary mouse look & fallback-only cutaway**: Indoor F1 now allows moving the mouse to look around temporarily (smoothly recentering after 3 idle seconds without affecting camera placement). `IndoorCutaway` / `LocalReveal` now activate strictly as a transient fallback when solid walls momentarily block the subject and fade off immediately once sight clears.
- **Monitor & tight-space polish**: Fixed monitors wait out brief obstructions and reposition cleanly when the subject stays blocked or moves out of range; added smooth close-range wide-angle framing inside the ship cabin and narrow corridors.
- **Lightweight third-party UI compatibility (zero hot-path reflection / per-frame text allocation)**:
  - **AntiCheat / QuickerVote**: Top-right departure vote card surfaces host one-vote autopilot banners, third-party vote ratio/notes, and live hold percentages, with a `planetHasTime` safety guard.
  - **SpectateEnemies**: Automatically yields camera control when spectating enemies, displays monster name, zoom level, Ghost Girl target and control hints on the top-left card, and pauses mod hotkeys while its menu is open.
  - **Coroner**: Fixed end-of-round report cards not refreshing after late `playerNotesText` updates and enabled wrapping when card height allows.
  - **Clock avoidance & cleaner Canvas layers**: Automatically shifts the top-left card below visible top-left clocks (e.g. `BetterClock` / `LCBetterClock`), and lowers `Canvas.sortingOrder` to `100 / 110` so independent third-party popups stay visible.

# 1.0.3

- 精简安装包，源码和构建工具移至 GitHub。游戏功能和配置保持不变。
- Smaller install. Source and build tools are on GitHub. Gameplay and settings are unchanged.

# 1.0.2

## 中文

- **室内跟拍与监视**：F1 跟拍沿队友走过的路线穿门、转弯，减少台阶和细管引起的上下起伏。按 Z / X 切换定点监视，必要时从侧面换位。短通道连续折返时，监视镜头仍可能快速转向。
- **远距离传送**：进出设施后，F1 从原观察方向缓入新机位，约 1.55 秒后减速到位，不额外升高到俯视角。
- **局部透视**：室内第三人称视角受遮挡时显示队友周围的局部画面，保留周围墙体并柔化边缘。厚墙、门框附近可能短暂出现切面。
- **照明与性能**：F1、F3 室内使用柔和补光，F2 和原版视角保留原照明。局部透视需要额外渲染；帧率下降时可在配置的 `[View]` 中关闭 `LocalReveal`。关闭 `IndoorCutaway` 恢复实体避障。
- **镜头对照**：介绍页新增全部 12 种 F3 机位的实录对照，并展示跟拍、监视、传送接镜、观战界面和结算。机位数量与默认按键不变。

## English

- **Indoor F1** follows the player's path through doors and corners with less vertical bob around steps and thin pipes. Switch to a fixed monitor with Z / X. Stations move sideways when needed; tight reversals can still cause fast pans.
- **Teleport recovery** eases F1 into its new position over approximately 1.55 seconds without an overhead detour.
- **Indoor cutaways** reveal a small area around an obstructed teammate and soften its edges. Thick walls and doorframes may briefly show cut surfaces.
- **Lighting and performance**: F1 and F3 use soft indoor fill. F2 and vanilla keep the game's lighting. The extra reveal camera costs rendering time. Turn off `LocalReveal` under `[View]` for lower overhead or disable `IndoorCutaway` for solid collision.
- **Camera guide**: Compare all 12 existing F3 shots, tracking, monitors, transitions, the crew HUD and round results in the README. Default controls are unchanged.

# 1.0.1

- Added Thunderstore `AI Generated` and `Tweaks & Quality Of Life` category tags alongside AI-assisted development disclosure.
