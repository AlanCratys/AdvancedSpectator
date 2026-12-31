<h1 align="center">Advanced Spectator</h1>

<p align="center">
  <img alt="Version 1.0.6" src="https://img.shields.io/badge/Version-1.0.6-E35B18?style=flat-square&labelColor=24282C">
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

## 1.0.6 · Advanced Spectator

阵亡后不再干等——用丝滑跟拍或监控视角陪队友进厂，随时切队友第一人称、12 种电影机位或长按 `Tab` 秒切目标，还能在阵亡专属群聊吐槽、查看动态返航结算报告。按 `F4` 随时回到原版观战。

Turn waiting after death into the best seat on the moon. Follow teammates smoothly through dark corridors, switch to CCTV monitors, first-person POV, or 12 cinematic shots, pick targets fast by holding `Tab`, chat with dead teammates, and view animated end-of-day reports—or press `F4` anytime for vanilla spectating.

| 谁需要安装？ / Who needs to install? | 实际体验 / What you get |
|:--|:--|
| **仅自己安装 / Client-only** | 全部观战镜头、观战 HUD、选人面板、动态返航结算直接生效，不影响原版计分与奖励。<br>Full cameras, HUD, target picker, and round reports work solo without affecting vanilla scoring. |
| **多人阵亡群聊 / Dead spectator chat** | 房主装了本模组或 Enhanced Spectator 直接互通；即使房主是纯原版，Steam 房间里已装本模组的阵亡队友也能自动互通群聊（存活队友看不到）。<br>Works natively with modded hosts, and automatically uses a Steam Lobby fallback so dead modded teammates can still chat under a vanilla host (hidden from living crew). |
| **同机冲突提醒 / Same-PC conflicts** | 请停用 **Advanced Features** 与 **Enhanced Spectator**，避免镜头与界面重叠。<br>Disable **Advanced Features** and **Enhanced Spectator** on the same client. |

### 观战界面、选人面板与返航结算 / Spectator HUD, Target Picker & Round Report

发言时头像自动亮起，短按 `Tab` 展开/收起存活名单，长按 `Tab` 弹出多列选人面板（鼠标点选或按 `1–9` 直切，大房找人超省心），长按右键投票飞船提前返航。动态返航结算展示原版评语、废料总值、罚款与经验，最多支持 48 人大房。

Speaking teammates light up automatically. Tap `Tab` to toggle the living roster, hold `Tab` to open a quick multi-column target picker (click or press `1–9`), and hold RMB to vote for early takeoff. The animated round report displays vanilla notes, scrap value, fines, and XP for lobbies up to 48 players.

| 阵亡席、群聊与返航投票 | 返航结算，最后盖下评级章 |
|:--:|:--:|
| ![阵亡席、群聊与返航投票 / Spectator roster, chat and departure vote](assets/readme/hud-chat-vote.gif) | ![返航结算，最后盖下评级章 / Round report and final grade stamp](assets/readme/round-report.gif) |
| Spectator roster, chat and departure vote | Round report and final grade stamp |

### F1 · 跟拍与定点监视 / Tracking and Fixed Monitor

用 `Z` / `X` 在跟拍与监控之间切换。跟拍沿着队友走过的路线顺滑穿门转弯；定点监视会提前落位在队友前方走廊或下一间房的高位斜角，视野被持续遮挡或队友走远后才稳稳换位。

Switch between Tracking and Monitor with `Z` / `X`. Tracking glides along your teammate's path through doors and turns. Fixed Monitor picks a steady high-angle vantage ahead along the upcoming corridor or next room, only relocating cleanly when your view stays blocked or they move out of range.

| 跟拍穿门，镜头跟着转弯 | 机位留在栈桥，队友走远 |
|:--:|:--:|
| ![跟拍穿门，镜头跟着转弯 / Follow the turn through the doorway](assets/readme/travelling-indoor.gif) | ![机位留在栈桥，队友走远 / Hold the catwalk as the player recedes](assets/readme/monitor-indoor.gif) |
| Follow the turn through the doorway | Hold the catwalk as the player recedes |

### 室内遮挡与丝滑跟拍 / Smooth Indoor Tracking & Wall Fallback

室内 F1 跟拍会自动过滤原地细微晃动、停步自然归中且急停折返不甩头，在楼梯间和矿井里主动避开护栏和铁丝网、不会钻到金属格栅下方。观战时动一下鼠标就能临时环顾四周，松手约 0.75 秒后平滑回正；仅在急转弯被实墙瞬间遮挡时才自动触发局部透视作为兜底。

Indoor F1 tracking filters out small footstep wobble, recenters cleanly when teammates stop without whipping around on sharp turns, and steers clear of stairwell railings and mineshaft fences instead of clipping under metal grating. Move your mouse anytime to peek around temporarily (it smoothly recenters after ~0.75s idle). Local wall cutaway only kicks in briefly if a solid wall momentarily blocks your view.

| 局部透视，墙后只显出队友周围（指定墙外机位） | 冲刺回门口，镜头跟过转角 |
|:--:|:--:|
| ![局部透视，墙后只显出队友周围（指定墙外机位） / Reveal around the player from a staged wall-side view](assets/readme/wall-reveal.gif) | ![冲刺回门口，镜头跟过转角 / Follow the sprint back to the exit](assets/readme/sprint.gif) |
| Reveal around the player from a staged wall-side view | Follow the sprint back to the exit |

### 室外航拍与进出传送 · F1 / Outdoor Aerial & Entrance Transitions

在室外按 `Z` / `X` 可切换广角航拍，把队友的撤离路线尽收眼底；进出设施大门传送后，跟拍镜头沿原视角方向平滑衔接落位，不再突兀跳切。

Outdoors, press `Z` / `X` for an aerial view that frames the route back to the ship. After teleporting through facility entrances, the camera keeps your viewing direction and eases smoothly back into place without jarring snaps.

| 从身后拉开，看到峡谷路线 | 进厂传送后，镜头减速落到身后 |
|:--:|:--:|
| ![从身后拉开，看到峡谷路线 / Pull back to show the canyon route](assets/readme/outdoor-track-aerial.gif) | ![进厂传送后，镜头减速落到身后 / Ease back into position after teleporting inside](assets/readme/arrival.gif) |
| Pull back to show the canyon route | Ease back into position after teleporting inside |

### F2 · 队友第一人称 / Teammate POV

直接从队友的视角感受惊险瞬间，自动隐藏挡住镜头的头饰，并柔化远端视角的剧烈抖动（装有 `FOV Adjust` 时默认实时继承你的自定义视野角）。

Watch right through your teammate's eyes with obstructing cosmetics hidden and sudden head jolts smoothed out. Automatically matches your live `FOV Adjust` setting when installed.

| F2 从队友眼中看峡谷 | F2 第一人称 → F4 原版 → F1 跟拍 |
|:--:|:--:|
| ![F2 从队友眼中看峡谷 / F2 through the player’s eyes](assets/readme/first-person.gif) | ![F2 第一人称 → F4 原版 → F1 跟拍 / F2 POV → F4 vanilla → F1 tracking](assets/readme/cinematic-transitions.gif) |
| F2 through the player’s eyes | F2 POV → F4 vanilla → F1 tracking |

### F3 · 12 种电影机位 / 12 Cinematic Shots

按 `F3` 进入电影模式，用 `Z` / `X` 切换 12 种运镜风格，滚轮随时调节远近距离。

Press `F3` for cinematic mode, cycle through all 12 framing styles with `Z` / `X`, and scroll the mouse wheel to zoom.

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

---

## 中文

### 快捷操作

| 操作 | 默认按键 |
|:--|:--|
| 路径跟拍 / 定点监视（室外切换航拍） | `F1` |
| 队友第一人称视角 | `F2` |
| 12 种电影机位 | `F3` |
| 返回游戏原版观战 | `F4` |
| 切换 F1 模式 / 切换 F3 电影机位 | `Z` / `X` |
| 室内 F1 临时环顾（松手约 0.75 秒自动回正） | `移动鼠标` |
| 拉近 / 拉远镜头距离 | `鼠标滚轮` |
| 展开 / 收起存活船员名单 | `短按 Tab` |
| 打开多列选人面板（左键点击或按 `1–9` 直切目标） | `长按 Tab` |
| 投票飞船提前返航 | `长按右键` |
| 切换下一位观战目标 | `鼠标左键`（原版） |

打字聊天或打开暂停菜单时，所有快捷键都会自动屏蔽，不会误触。

### 局内调参与原生中英文检测

模组内置**原生中英文自动检测**：会自动识别已安装的 `LethalChinese` 与当前系统语言，中文环境下配置文件与局内设置菜单全中文展示，英文环境全英文展示（也可在 `[View] Chinese` 手动切换；若未安装中文字体，观战 HUD 会自动回退英文避免方块乱码）。

安装 **LethalConfig** 后，全部 22 项设置会自动归类为「`01 观战视图`」「`02 观战聊天`」与默认折叠的「`03 按键绑定`」三个清爽抽屉（不装 `LethalConfig` 也可正常运行），绝大多数设置（镜头开关、补光亮度、跟拍速度、第一人称 FOV、局部透视与全部快捷键）都可在游戏内**即时修改生效**，无需重启；也可手动编辑 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg`（按键设为 `None` 可禁用，界面按键提示会同步更新）。

- **设施里太暗看不清？** 在 `[View]` 调高 `DarknessLiftStrength`（默认 `1.0`，范围 `0–2.5`，设为 `0` 关闭补光）；F2 第一人称与原版观战默认保持游戏原汁原味的照明。
- **想省一点渲染性能？** 默认开启局部透视（`LocalReveal`）和边缘柔焦（`ForegroundBlur`），且仅在墙体瞬间挡住队友时才介入。低配电脑可关闭 `LocalReveal` 降低开销，或关闭 `IndoorCutaway` 恢复纯实体碰撞避障。
- **习惯自己决定什么时候切跟拍？** `AutoTrackIndoors` 默认开启，队友进厂时自动切入 F1 跟拍；你只要在本次阵亡期间手动切过镜头，它就不会再自动抢镜头。也可关闭它全程手动控制。
- **镜头转得太慢或太急？** 调整 `FollowResponse`：`0` 慢速稳重、`1` 标准（默认）、`2` 快速紧跟。

### 安装与兼容

适用于 **Lethal Company V81 + BepInExPack 5.4.2100**。推荐直接通过 Gale、r2modman 或 Thunderstore Mod Manager 安装 `ALAN_TEAM-AdvancedSpectator`。

- **同机停用同类模组**：请勿同时启用 `Advanced Features` 或 `Enhanced Spectator`，避免镜头与观战 HUD 冲突。
- **常见模组开箱兼容**：
  - **LethalChinese / 原生中英文检测**：自动识别 `LethalChinese` 与系统语言并输出纯中文或纯英文配置与菜单，配合中文字体直接显示简体中文观战 HUD。
  - **AntiCheat / QuickerVote / MajorityVote**：右上角投票卡自动显示房主一票起飞提示、长按进度百分比及第三方投票附加文本。
  - **SpectateEnemies**：切去观察怪物时自动交出相机控制权，左上目标卡自动显示怪物名、缩放倍率、鬼女孩目标与返回提示，打开其菜单时自动暂停快捷键。
  - **Coroner**：返航结算面板实时同步死因评语并支持换行显示。
  - **CullFactory / FOV Adjust / HostRandomSize / FontUpdate**：配合 `CullFactory` 透视时不丢房间墙体；`F2` 默认实时继承 `FOV Adjust` 视野；平滑适配缩小/放大的队友体型；兼容 `FontUpdate` 观战回车聊天。
  - **BetterClock / PikminStyledClock / MoreCompany / OpenBodyCams**：左上角目标卡自动避开常驻及宽幅时钟；第一人称自动隐藏遮挡视线的头饰，不破坏其他相机模组的隐藏状态。

### 灵感来源与致谢

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)**（MIT，作者 `unluckyjori`）：启发了本模组观战卡片的视觉风格、发言状态高亮与返航结算报告的整体呈现思路。
- [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) · Auuueser · GPL-3.0 · 观战聊天改编涉及输入、历史同步、消息显示与协议互通，详见 NOTICE.md。

完整许可、致谢与源码编译说明见 [LICENSE](LICENSE)、[NOTICE.md](NOTICE.md) 和 [BUILD.md](BUILD.md)。

> **AI 辅助开发声明**：本模组的代码、文档与测试均在 AI 辅助下完成，并已勾选 Thunderstore `AI Generated` 标签以供区分。

---

## English

### Controls

| Action | Default Input |
|:--|:--|
| Path Tracking / Fixed Monitor (Aerial outdoors) | `F1` |
| Teammate First-Person POV | `F2` |
| 12 Cinematic Camera Styles | `F3` |
| Return to Vanilla Spectator Camera | `F4` |
| Switch F1 Mode / Cycle F3 Cinematic Shot | `Z` / `X` |
| Temporary Look Offset in Indoor F1 (recenters after ~0.75s) | `Move Mouse` |
| Zoom Camera Distance | `Mouse Wheel` |
| Toggle Living Crew Roster | `Tap Tab` |
| Open Multi-Column Target Picker (click or press `1–9`) | `Hold Tab` |
| Vote for Ship to Leave Early | `Hold RMB` |
| Switch Spectated Player | `LMB` (Vanilla) |

Shortcuts pause automatically while chatting or in the pause menu.

### In-Game Tuning & Native Language Auto-Detection

The mod includes **native CN/EN language auto-detection**: it automatically detects `LethalChinese` and your OS/system language so `.cfg` comments and in-game settings render in pure English or pure Chinese (you can still override `[View] Chinese` anytime, and HUD labels automatically fall back to English if no CJK font is installed).

With **LethalConfig** installed (optional, zero hard dependency), all 22 settings are neatly organized into `01 Spectator View`, `02 Spectator Chat`, and a default-collapsed `03 Keybinds` drawer. Almost every option—camera toggles, indoor visibility fill, follow speed, F2 FOV, wall cutaway, and all hotkeys—updates **live in-game without restarting** (language and Steam avatars apply on next lobby/restart). You can also edit `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` directly (set any key to `None` to disable it; HUD hints update automatically).

- **Too dark inside facilities?** Adjust `DarknessLiftStrength` under `[View]` (default `1.0`, range `0–2.5`, set `0` to turn off). F2 POV and vanilla spectating keep original game lighting.
- **Want extra FPS on lower-end GPUs?** Local wall reveal (`LocalReveal`) and soft edges (`ForegroundBlur`) only activate briefly when a wall blocks your view. Disable `LocalReveal` for lighter rendering, or turn off `IndoorCutaway` to use strict solid camera collision.
- **Prefer manual camera switching?** `AutoTrackIndoors` starts F1 tracking when your teammate enters the facility, and stops taking over for the rest of that death once you pick a mode manually. Disable it if you never want auto-switching.
- **Want snappier or lazier tracking?** Change `FollowResponse` to `0` (Slow), `1` (Normal, default), or `2` (Fast).

### Installation & Compatibility

Built for **Lethal Company V81 + BepInExPack 5.4.2100**. Install `ALAN_TEAM-AdvancedSpectator` via Gale, r2modman, or Thunderstore Mod Manager.

- **Avoid duplicate spectator mods**: Disable `Advanced Features` and `Enhanced Spectator` on the same client.
- **Plays nicely with popular mods**:
  - **LethalChinese & Native Language Detection**: Auto-detects `LethalChinese` and OS locale for clean single-language configs and menus, and renders Simplified Chinese HUD labels when a compatible font is present.
  - **AntiCheat / QuickerVote / MajorityVote**: Top-right vote card shows host one-vote autopilot banners, live hold progress percentages, and custom vote notes.
  - **SpectateEnemies**: Smoothly yields camera control when spectating monsters, shows the enemy name, zoom level, Ghost Girl target, and return hints on the top-left card, and pauses hotkeys while its menu is open.
  - **Coroner**: End-of-round reports pick up delayed cause-of-death notes and wrap longer text cleanly.
  - **CullFactory / FOV Adjust / HostRandomSize / FontUpdate**: Keeps rooms visible through local wall cutaways with `CullFactory`, inherits live `FOV Adjust` values in `F2`, adapts camera framing for resized teammates, and keeps dead-chat Enter submission working with `FontUpdate`.
  - **BetterClock / PikminStyledClock / MoreCompany / OpenBodyCams**: Automatically shifts the top-left card clear of visible narrow or wide clocks, hides obstructing head cosmetics in first-person POV, and respects other camera mods' visibility states.

### Inspiration & Credits

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)** (MIT License, by `unluckyjori`): Inspired the spectator HUD card aesthetics, speaking indicators, and animated end-of-day mission report presentation.
- [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) · Auuueser · GPL-3.0 · Spectator chat adaptation (input, history, display and protocol). See NOTICE.md.

See [LICENSE](LICENSE), [NOTICE.md](NOTICE.md), and [BUILD.md](BUILD.md) for license, attribution, and source build details.

> **AI Disclosure**: This mod's code, documentation, and tests were developed with AI assistance and tagged with `AI Generated` on Thunderstore for transparency.

[完整对应源码与构建说明 · Corresponding source and build files · v1.0.6](https://github.com/AlanCratys/AdvancedSpectator/tree/v1.0.6)
