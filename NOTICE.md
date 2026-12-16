# Attribution

Copyright 2026 ALAN_TEAM. Original code and generated icon are licensed under GPL-3.0-only. See LICENSE.

This independent implementation, its documentation, and its tests were created with AI assistance and are tagged as `AI Generated` on Thunderstore.

## Design Inspiration & Protocol Interoperability

- [Advanced Features](https://github.com/unluckyjori/Advanced-Features) (MIT License, by unluckyjori) and [Enhanced Spectator](https://github.com/Auuueser/Enhanced-Spectator) (GPL-3.0, by Auuueser) informed the spectator HUD visual language and interaction design.
- `ChatProtocol.cs` and `Chat.cs` independently implement a wire-compatible spectator chat client/host channel matching Enhanced Spectator's `EnhancedSpectator.Social.V1` (v5) packet layout so players running either `AdvancedSpectator` or `Enhanced-Spectator` can share spectator chat in the same lobby.
- `Rig.cs`, `Shots.cs`, and `Panel.cs` are independent spectator implementations (asymmetric spring-arm deocclusion, multi-ray lateral dodge, terrain clearance, read-only `DunGen.Tile` indoor room bounds, third-party cosmetic render-scope hiding, and native-FPS crew report).
- The optional local reveal uses a second cropped HDRP view. [HDRP Custom Passes](https://github.com/alelievr/HDRP-Custom-Passes) informed the separation of visibility and edge softness.
- No upstream spectator source files, compiled binaries, AssetBundles, shaders, or art assets are distributed here. No affiliation with or endorsement by upstream authors is implied.

## Runtime & Third-Party Trademarks

Lethal Company, Unity, DunGen, Steam, BepInEx, and Harmony remain the property of their respective authors. This package links only against the locally installed runtime and reads game state and Steam avatars at runtime.

Corresponding source for 1.0.3 (free download via Code → Download ZIP)
https://github.com/AlanCratys/AdvancedSpectator/tree/v1.0.3
