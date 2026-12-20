## 上游版权及修改说明 · GPL-3.0
Enhanced Spectator 0.4.6 — Auuueser 及其贡献者保留上游版权。https://github.com/Auuueser/Enhanced-Spectator
ALAN_TEAM 于 2026-12-15 在 AdvancedSpectator 中调整并集成观战聊天，相关部分按基于 Enhanced Spectator 的改编处理。范围包括聊天输入与焦点处理、历史消息同步、消息展示及 EnhancedSpectator.Social.V1 协议互通。Chat.cs 与 ChatProtocol.cs 将这些功能接入单视角观战 HUD 和本模组的主客机消息通道。2026-12-17 发布 1.0.3，2026-12-20 补充归属与修改说明。
本组件采用 GNU GPL 第 3 版，全文见 LICENSE，不提供担保。上游作者未为本项目背书。

Enhanced Spectator 0.4.6 by Auuueser and contributors retains its upstream copyright. On 2026-12-15 ALAN_TEAM adapted spectator chat input, focus, history, display and protocol integration in Chat.cs and ChatProtocol.cs. Attribution clarified on 2026-12-20. This modified work is available under GNU GPL version 3. Retain LICENSE, this notice and the corresponding source directions in repackaged copies.

# Attribution

Copyright 2026 ALAN_TEAM. Original code and generated icon are licensed under GPL-3.0-only. See LICENSE.

This implementation, its documentation, and its tests were created with AI assistance and are tagged as `AI Generated` on Thunderstore.

## Design Inspiration & Protocol Interoperability

- [Advanced Features](https://github.com/unluckyjori/Advanced-Features) (MIT License, by unluckyjori) and [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) (GPL-3.0, by Auuueser) informed the spectator HUD visual language and interaction design.
- `Rig.cs`, `Shots.cs`, and `Panel.cs` are independent spectator implementations (asymmetric spring-arm deocclusion, multi-ray lateral dodge, terrain clearance, read-only `DunGen.Tile` indoor room bounds, third-party cosmetic render-scope hiding, and native-FPS crew report).
- The optional local reveal uses a second cropped HDRP view. [HDRP Custom Passes](https://github.com/alelievr/HDRP-Custom-Passes) informed the separation of visibility and edge softness.

## Runtime & Third-Party Trademarks

Lethal Company, Unity, DunGen, Steam, BepInEx, and Harmony remain the property of their respective authors. This package links only against the locally installed runtime and reads game state and Steam avatars at runtime.

Corresponding source for 1.0.3 (free download via Code → Download ZIP)
https://github.com/AlanCratys/AdvancedSpectator/tree/v1.0.3
