<h1 align="center">Advanced Spectator</h1>

<p align="center">
  <img alt="Version 1.0.1" src="https://img.shields.io/badge/Version-1.0.1-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Client-Side" src="https://img.shields.io/badge/Client--Side-Yes-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="GPL-3.0" src="https://img.shields.io/badge/License-GPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>死了也能像看大片一样看队友。</strong><br>
  轻量单镜头 · 室内外丝滑运镜 · 谁在说话一眼看清 · 观战群聊互通 · 返航动态结算
</p>

---

<details open>
<summary><strong>中文介绍</strong></summary>

### 室内外流畅运镜，不再撞墙黑屏

- **自动跟拍 & 监控 / 航拍（`F1`）**：无论队友在设施走廊、飞船舱内、开着巡洋舰还是在室外山坡狂奔，镜头都会顺着路线稳稳跟拍，自动绕开柱子、门框、斜坡和树干；按 `Z` / `X` 即可切换为「定点监控 / 室外高空航拍」，自动挑选视野最好的机位俯瞰全场。
- **队友第一人称（`F2`）**：直接切进队友视角感受第一人称压迫感，自动隐藏遮挡视线的帽子、背包等装饰，看队友转头或挥铲子也平稳不晕。
- **12 种电影机位（`F3`）**：环绕、左右平移、越肩、迎面、升降、俯瞰、低机位、推拉、弧线、长距跟拍、居中 12 种风格随手切换，滚动**鼠标滚轮**就能随时拉近或拉远。
- **全视角丝滑切镜**：无论在 `F1`–`F4` 之间切换、换电影风格，还是在第一人称与第三人称之间来回切，镜头都会沿弧线平滑推进或拉出，告别生硬跳切和头模穿帮。

### 一眼看清谁在说话、谁还活着

- **左上角当前目标卡**：展示当前正在观战的队友、Steam 头像、场上存活人数与当前镜头模式；对方开口说话时卡片实时亮起。
- **底部阵亡观众席**：所有阵亡队友一字排开，谁在麦里说话头像条就同步高亮，再也不用猜“刚才谁在叫”。
- **右下角存活名单**：随时掌握还在奋战的队友，`Tab` 一键收起或展开，最多支持 32 人大厅。
- **右上角提前返航投票卡**：与整套黑曜石琥珀风融为一体，长按右键即可平滑拉满进度条，实时显示当前票数和触发状态。

### 阵亡专属观战群聊

- 阵亡后直接按聊天键就能在观战频道里和死掉的队友私聊吐槽，完全不打扰活人。
- **跨模组互通**：即使房间里有人装的是 **Enhanced Spectator**，两边依然可以互相看到观战聊天消息。

### 返航动态结算报告

- 飞船离场后以流畅原生帧率呈现全新返航报告，汇总全员生还 / 阵亡 / 失踪状态、个人评语、回收总额、罚金、经验条和延迟砸下的总评级印章（支持最多 32 人大厅）。
- 仅做展示升级，不修改原版任何评分、奖金或游戏规则。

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

所有快捷键都可在 `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` 的 `[Keys]` 中自由修改（填 `None` 可禁用），界面提示会自动同步。聊天和暂停菜单期间会自动屏蔽快捷键。

### 安装与兼容

- 适用于 **Lethal Company V81** + **BepInExPack 5.4.2100**，推荐使用 **Gale / r2modman / Thunderstore Mod Manager** 一键安装。
- 纯客户端模组，单人安装即可享受全部运镜、界面与结算效果；观战群聊建议房主与队友一起安装（或与 Enhanced Spectator 混装）。
- 为避免镜头与界面冲突，请不要同时启用 `Advanced Features` 或 `Enhanced Spectator`。
- **生态兼容**：
  - **LethalChinese**：自动识别并默认开启中文界面。
  - **MoreCompany**：第一人称与近距避障时自动隐藏遮挡视线的第三方装饰。
  - **Enhanced Spectator**：观战群聊协议直接互通，混装大厅也能一起聊。

### 灵感来源与致谢

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)**（MIT，作者 `unluckyjori`）：启发了本模组观战卡片的视觉风格、发言状态高亮与返航结算报告的整体呈现思路。
- **[Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator)**（GPL-3.0，作者 `Auuueser`）：启发了观战运镜、监控视角与观战群聊的交互体验；本模组独立实现了与其兼容的观战聊天通信协议，方便混装房间互通消息。
- 本模组为独立的单镜头轻量化重写实现，不分发任何上游源码、二进制程序集、Shader 或 AssetBundle，亦不代表上游作者的背书或隶属关系。

完整许可、致谢与源码编译说明见 [LICENSE](LICENSE)、[NOTICE.md](NOTICE.md) 和 [BUILD.md](BUILD.md)。

> **AI 辅助开发声明**：本模组的代码、文档与测试均在 AI 辅助下独立完成，并已勾选 Thunderstore `AI Generated` 标签以供区分。

</details>

<details>
<summary><strong>English</strong></summary>

### Smooth Spectating Indoors & Outdoors

- **Auto-Tracking & Monitor / Aerial (`F1`)**: Follow teammates smoothly through facility corridors, inside the ship, in vehicles, or across open moons. The camera automatically dodges pillars, doorframes, slopes, and trees instead of clipping into walls. Press `Z` / `X` to switch to smart fixed surveillance indoors or high-angle aerial framing outdoors.
- **Teammate First-Person (`F2`)**: Step straight into your teammate's visor. Hats, backpacks, and other cosmetics that would block the lens are hidden cleanly, and sudden remote camera jolts are smoothed out.
- **12 Cinematic Views (`F3`)**: Cycle through Orbit, Truck Left/Right, Shoulder, Lead, Crane, Aerial, Low Angle, Dolly, Arc, Long Follow, and Center shots, and use the **Mouse Wheel** anytime to zoom closer or further out.
- **Silky Transitions Everywhere**: Switching across `F1`–`F4`, cycling styles with `Z` / `X`, or moving between 1st-person and 3rd-person smoothly glides along an arc around the player—no jarring cuts, no helmet-interior clipping, and no floating arms.

### Clear, Unified Spectator HUD

- **Top-Left Target Plate**: Shows who you are watching, their Steam avatar, how many crewmates remain alive, and your active camera mode—lighting up as they speak.
- **Bottom Dead Audience Bar**: Lists every fallen teammate and highlights whoever is talking in real time.
- **Bottom-Right Living Crew Roster**: Keep track of everyone still alive (up to 32 players), toggled anytime with `Tab`.
- **Top-Right Vote-to-Leave Card**: Restyled to match the HUD with a smooth hold-RMB progress bar and live vote counter while keeping vanilla voting intact.

### Spectator-Only Chat (Cross-Mod Compatible)

- Chat privately with fallen teammates while waiting for the round to finish without disturbing living players.
- **Works with Enhanced Spectator**: Players using `AdvancedSpectator` and `Enhanced Spectator` in the same lobby can exchange spectator chat seamlessly.

### Native-FPS Animated Mission Report

- At the end of each day, review survival status, employee notes, salvage total, fines, XP progress, and a timed grade stamp over a smooth native-FPS live background (supports up to 32 players, without altering vanilla scoring or rewards).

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

Every shortcut can be rebound under `[Keys]` in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg` (set `None` to disable), and on-screen hints update automatically. Chat and pause menus suspend shortcuts.

### Installation & Compatibility

- For **Lethal Company V81** with **BepInExPack 5.4.2100**. Install with **Gale / r2modman / Thunderstore Mod Manager** or extract into `BepInEx/`.
- Client-side for all cameras, HUD, and reports; spectator chat works whenever the host runs `AdvancedSpectator` or `Enhanced Spectator`.
- To avoid camera/HUD overlap, do not run alongside `Advanced Features` or `Enhanced Spectator`.
- **Works nicely with**: `LethalChinese` (auto-enables Chinese UI), `MoreCompany` (hides blocking cosmetics in POV), and `Enhanced Spectator` (cross-compatible spectator chat).

### Inspiration & Credits

- **[Advanced Features](https://github.com/unluckyjori/Advanced-Features)** (MIT License, by `unluckyjori`): Inspired the spectator HUD card aesthetics, speaking indicators, and animated end-of-day mission report presentation.
- **[Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator)** (GPL-3.0, by `Auuueser`): Inspired the camera tracking, monitoring, and spectator chat experience; this mod independently implements wire-compatible spectator chat messaging so mixed lobbies can chat together.
- This project is an independent single-camera implementation. No upstream source files, binaries, shaders, or AssetBundles are distributed, and no affiliation or endorsement is implied.

See [LICENSE](LICENSE), [NOTICE.md](NOTICE.md), and [BUILD.md](BUILD.md) for license, attribution, and source build details.

> **AI Disclosure**: This mod's code, documentation, and tests were independently developed with AI assistance and tagged with `AI Generated` on Thunderstore for transparency.

</details>
