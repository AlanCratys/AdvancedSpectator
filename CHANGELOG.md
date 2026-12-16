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
- Added explicit Inspiration & Credits section acknowledging `Advanced Features` (unluckyjori) and `Enhanced Spectator` (Auuueser) in `README.md` and `NOTICE.md`.

# 1.0.0

Initial release for Lethal Company V81:

- **Indoor & Outdoor Single-Camera Spectating**: Smooth path tracking, indoor room monitoring, outdoor aerial surveillance, ship/vehicle framing, and automatic obstacle/terrain avoidance without split-screen overhead.
- **Silky Transitions & First-Person POV**: Smooth arc transitions across `F1`–`F4` and `Z`/`X`, seamless 1st↔3rd person switching without helmet clipping, automatic hiding of blocking cosmetics (including MoreCompany), 12 cinematic styles, and mouse wheel zoom.
- **Unified Spectator HUD & Styled Vote Card**: Target plate, living crew roster (up to 32 players), dead audience bar with real-time speaking highlights, and a redesigned top-right Vote-to-Leave card with smooth progress bar.
- **Spectator Chat**: Private dead-player chat channel cross-compatible with `Enhanced Spectator`.
- **Native-FPS Animated Crew Report**: Full-framerate live backdrop with survival status, notes, salvage, penalties, XP bar, and timed grade stamp.
- **Customizable Left-Hand Controls**: Default `F1`–`F4`, `Z`/`X`, `Tab`, and mouse wheel zoom, all rebindable in `BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg`.
