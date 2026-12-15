<h1 align="center">Advanced Spectator</h1>

<p align="center">
  <img alt="Version 1.0.2" src="https://img.shields.io/badge/Version-1.0.2-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Client-Side" src="https://img.shields.io/badge/Client--Side-Yes-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="GPL-3.0" src="https://img.shields.io/badge/License-GPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>死了也能像看大片一样看队友。</strong><br>
  单画面观战 · 室内外跟拍 · 谁在说话一眼看清 · 观战群聊互通 · 返航动态结算
</p>

---

## 1.0.2 · Advanced Spectator

阵亡后跟着队友进厂，或切到走廊尽头看他们穿过房间。新版减少室内跟拍起伏，远距离传送后平缓接回镜头。遇到遮挡时，局部透视只展示队友周围的区域。

Follow a teammate through the facility or watch from a fixed point down the hall. This update reduces indoor bob, eases back into tracking after teleports and reveals the area around an obstructed player.

**V81 · BepInExPack 5.4.2100 · 客户端 / Client-side** · [更新日志 / Changelog](CHANGELOG.md)

## 镜头对照 / Camera guide

`F1` 跟拍与监视，`F2` 第一人称，`F3` 电影机位，`F4` 原版观战。用 `Z` / `X` 切换当前模式下的机位。

Use `F1` to track or monitor, `F2` for first person, `F3` for cinematic shots and `F4` for vanilla. Cycle views with `Z` / `X`.

### 跟拍与监视 · F1 + Z/X / Tracking and monitor

| 跟拍穿门，镜头跟着转弯 | 机位留在栈桥，队友走远 |
|:--:|:--:|
| ![跟拍穿门，镜头跟着转弯 / Follow the turn through the doorway](assets/readme/travelling-indoor.gif) | ![机位留在栈桥，队友走远 / Hold the catwalk as the player recedes](assets/readme/monitor-indoor.gif) |
| Follow the turn through the doorway | Hold the catwalk as the player recedes |

### 室内遮挡与移动 / Indoor movement

| 局部透视，墙后只显出队友周围（指定墙外机位） | 冲刺回门口，镜头跟过转角 |
|:--:|:--:|
| ![局部透视，墙后只显出队友周围（指定墙外机位） / Reveal around the player from a staged wall-side view](assets/readme/wall-reveal.gif) | ![冲刺回门口，镜头跟过转角 / Follow the sprint back to the exit](assets/readme/sprint.gif) |
| Reveal around the player from a staged wall-side view | Follow the sprint back to the exit |

### 室外与传送 · F1 / Outside and across the entrance

| 从身后拉开，看到峡谷路线 | 进厂传送后，镜头减速落到身后 |
|:--:|:--:|
| ![从身后拉开，看到峡谷路线 / Pull back to show the canyon route](assets/readme/outdoor-track-aerial.gif) | ![进厂传送后，镜头减速落到身后 / Ease back into position after teleporting inside](assets/readme/arrival.gif) |
| Pull back to show the canyon route | Ease back into position after teleporting inside |

### 第一人称与切镜 / First person and switching views

| F2 从队友眼中看峡谷 | F2 第一人称 → F4 原版 → F1 跟拍 |
|:--:|:--:|
| ![F2 从队友眼中看峡谷 / F2 through the player’s eyes](assets/readme/first-person.gif) | ![F2 第一人称 → F4 原版 → F1 跟拍 / F2 POV → F4 vanilla → F1 tracking](assets/readme/cinematic-transitions.gif) |
| F2 through the player’s eyes | F2 POV → F4 vanilla → F1 tracking |

### F3 · 左右对照 / Side tracking

| 02 右侧平移，队友朝画面右侧走 | 03 左侧平移，队友朝画面左侧走 |
|:--:|:--:|
| ![02 右侧平移，队友朝画面右侧走 / Right side, walking right across the frame](assets/readme/film-02.gif) | ![03 左侧平移，队友朝画面左侧走 / Left side, walking left across the frame](assets/readme/film-03.gif) |
| Right side, walking right across the frame | Left side, walking left across the frame |

### F3 · 肩后与正面 / Behind and ahead

| 04 越肩，从右肩旁看前路 | 05 迎面，镜头在队友前方后退 |
|:--:|:--:|
| ![04 越肩，从右肩旁看前路 / Look ahead past the right shoulder](assets/readme/film-04.gif) | ![05 迎面，镜头在队友前方后退 / Retreat ahead of the approaching player](assets/readme/film-05.gif) |
| Look ahead past the right shoulder | Retreat ahead of the approaching player |

### F3 · 远近与高度 / High and low

| 06 升降，从高处逐渐降向队友 | 08 低机位，贴近坡面仰拍 |
|:--:|:--:|
| ![06 升降，从高处逐渐降向队友 / Crane down toward the player](assets/readme/film-06.gif) | ![08 低机位，贴近坡面仰拍 / Look up from near ground level](assets/readme/film-08.gif) |
| Crane down toward the player | Look up from near ground level |

### F3 · 绕行与弧线 / Orbit and arc

| 01 环绕，从后方向侧面绕行 | 10 弧线，向侧面升高并拉远 |
|:--:|:--:|
| ![01 环绕，从后方向侧面绕行 / Orbit from behind toward the side](assets/readme/film-01.gif) | ![10 弧线，向侧面升高并拉远 / Rise and pull away to the side](assets/readme/film-10.gif) |
| Orbit from behind toward the side | Rise and pull away to the side |

### F3 · 俯瞰与推进 / Overhead and push-in

| 07 俯瞰，从上方跟着队友横移 | 09 推拉，队友折返时镜头逐渐靠近 |
|:--:|:--:|
| ![07 俯瞰，从上方跟着队友横移 / Track across the slope from above](assets/readme/film-07.gif) | ![09 推拉，队友折返时镜头逐渐靠近 / Dolly closer as the player turns back](assets/readme/film-09.gif) |
| Track across the slope from above | Dolly closer as the player turns back |

### F3 · 背后跟随 / Rear framing

| 11 闪灵跟拍，背后平视穿过灌木 | 12 居中，背包保持在画面中线 |
|:--:|:--:|
| ![11 闪灵跟拍，背后平视穿过灌木 / Shining follow at backpack height](assets/readme/film-11.gif) | ![12 居中，背包保持在画面中线 / Keep the backpack on the centerline](assets/readme/film-12.gif) |
| Shining follow at backpack height | Keep the backpack on the centerline |

### 观战与返航 / Crew and results

| 阵亡席、群聊与返航投票 | 返航结算，最后盖下评级章 |
|:--:|:--:|
| ![阵亡席、群聊与返航投票 / Spectator roster, chat and departure vote](assets/readme/hud-chat-vote.gif) | ![返航结算，最后盖下评级章 / Round report and final grade stamp](assets/readme/round-report.gif) |
| Spectator roster, chat and departure vote | Round report and final grade stamp |

## 中文介绍

### 室内外跟拍与定点监视

**1.0.2 运镜更新**　室内跟拍会过滤轻微颠簸，经过细管和栏杆时减少来回绕行。队友远距离传送后，镜头从原来的观察方向缓缓起步，在新机位前减速。

- **自动跟拍 & 监控 / 航拍（`F1`）**：无论队友在设施走廊、飞船舱内、开着巡洋舰还是在室外山坡狂奔，镜头都会顺着路线稳稳跟拍，自动绕开柱子、门框、斜坡和树干；按 `Z` / `X` 即可切换为「定点监控 / 室外高空航拍」，世界坐标锚定机位并自动挑选视野最好的高空/墙角机位追踪全场。
- **队友第一人称（`F2`）**：直接切进队友视角感受第一人称压迫感，自动隐藏遮挡视线的帽子、背包等装饰，看队友转头或挥铲子也平稳不晕。
- **室内遮挡处理**（`[View] IndoorCutaway = true`）：观战跟拍、监视和电影机位遇到门框或墙角时平滑移动，按下方设置处理前景。F1 跟拍沿玩家轨迹移动，经过相连房间时利用门洞引导机位。定点监视锁定世界坐标，遮挡持续、过近或超出范围时才重新选位。两者都允许人物在画面内小幅移动，避免镜头追逐每个动作。近处可能看到墙体切面。关闭可恢复原有实体避障。
- **局部透视**（`[View] LocalReveal = true`）：需要开启 IndoorCutaway。发生遮挡时，在观战对象周围以羽化边缘合成一幅 288 × 360 的局部视图，根据脚底投影向下扩展清晰区，保留两侧环境和落脚点。多一台 HDRP 相机会增加渲染开销。关闭后恢复单镜头近裁剪，可能露出墙体切面。
- **局部柔焦**（`[View] ForegroundBlur = true`）：开启室内穿透时，遇到遮挡会柔化角色周围的一圈画面。关闭可保留清晰前景。
- **12 种电影机位（`F3`）**：环绕、左右平移、越肩、迎面、升降、俯瞰、低机位、推拉、弧线、闪灵跟拍、居中 12 种风格随手切换，滚动**鼠标滚轮**就能随时拉近或拉远。
- **视角切换**　用 `F1`–`F4` 在跟拍、第一人称、电影机位和原版观战间切换。机位距离变化较大时，跟拍会延长过渡时间。

### 一眼看清谁在说话、谁还活着（含观战群聊与提前返航投票）

- **左上角当前目标卡**：展示当前正在观战的队友、Steam 头像、场上存活人数与当前镜头模式（已隐藏原版冗余红字提示）；对方开口说话时卡片实时亮起。
- **底部阵亡观众席**：所有阵亡队友一字排开，谁在麦里说话头像条就同步高亮，再也不用猜“刚才谁在叫”。
- **右下角存活名单**：随时掌握还在奋战的队友，`Tab` 一键收起或展开，最多支持 32 人大厅。
- **右上角提前返航投票卡**：与整套黑曜石琥珀风融为一体，长按右键即可平滑拉满进度条，实时显示当前票数和触发状态。

### 阵亡专属观战群聊

- 阵亡后直接按聊天键就能在观战频道里和死掉的队友私聊吐槽，完全不打扰活人。
- **跨模组互通**：即使房间里有人装的是 **Enhanced Spectator**，两边依然可以互相看到观战聊天消息。

### 返航动态结算报告

- 飞船离场后以流畅原生帧率呈现全新返航报告，汇总全员生还 / 阵亡 / 失踪状态、个人评语、回收总额、罚金、经验条和延迟砸下的总评级印章（支持最多 32 人大厅）。
- 仅做展示升级，不修改原版任何评分、奖金或游戏规则。

### 画面与性能

室内 F1 和 F3 使用柔和补光。可在 `[View]` 调整 `DarknessLiftStrength`（默认 `1`，设为 `0` 关闭）。第一人称与原版观战保留游戏自身照明。

在 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` 的 `[View]` 中调整。默认开启局部透视和边缘柔焦。墙体过厚或角色紧贴门框时，仍可能有短暂遮挡、亮度差异或地面切面。如需降低额外渲染开销，可关闭 `LocalReveal`。关闭 `IndoorCutaway` 会同时停用这两项，恢复实体避障。按 F4 可返回原版观战。

`AutoTrackIndoors` 默认开启，进厂时自动跟拍。手动选过镜头后，本次阵亡期间不再自动接管。`FollowResponse` 可选慢速（0）、标准（1）、快速（2）。

### 默认操作

| 操作 | 按键 |
|:--|:--|
| 路径跟拍 / 定点监控（室外航拍） | `F1` |
| 队友第一人称 | `F2` |
| 12 种电影机位 | `F3` |
| 返回原版观战视角 | `F4` |
| 切换监控模式 / 切换电影风格 | `Z` / `X` |
| 拉近 / 拉远观战距离 | `鼠标滚轮` |
| 展开 / 收起存活船员名单 | `Tab` |
| 投票飞船提前返航 | `长按右键` |
| 切换观战目标 | `鼠标左键`（原版操作） |

在 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` 的 `[Keys]` 中可修改 F1–F4、Z、X 和 Tab，设为 `None` 可禁用对应按键。聊天和暂停菜单期间会自动屏蔽快捷键。

### 安装与兼容

- 适用于 **Lethal Company V81** + **BepInExPack 5.4.2100**，推荐使用 **Gale / r2modman / Thunderstore Mod Manager** 一键安装。
- 纯客户端模组，单人安装即可享受全部运镜、界面与结算效果；观战群聊需要房主支持。不同玩家可以分别使用本模组或 Enhanced Spectator。
- 为避免镜头与界面冲突，请不要同时启用 `Advanced Features` 或 `Enhanced Spectator`。
- **生态兼容**：
  - **LethalChinese**：自动识别并默认开启中文界面。
  - **MoreCompany**：第一人称与近距避障时自动隐藏遮挡视线的第三方装饰。
  - **Enhanced Spectator**：观战群聊协议直接互通，混装大厅也能一起聊。

### 灵感来源与致谢

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)**（MIT，作者 `unluckyjori`）：启发了本模组观战卡片的视觉风格、发言状态高亮与返航结算报告的整体呈现思路。
- **[Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator)**（GPL-3.0，作者 `Auuueser`）：启发了观战运镜、监控视角与观战群聊的交互体验；本模组独立实现了与其兼容的观战聊天通信协议，方便混装房间互通消息。
- 本模组采用独立实现的单画面观战与可选局部渲染，不分发任何上游源码、二进制程序集、Shader 或 AssetBundle，亦不代表上游作者的背书或隶属关系。

完整许可、致谢与源码编译说明见 [LICENSE](LICENSE)、[NOTICE.md](NOTICE.md) 和 [BUILD.md](BUILD.md)。

> **AI 辅助开发声明**：本模组的代码、文档与测试均在 AI 辅助下独立完成，并已勾选 Thunderstore `AI Generated` 标签以供区分。

## English

### Smooth Spectating Indoors & Outdoors

**New in 1.0.2** · Indoor tracking filters small vertical bumps and avoids unnecessary detours around slender pipes and rails. After a long teleport, the camera keeps its previous viewing direction and eases into the new shot.

- **Auto-Tracking & Monitor / Aerial (`F1`)**: Follow teammates smoothly through facility corridors, inside the ship, in vehicles, or across open moons. The camera automatically dodges pillars, doorframes, slopes, and trees instead of clipping into walls. Press `Z` / `X` to switch to world-anchored surveillance indoors or high-angle aerial framing outdoors.
- **Teammate First-Person (`F2`)**: Step straight into your teammate's visor. Hats, backpacks, and other cosmetics that would block the lens are hidden cleanly, and sudden remote camera jolts are smoothed out.
- **Indoor cutaway** (`[View] IndoorCutaway = true`): Tracking, monitor and film shots glide through foreground obstructions. F1 tracking follows the trail with doorway guidance. Monitor stations stay fixed in world space until sustained occlusion or distance requires a move. Both modes allow small movements within the frame before correcting aim. Nearby surfaces can show cut edges. Disable to restore solid camera collision.
- **Local reveal** (`[View] LocalReveal = true`): With IndoorCutaway enabled, an occlusion activates a cropped 288 × 360 HDRP view that includes the ground under the player and fades into the surrounding walls. Disable for single-camera near clipping on slower GPUs.
- **Foreground softness** (`[View] ForegroundBlur = true`): Indoor cutaway softens a feathered band around the subject during occlusion. Disable for a sharp foreground.
- **12 Cinematic Views (`F3`)**: Cycle through Orbit, Truck Left/Right, Shoulder, Lead, Crane, Aerial, Low Angle, Dolly, Arc, Shining Follow, and Center shots, and use the **Mouse Wheel** anytime to zoom closer or further out.
- **Camera transitions** · Use `F1`–`F4` to switch between tracking, POV, film and vanilla views. F1 allows extra time for longer camera moves.

### Clear, Unified Spectator HUD

- **Top-Left Target Plate**: Shows who you are watching, their Steam avatar, how many crewmates remain alive, and your active camera mode (with redundant vanilla red header hidden)—lighting up as they speak.
- **Bottom Dead Audience Bar**: Lists every fallen teammate and highlights whoever is talking in real time.
- **Bottom-Right Living Crew Roster**: Keep track of everyone still alive (up to 32 players), toggled anytime with `Tab`.
- **Top-Right Vote-to-Leave Card**: Restyled to match the HUD with a smooth hold-RMB progress bar and live vote counter while keeping vanilla voting intact.

### Spectator-Only Chat (Cross-Mod Compatible)

- Chat privately with fallen teammates while waiting for the round to finish without disturbing living players.
- **Works with Enhanced Spectator**: Players using `AdvancedSpectator` and `Enhanced Spectator` in the same lobby can exchange spectator chat seamlessly.

### Native-FPS Animated Mission Report

- At the end of each day, review survival status, employee notes, salvage total, fines, XP progress, and a timed grade stamp over a smooth native-FPS live background (supports up to 32 players, without altering vanilla scoring or rewards).

### Display and performance

`AutoTrackIndoors` starts tracking on entry until you manually select a view for that life. Set `FollowResponse` to slow (0), normal (1) or fast (2).

F1 and F3 use soft indoor fill. Adjust `DarknessLiftStrength` under `[View]` (default `1`, `0` disables it). First-person and vanilla views retain the game's lighting.

Under `[View]` in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg`, local reveal and edge softness default to on. Thick walls and tight doorways may cause brief occlusion, brightness differences or clipped floors. Disable `LocalReveal` to reduce rendering cost. Disabling `IndoorCutaway` turns off both effects and restores solid camera collision. Press F4 for native spectating.

### Controls

| Action | Default Input |
|:--|:--|
| Path Tracking / Monitor (Aerial outdoors) | `F1` |
| Teammate First-Person POV | `F2` |
| 12 Cinematic Camera Styles | `F3` |
| Return to Vanilla Spectator Camera | `F4` |
| Switch Tracking Mode / Cinematic Style | `Z` / `X` |
| Zoom Camera Distance | `Mouse Wheel` |
| Toggle Living Crew Roster | `Tab` |
| Vote for Ship to Leave Early | `Hold RMB` |
| Switch Spectated Player | `LMB` (Vanilla) |

F1–F4, Z, X and Tab can be rebound under `[Keys]` in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` (set `None` to disable), and on-screen hints update automatically. Chat and pause menus suspend shortcuts.

### Installation & Compatibility

- For **Lethal Company V81** with **BepInExPack 5.4.2100**. Install with **Gale / r2modman / Thunderstore Mod Manager** or extract into `BepInEx/`.
- Client-side for all cameras, HUD, and reports; spectator chat works whenever the host runs `AdvancedSpectator` or `Enhanced Spectator`.
- To avoid camera/HUD overlap, do not run alongside `Advanced Features` or `Enhanced Spectator`.
- **Works nicely with**: `LethalChinese` (auto-enables Chinese UI), `MoreCompany` (hides blocking cosmetics in POV), and `Enhanced Spectator` (cross-compatible spectator chat).

### Inspiration & Credits

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)** (MIT License, by `unluckyjori`): Inspired the spectator HUD card aesthetics, speaking indicators, and animated end-of-day mission report presentation.
- **[Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator)** (GPL-3.0, by `Auuueser`): Inspired the camera tracking, monitoring, and spectator chat experience; this mod independently implements wire-compatible spectator chat messaging so mixed lobbies can chat together.
- This project is an independent single-view implementation with optional local rendering. No upstream source files, binaries, shaders, or AssetBundles are distributed, and no affiliation or endorsement is implied.

See [LICENSE](LICENSE), [NOTICE.md](NOTICE.md), and [BUILD.md](BUILD.md) for license, attribution, and source build details.

> **AI Disclosure**: This mod's code, documentation, and tests were independently developed with AI assistance and tagged with `AI Generated` on Thunderstore for transparency.
