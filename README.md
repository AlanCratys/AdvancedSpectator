<h1 align="center">Advanced Spectator</h1>

<p align="center">
  <img alt="Version 1.0.5" src="https://img.shields.io/badge/Version-1.0.5-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Client-Side" src="https://img.shields.io/badge/Client--Side-Yes-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="GPL-3.0" src="https://img.shields.io/badge/License-GPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>
<p align="center">
  <a href="https://github.com/AlanCratys/AdvancedSpectator/releases/latest">下载 / Download</a> ·
  <a href="https://github.com/AlanCratys/AdvancedSpectator/issues">反馈 / Issues</a> ·
  <a href="CHANGELOG.md">更新日志 / Changelog</a>
</p>

<p align="center">
  <a href="#中文">中文</a> · <a href="#english">English</a>
</p>

## 1.0.5 · Advanced Spectator

阵亡后，用一个自然松弛的镜头跟着队友进厂，或把机位留在走廊尽头等他们走入画面。按 `F4` 随时回到原版观战。

Follow a teammate into the facility with a relaxed steadicam camera, or hold a single shot down the hall as they walk into frame. Press `F4` at any time to return to vanilla spectating.

### 观战界面与结算 / Spectator HUD and round report

发言时头像亮起，短按 `Tab` 折叠存活名单、长按 `Tab` 打开观战选人面板，长按右键投票返航。结算按原版数据展示评语、废料总值、罚款和经验，最多显示 48 人。

Speaking players light up. Tap `Tab` for the living roster, hold `Tab` to open the quick target picker, or hold RMB to vote for departure. The report shows vanilla notes, scrap value, fines and XP for up to 48 players.

| 阵亡席、群聊与返航投票 | 返航结算，最后盖下评级章 |
|:--:|:--:|
| ![阵亡席、群聊与返航投票 / Spectator roster, chat and departure vote](assets/readme/hud-chat-vote.gif) | ![返航结算，最后盖下评级章 / Round report and final grade stamp](assets/readme/round-report.gif) |
| Spectator roster, chat and departure vote | Round report and final grade stamp |

### F1 · 跟拍与定点监视 / Tracking and monitor

用 `Z` / `X` 切换。跟拍沿队友走过的路线顺滑转弯；定点监视采用前方预判性部署，提前落在队友行进走廊或下一间房的高位斜角，持续遮挡或走远后才沿走廊顺滑换位。

Switch with `Z` / `X`. Tracking follows the player's walked path smoothly. The fixed monitor deploys predictively ahead along the upcoming corridor or next room so one steady vantage covers approach and pass-through, relocating cleanly only when occluded or out of range.

| 跟拍穿门，镜头跟着转弯 | 机位留在栈桥，队友走远 |
|:--:|:--:|
| ![跟拍穿门，镜头跟着转弯 / Follow the turn through the doorway](assets/readme/travelling-indoor.gif) | ![机位留在栈桥，队友走远 / Hold the catwalk as the player recedes](assets/readme/monitor-indoor.gif) |
| Follow the turn through the doorway | Hold the catwalk as the player recedes |

### 室内遮挡与移动 / Indoor movement

`1.0.5` 将室内 F1 跟拍重构为足迹纯追踪与零过冲临界阻尼云台：紧致死区过滤细微晃动、停步自然归中且急停折返不甩头，楼梯间与矿井主动绕开护栏和铁丝网、避免钻入金属格栅下方，也支持随时动鼠标微调视角（防轻微手抖，松手约 0.75 秒后快速平滑回正）。定点监视改用前方预判性部署，局部透视仍仅在实墙瞬间遮挡时作为兜底介入。

`1.0.5` reworks indoor F1 tracking around footprint pure-pursuit and a zero-overshoot critically-damped gimbal: a compact deadzone calms micro-sway, pauses recenter cleanly without overshooting on hard stops, routing clears stairwell handrails and mineshaft chain-link fences without dropping under grating, and temporary mouse look filters resting-hand tremor while recentering smoothly after ~0.75s idle. Fixed monitors now deploy predictively ahead along corridors and rooms, keeping local cutaway strictly as a transient solid-wall fallback.

| 局部透视，墙后只显出队友周围（指定墙外机位） | 冲刺回门口，镜头跟过转角 |
|:--:|:--:|
| ![局部透视，墙后只显出队友周围（指定墙外机位） / Reveal around the player from a staged wall-side view](assets/readme/wall-reveal.gif) | ![冲刺回门口，镜头跟过转角 / Follow the sprint back to the exit](assets/readme/sprint.gif) |
| Reveal around the player from a staged wall-side view | Follow the sprint back to the exit |

### 室外与传送 · F1 / Outside and across the entrance

室外可切到航拍。远距离传送后，跟拍镜头沿原视线方向缓入缓出，不必切到俯视。

Outdoors, switch to an aerial view for a wider shot. After a long teleport, tracking keeps the previous viewing direction and eases into place without switching overhead.

| 从身后拉开，看到峡谷路线 | 进厂传送后，镜头减速落到身后 |
|:--:|:--:|
| ![从身后拉开，看到峡谷路线 / Pull back to show the canyon route](assets/readme/outdoor-track-aerial.gif) | ![进厂传送后，镜头减速落到身后 / Ease back into position after teleporting inside](assets/readme/arrival.gif) |
| Pull back to show the canyon route | Ease back into position after teleporting inside |

### F2 · 队友第一人称 / Teammate POV

镜头会隐藏挡住视线的装饰，并缓和队友视角的突然抖动。

The camera hides obstructing cosmetics and smooths sudden jolts in the teammate's view.

| F2 从队友眼中看峡谷 | F2 第一人称 → F4 原版 → F1 跟拍 |
|:--:|:--:|
| ![F2 从队友眼中看峡谷 / F2 through the player’s eyes](assets/readme/first-person.gif) | ![F2 第一人称 → F4 原版 → F1 跟拍 / F2 POV → F4 vanilla → F1 tracking](assets/readme/cinematic-transitions.gif) |
| F2 through the player’s eyes | F2 POV → F4 vanilla → F1 tracking |

### F3 · 12 种电影机位 / 12 cinematic shots

用 `Z` / `X` 切换机位，滚轮调整距离。每组对照同一类构图下的两种拍法。

Cycle shots with `Z` / `X` and adjust distance with the mouse wheel. Each pair compares two ways to frame the player.

#### 左右对照 / Side tracking

| 02 右侧平移，队友朝画面右侧走 | 03 左侧平移，队友朝画面左侧走 |
|:--:|:--:|
| ![02 右侧平移，队友朝画面右侧走 / Right side, walking right across the frame](assets/readme/film-02.gif) | ![03 左侧平移，队友朝画面左侧走 / Left side, walking left across the frame](assets/readme/film-03.gif) |
| Right side, walking right across the frame | Left side, walking left across the frame |

#### 肩后与正面 / Behind and ahead

| 04 越肩，从右肩旁看前路 | 05 迎面，镜头在队友前方后退 |
|:--:|:--:|
| ![04 越肩，从右肩旁看前路 / Look ahead past the right shoulder](assets/readme/film-04.gif) | ![05 迎面，镜头在队友前方后退 / Retreat ahead of the approaching player](assets/readme/film-05.gif) |
| Look ahead past the right shoulder | Retreat ahead of the approaching player |

#### 远近与高度 / High and low

| 06 升降，从高处逐渐降向队友 | 08 低机位，贴近坡面仰拍 |
|:--:|:--:|
| ![06 升降，从高处逐渐降向队友 / Crane down toward the player](assets/readme/film-06.gif) | ![08 低机位，贴近坡面仰拍 / Look up from near ground level](assets/readme/film-08.gif) |
| Crane down toward the player | Look up from near ground level |

#### 绕行与弧线 / Orbit and arc

| 01 环绕，从后方向侧面绕行 | 10 弧线，向侧面升高并拉远 |
|:--:|:--:|
| ![01 环绕，从后方向侧面绕行 / Orbit from behind toward the side](assets/readme/film-01.gif) | ![10 弧线，向侧面升高并拉远 / Rise and pull away to the side](assets/readme/film-10.gif) |
| Orbit from behind toward the side | Rise and pull away to the side |

#### 俯瞰与推进 / Overhead and push-in

| 07 俯瞰，从上方跟着队友横移 | 09 推拉，队友折返时镜头逐渐靠近 |
|:--:|:--:|
| ![07 俯瞰，从上方跟着队友横移 / Track across the slope from above](assets/readme/film-07.gif) | ![09 推拉，队友折返时镜头逐渐靠近 / Dolly closer as the player turns back](assets/readme/film-09.gif) |
| Track across the slope from above | Dolly closer as the player turns back |

#### 背后跟随 / Rear framing

| 11 闪灵跟拍，背后平视穿过灌木 | 12 居中，背包保持在画面中线 |
|:--:|:--:|
| ![11 闪灵跟拍，背后平视穿过灌木 / Shining follow at backpack height](assets/readme/film-11.gif) | ![12 居中，背包保持在画面中线 / Keep the backpack on the centerline](assets/readme/film-12.gif) |
| Shining follow at backpack height | Keep the backpack on the centerline |

## 中文

### 默认操作

| 操作 | 按键 |
|:--|:--|
| 路径跟拍 / 定点监控（室外航拍） | `F1` |
| 队友第一人称 | `F2` |
| 12 种电影机位 | `F3` |
| 返回原版观战视角 | `F4` |
| 切换 F1 模式 / F3 机位 | `Z` / `X` |
| 室内 F1 临时微调视角（松手约 0.75 秒回正） | `移动鼠标` |
| 拉近 / 拉远观战距离 | `鼠标滚轮` |
| 展开 / 收起存活船员名单 | `短按 Tab` |
| 打开多列选人面板（点击或 `1–9` 直切目标） | `长按 Tab` |
| 投票飞船提前返航 | `长按右键` |
| 切换观战目标 | `鼠标左键`（原版操作） |

在 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` 的 `[Keys]` 中可修改 F1–F4、Z、X 和 Tab，设为 `None` 可禁用对应按键。聊天和暂停菜单期间会自动屏蔽快捷键。

### 安装

适用于 **Lethal Company V81 + BepInExPack 5.4.2100**。在 Gale、r2modman 或 Thunderstore Mod Manager 中安装 `ALAN_TEAM-AdvancedSpectator`，或将压缩包内的 `BepInEx` 目录合并到游戏同名目录。

### 兼容

- **仅自己安装**：即可使用镜头、观战界面和结算，不改变原版计分与奖励。
- **阵亡群聊**：房主启用本模组或 Enhanced Spectator 时走原生频道互通；若房主未安装观战模组，在 Steam 联机房自动切入大厅互通兜底通道，已装本模组的队友仍可实时互发消息，存活玩家看不到。
- **同一客户端**：请勿同时启用 Advanced Features 或 Enhanced Spectator，以免镜头与界面冲突。
- **常见模组协同**：
  - **LethalChinese**：检测到后默认启用中文界面与中文字体。
  - **AntiCheat / QuickerVote / MajorityVote**：右上角返航投票卡自动显示房主一票起飞提示、长按进度百分比及第三方投票附加文本。
  - **SpectateEnemies**：切至观察怪物时自动交还相机控制权，左上目标卡同步展示怪物名、缩放倍率、鬼女孩目标与切回按键提示，并在其菜单打开时暂停本模组热键。
  - **Coroner**：返航结算面板实时同步延迟写入的死因评语并支持换行显示。
  - **CullFactory / FOV Adjust / HostRandomSize / FontUpdate**：自动跳过局部透视窗多余地牢剔除；`F2` 默认实时继承 `FOV Adjust` 视野；平滑适配体型缩放队友；兼容 `FontUpdate` 观战回车聊天。
  - **BetterClock / PikminStyledClock / MoreCompany / OpenBodyCams**：左上角目标卡自动避让常驻及宽幅时钟；第一人称下自动隐藏挡住视线的头饰并保留其他相机模组的隐藏状态。

### 画面与性能

室内 F1 和 F3 使用柔和补光。可在 `[View]` 调整 `DarknessLiftStrength`（默认 `1`，设为 `0` 关闭）。第一人称与原版观战保留游戏自身照明。

在 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` 的 `[View]` 中调整。默认开启局部透视（`LocalReveal`）和边缘柔焦（`ForegroundBlur`）。墙体过厚或角色紧贴门框时，仍可能有短暂遮挡、亮度差异或地面切面。如需降低额外渲染开销，可关闭 `LocalReveal`。关闭 `IndoorCutaway` 会同时停用这两项，恢复实体避障。按 F4 可返回原版观战。

`AutoTrackIndoors` 默认开启，进厂时自动跟拍。手动选过镜头后，本次阵亡期间不再自动接管。`FollowResponse` 可选慢速（0）、标准（1）、快速（2）。

### 灵感来源与致谢

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)**（MIT，作者 `unluckyjori`）：启发了本模组观战卡片的视觉风格、发言状态高亮与返航结算报告的整体呈现思路。
- [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) · Auuueser · GPL-3.0 · 观战聊天改编涉及输入、历史同步、消息显示与协议互通，详见 NOTICE.md。

完整许可、致谢与源码编译说明见 [LICENSE](LICENSE)、[NOTICE.md](NOTICE.md) 和 [BUILD.md](BUILD.md)。

> **AI 辅助开发声明**：本模组的代码、文档与测试均在 AI 辅助下完成，并已勾选 Thunderstore `AI Generated` 标签以供区分。

## English

### Default controls

| Action | Default Input |
|:--|:--|
| Path Tracking / Monitor (Aerial outdoors) | `F1` |
| Teammate First-Person POV | `F2` |
| 12 Cinematic Camera Styles | `F3` |
| Return to Vanilla Spectator Camera | `F4` |
| Switch Tracking Mode / Cinematic Style | `Z` / `X` |
| Temporary Look Offset in Indoor F1 (recenters after ~0.75s) | `Move Mouse` |
| Zoom Camera Distance | `Mouse Wheel` |
| Toggle Living Crew Roster | `Tap Tab` |
| Open Multi-Column Target Picker (click or `1–9`) | `Hold Tab` |
| Vote for Ship to Leave Early | `Hold RMB` |
| Switch Spectated Player | `LMB` (Vanilla) |

F1–F4, Z, X and Tab can be rebound under `[Keys]` in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` (set `None` to disable), and on-screen hints update automatically. Chat and pause menus suspend shortcuts.

### Installation

For **Lethal Company V81 + BepInExPack 5.4.2100**, install `ALAN_TEAM-AdvancedSpectator` through Gale, r2modman or Thunderstore Mod Manager. For manual installation, merge the archive's `BepInEx` folder into the one in your game directory.

### Compatibility

- **Client only**: Cameras, HUD and reports work with just your installation. Vanilla scoring and rewards stay unchanged.
- **Spectator chat**: Works natively with hosts running this mod or Enhanced Spectator, and automatically falls back to a Steam Lobby member-data channel when the host has no spectator mod installed (dead players with this mod can still chat without leaking to living players).
- **On the same client**: Disable Advanced Features and Enhanced Spectator to avoid camera and HUD conflicts.
- **Third-party mod interoperability**:
  - **LethalChinese**: Automatically enables Chinese labels and font support when detected.
  - **AntiCheat / QuickerVote / MajorityVote**: Top-right departure vote card displays host one-vote autopilot notices, live hold progress percentages, and custom vote notes.
  - **SpectateEnemies**: Automatically hands back camera control when spectating enemies, displays the monster name, zoom level, Ghost Girl target and control hints on the top-left card, and pauses hotkeys while its menu is open.
  - **Coroner**: End-of-round report cards stay in sync with late cause-of-death updates and wrap longer notes when space permits.
  - **CullFactory / FOV Adjust / HostRandomSize / FontUpdate**: Marks the local reveal camera with `SkipCulling`, inherits live `FOV Adjust` values in `F2`, adapts follow framing to scaled players, and preserves dead-chat Enter routing with `FontUpdate`.
  - **BetterClock / PikminStyledClock / MoreCompany / OpenBodyCams**: Automatically shifts the top-left card below visible narrow or wide top-left clocks, hides obstructing MoreCompany cosmetics in first-person POV, and preserves external camera hide states.

### Display and performance

`AutoTrackIndoors` starts tracking on entry until you manually select a view for that life. Set `FollowResponse` to slow (0), normal (1) or fast (2).

F1 and F3 use soft indoor fill. Adjust `DarknessLiftStrength` under `[View]` (default `1`, `0` disables it). First-person and vanilla views retain the game's lighting.

Under `[View]` in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg`, local reveal (`LocalReveal`) and edge softness (`ForegroundBlur`) default to on. Thick walls and tight doorways may cause brief occlusion, brightness differences or clipped floors. Disable `LocalReveal` to reduce rendering cost. Disabling `IndoorCutaway` turns off both effects and restores solid camera collision. Press F4 for native spectating.

### Inspiration & Credits

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)** (MIT License, by `unluckyjori`): Inspired the spectator HUD card aesthetics, speaking indicators, and animated end-of-day mission report presentation.
- [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) · Auuueser · GPL-3.0 · Spectator chat adaptation (input, history, display and protocol). See NOTICE.md.

See [LICENSE](LICENSE), [NOTICE.md](NOTICE.md), and [BUILD.md](BUILD.md) for license, attribution, and source build details.

> **AI Disclosure**: This mod's code, documentation, and tests were developed with AI assistance and tagged with `AI Generated` on Thunderstore for transparency.

[完整对应源码与构建说明 · Corresponding source and build files · v1.0.5](https://github.com/AlanCratys/AdvancedSpectator/tree/v1.0.5)
