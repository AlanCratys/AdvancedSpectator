# Advanced Spectator

Track a teammate around a corner, cut to their point of view or orbit the action. The game keeps its single spectator camera. At the end of the day a crew report brings together survival status, notes, salvage, penalties and XP with a timed grade stamp.

## Installation

For Lethal Company V81 with BepInEx 5.4. Client side. Disable Advanced Features, Enhanced Spectator and older Advanced Spectator builds before installing. Extract the BepInEx directory into the game or use a mod manager. The new plugin uses BepInEx/config/ALAN_TEAM.AdvancedSpectator.cfg and does not migrate previous settings.

| Key | While spectating |
| --- | --- |
| F1 | Indoor tracking along the player's recent path or a fixed observation point. Falls back to vanilla outdoors. |
| F4 | First-person view using the target's camera transform |
| F5 | Cinematic view with 12 camera paths |
| Left / Right | Cycle the current tracking or cinematic style |
| F7 | Restore the game's camera |
| O | Toggle living crew cards |

Use the game's normal controls to change targets. Chat and the pause menu suspend shortcuts. In the View section, Cards, Cameras and Report work independently. SteamAvatars requests small portraits through Steam. Chinese defaults on when LethalChinese is detected. A compatible font is required.

## 中文说明

单视角观战，左上显示当前目标，右侧显示生还队友，底部显示阵亡队友。发言时卡片变色。返航后统一显示个人评语、回收额、罚金、经验和评级印章。结算读取游戏统计，不修改评分或奖励。

安装前停用上述旧版。F1 在室内跟拍或定点观察，F4 第一人称，F5 电影模式，左右键切换风格，F7 恢复原版镜头，O 收起或展开生还队友。沿用游戏原有的切人操作。设置文件见上文。

## Testing and source

The report supports up to 32 entries. Offline tests cover layout arithmetic and camera paths. First-person occlusion, narrow corridors, larger lobbies and challenge results still need in-game checks. See BUILD.md, NOTICE.md and LICENSE. Run dotnet run --project tests/Smoke.csproj -c Release for the math checks.
