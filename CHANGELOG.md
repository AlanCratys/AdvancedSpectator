# 1.0.6

## 中文

- **原生中英文自动检测与纯单语配置**：自动识别已安装的 `LethalChinese` 与系统语言环境——中文环境下 `.cfg` 注释与局内配置菜单全部呈现纯中文，英文环境全部呈现纯英文，告别中英混排；同时完全兼容原有 `[View] Chinese` 开关，并在未装中文字体时自动让观战 HUD 回退英文避免乱码。
- **内置零硬依赖 `LethalConfig` 局内菜单**：不强制依赖 `LethalConfig`，装上后自动整理为「`01 观战视图`」「`02 观战聊天`」与默认折叠的「`03 按键绑定`」三组抽屉，带滑块、下拉键位与即时生效支持。
- **玩家向介绍与分块日志更新**：重新梳理双语 README、快捷键与调参小技巧，更新日志改为独立中文 / 英文分块便于查阅。

## English

- **Native CN/EN auto-detection & clean single-language config**: Automatically detects `LethalChinese` and OS/system language so `.cfg` comments and in-game settings render in pure English on English setups and pure Chinese on Chinese setups—while keeping the `[View] Chinese` option backwards-compatible and automatically falling back to English HUD labels if no CJK font is present.
- **Built-in zero-dependency `LethalConfig` UI**: Works with or without `LethalConfig`; when installed, groups all 22 options into `01 Spectator View`, `02 Spectator Chat`, and a default-collapsed `03 Keybinds` drawer with sliders, key dropdowns, and live updates.
- **Refreshed documentation & changelog**: Rewrote the bilingual README and quick-tuning guide from a player perspective and separated changelog entries into dedicated Chinese and English sections.

# 1.0.5

## 中文

- **室内 F1 跟拍手感全面升级**：跟拍更稳、不再随小碎步乱晃，停步后自然归中且急停折返不甩头；在楼梯间与矿井主动绕开护栏和铁丝网、避免钻入金属格栅下方；动鼠标即可临时环顾四周（过滤轻微手抖，松手约 0.75 秒后平滑回正）。
- **F1 定点监视与室外航拍升级**：监视机位会提前预判队友即将进入的走廊或下一间房并落位在高位斜角，同房顺滑移镜、跨房利落切换；飞船附近新增防贴脸视角池。
- **新增“长按 Tab 观战选人面板”**：短按 `Tab` 照常展开/折叠存活名单；长按 `Tab` 弹出多列存活船员选人面板，鼠标点选或按 `1–9` 即可秒切目标，大房找人无需反复点左键轮询。
- **48 人大房结算与稳定性修复**：观战名单与动态返航结算最高支持 `48` 人（自适应多列排版、顶部总览与空评语清理）；修复前局断线退房导致下一局结算画面消失、复用槽位阵亡人数显示不准，以及观战远端室内队友偶发画面全黑的问题。
- **无模组房主也能观战群聊**：保留与 `Enhanced Spectator` 房主的原生互通；即使房主未装观战模组，在 Steam 联机房也会自动通过大厅通道让已装本模组的阵亡队友实时文字聊天（局域网无模组房主时会弹出明确提示）。
- **转场、巡洋舰、矿井电梯与 F2 第一人称打磨**：飞船起飞自动切回原版视角；修复进出大门 360° 原地打转、飞船舱内生硬跳镜、高处坠落视角锯齿与陡坡翻转；矿井电梯自动挑选最佳高位机位；优化公司巡洋舰驾驶/飞车追拍与远端上车识别；提升 `F2` 切换平滑度与远端转头顺滑度。
- **局部透视更清晰 & 更多模组兼容**：局部透视窗画面清晰度大幅提升；新增 `CullFactory`、`HostRandomSize` 体型适配、`FOV Adjust` 第一人称实时视野、`OpenBodyCams` 头饰隐藏共存、`FontUpdate` 观战回车聊天与宽幅左上时钟（如 `PikminStyledClock`）自动避让。

## English

- **Smoother indoor F1 tracking**: Calmer framing over small footsteps, clean idle recentering without whip-around overshoot on sharp stops, stairwell railing and mineshaft fence avoidance (no clipping under metal grating), and tremor-filtered mouse look that recenters smoothly after ~0.75s.
- **Smarter F1 monitors & outdoor aerial views**: Fixed monitors anticipate upcoming corridors and rooms, gliding smoothly within a room and cutting cleanly between rooms, with improved framing around the ship.
- **Hold-Tab quick player picker**: Tap `Tab` to toggle the living roster as before, or hold `Tab` to open a multi-column crew selector (click or press `1–9`) for fast switching in big lobbies.
- **48-player round reports & stability fixes**: Crew HUD and round reports scale cleanly up to `48` players; fixed missing round reports after a previous disconnect, mismatched dead/spectator counts on reused player slots, and occasional pitch-black indoor views on remote teammates.
- **Hostless Steam spectator chat**: Keeps native compatibility with `Enhanced Spectator` hosts, and automatically uses a Steam Lobby fallback channel so modded dead players can still chat when the host is vanilla (with a clear notice in unmodded LAN lobbies).
- **Transitions, Cruiser, elevator & F2 POV polish**: Automatically restores the vanilla camera on takeoff; eliminated mid-transition 360° spins, ship-cabin snaps, steep-drop jitter, and steep-slope flips; improved Mineshaft elevator angles, Company Cruiser chase tracking, and `F2` first-person smoothness.
- **Sharper wall reveal & broader mod compatibility**: Upgraded local wall reveal resolution; added automatic compatibility for `CullFactory`, player-scaling mods (`HostRandomSize`), live `FOV Adjust` in `F2`, `OpenBodyCams`, `FontUpdate` dead chat, and wide top-left clocks (`PikminStyledClock`).

# 1.0.4

## 中文

- **室内 F1 松弛跟拍**：队友在房间内小幅走动、转身、捡东西或小跳时镜头保持稳定不晃动，停步片刻后温和归中，冲刺和拐弯时平滑加速跟上。
- **楼梯与矿井视线优化**：主动绕开楼梯扶手和矿井铁丝网，避免镜头卡在金属格栅下方仰拍，并消除进出设施大门时的原地打转。
- **临时动鼠标看四周 & 仅兜底透视**：室内 F1 跟拍支持动鼠标临时环顾四周；局部透视收敛为仅在实墙瞬间遮挡时自动兜底，视线恢复通畅后立刻关闭以节省性能。
- **定点监视与狭小空间优化**：监控机位会等待短暂遮挡结束，持续失联或走远后才稳稳换位；飞船舱内与窄走廊自动平滑拉开视野。
- **第三方 HUD 兼容增强**：
  - **AntiCheat / QuickerVote**：右上投票卡自动显示房主一票起飞提示、长按百分比与第三方投票文案。
  - **SpectateEnemies**：观战怪物时自动交出相机控制权，左上目标卡同步展示怪物名、缩放倍率、鬼女孩目标与按键提示，打开其菜单时暂停快捷键。
  - **Coroner**：结算面板及时同步延迟写入的死因评语并支持换行显示。
  - **时钟避让与弹窗层级**：左上目标卡自动避让 `BetterClock` 等常驻时钟，观战 HUD 不再遮挡第三方独立弹窗。

## English

- **Relaxed indoor F1 tracking**: Keeps the camera steady while teammates pace, loot, or hop inside a room, gently recenters when they pause, and accelerates smoothly when they sprint or round corners.
- **Cleaner stairwell & mineshaft framing**: Actively avoids stairwell handrails and mineshaft chain-link fences instead of dipping under metal grating, and fixes entrance spin loops.
- **Temporary mouse look & fallback-only cutaway**: Lets you peek around with the mouse during indoor F1 tracking; local wall cutaway now activates only when a solid wall momentarily blocks your teammate and turns off once sight clears.
- **Monitor & tight-space polish**: Fixed monitors wait out brief obstructions before moving, and narrow corridors or the ship cabin smoothly widen framing.
- **Expanded mod HUD compatibility**:
  - **AntiCheat / QuickerVote**: Top-right vote card surfaces host one-vote autopilot notices, live hold percentages, and third-party vote text.
  - **SpectateEnemies**: Yields camera control when watching enemies, shows monster name, zoom level, Ghost Girl target, and return hints on the top-left card, and pauses shortcuts while its menu is open.
  - **Coroner**: Round reports reliably display delayed cause-of-death notes with text wrapping.
  - **Clock avoidance & popup layering**: Top-left card shifts below visible clocks like `BetterClock`, and spectator panels stay behind independent third-party popups.

# 1.0.3

## 中文

- 精简安装包体积，游戏功能与配置保持不变。

## English

- Smaller download package with no gameplay or config changes.

# 1.0.2

## 中文

- **室内跟拍与定点监视**：F1 跟拍沿队友路线顺滑穿门转弯，减少台阶与管道引起的上下颠簸；按 `Z` / `X` 切换定点监视，视野受阻时平滑换位。
- **传送平稳接镜**：进出设施后镜头沿原视线方向平滑落回队友身后，不再强行拉高切俯视。
- **局部透视与柔和补光**：室内被墙遮挡时局部显出队友周围并柔化边缘；F1/F3 室内提供柔和暗部补光（F2 与原版保持原有光照），低配可在 `[View]` 关闭 `LocalReveal` 或 `IndoorCutaway`。

## English

- **Indoor tracking & monitors**: F1 tracking glides through doors and corners with less vertical bob around stairs and pipes; switch to fixed monitors with `Z` / `X`.
- **Smooth teleport recovery**: Entering or exiting facilities eases F1 smoothly back behind your teammate instead of cutting overhead.
- **Local wall cutaway & soft indoor fill**: Reveals a soft-edged window around blocked teammates, and adds gentle indoor visibility fill to F1/F3 while keeping original lighting in F2 and vanilla. Disable `LocalReveal` or `IndoorCutaway` under `[View]` for lower overhead.

# 1.0.1

## 中文

- 完善 Thunderstore 分类标签与 AI 辅助开发声明，游戏功能与 `1.0.0` 保持一致。

## English

- Added Thunderstore `AI Generated` and `Tweaks & Quality Of Life` category tags alongside AI-assisted development disclosure; gameplay unchanged from `1.0.0`.
