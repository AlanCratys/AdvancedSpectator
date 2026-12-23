# Attribution & Upstream Notices

Copyright 2026 ALAN_TEAM. Original code and generated icon are licensed under GPL-3.0-only. See LICENSE.

This implementation, its documentation, and its tests were created with AI assistance and are tagged as `AI Generated` on Thunderstore.

## 上游版权及修改说明 · GPL-3.0

Enhanced Spectator 0.4.6 — Auuueser 及其贡献者保留上游版权。https://github.com/Auuueser/Enhanced-Spectator

- **观战聊天改编（1.0.3 起）**：ALAN_TEAM 于 2026-12-15 在 AdvancedSpectator 中调整并集成观战聊天，相关部分按基于 Enhanced Spectator 的改编处理。范围包括聊天输入与焦点处理、历史消息同步、消息展示及 `EnhancedSpectator.Social.V1` 协议互通。`Chat.cs` 与 `ChatProtocol.cs` 将这些功能接入单视角观战 HUD 和本模组的主客机消息通道。2026-12-20 补充归属与修改说明。
- **1.0.4 运镜与界面设计参考（2026-12-24）**：`1.0.4` 的室内跟拍与监视重构对照研究了 Auuueser / Enhanced Spectator 0.4.6（GPL-3.0）中的遮挡宽限、机位保持、有序足迹地面高度带、停驻豁量与微震过滤、左上时钟避让及护栏碰撞层感知等设计思路，并结合 Unity Cinemachine 三区死区/软区云台实践，由 ALAN_TEAM 在 `IndoorDirector.cs`、`MotionAxis.cs`、`Rig.cs`、`Shots.cs`、`UiCompat.cs`、`ModCompat.cs` 与 `Panel.cs` 中自行编写实现，未复制或导入上游运镜源码。

本组件采用 GNU GPL 第 3 版，全文见 LICENSE，不提供担保。上游作者未为本项目背书。

Enhanced Spectator 0.4.6 by Auuueser and contributors retains its upstream copyright.
- On 2026-12-15 ALAN_TEAM adapted spectator chat input, focus, history, display and protocol integration in `Chat.cs` and `ChatProtocol.cs` (attribution clarified 2026-12-20).
- In 1.0.4 (2026-12-24), the indoor tracking, monitor pacing, ordered-trail ground-band, hold/micro-bob filtering, top-left clock avoidance, and railing sight-awareness redesigns were informed by Enhanced Spectator 0.4.6 (GPL-3.0, by Auuueser) and Cinemachine 3-zone framing practices; ALAN_TEAM authored the implementations in `IndoorDirector.cs`, `MotionAxis.cs`, `Rig.cs`, `Shots.cs`, `UiCompat.cs`, `ModCompat.cs`, and `Panel.cs` without copying upstream camera source files.
This modified work is available under GNU GPL version 3. Retain LICENSE, this notice and the corresponding source directions in repackaged copies.

## Design Inspiration & Interoperability

- [Advanced Features](https://github.com/unluckyjori/Advanced-Features) (MIT License, by unluckyjori) and [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) (GPL-3.0, by Auuueser) informed the spectator HUD visual language and interaction design.
- Optional runtime UI interoperability supports third-party vote text (e.g., AntiCheat, QuickerVote), external spectator targets (e.g., SpectateEnemies), late round-report notes (e.g., Coroner), top-left clock HUDs (e.g., BetterClock), and MoreCompany cosmetics without bundling or linking against those mods.
- The optional local reveal uses a second cropped HDRP view. [HDRP Custom Passes](https://github.com/alelievr/HDRP-Custom-Passes) informed the separation of visibility and edge softness.

## Runtime & Third-Party Trademarks

Lethal Company, Unity, DunGen, Steam, BepInEx, and Harmony remain the property of their respective authors. This package links only against the locally installed runtime and reads game state and Steam avatars at runtime.

Corresponding source for 1.0.4 (free download via Code → Download ZIP)
https://github.com/AlanCratys/AdvancedSpectator/tree/v1.0.4
