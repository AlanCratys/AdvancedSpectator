// SPDX-License-Identifier: GPL-3.0-only
using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace AlanTeam.Watch;

[BepInPlugin(Id,"Advanced Spectator","1.0.5")]
[BepInDependency("com.example.Advancedfeatures",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Auuueser.EnhancedSpectator",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("ALAN_TEAM.LethalChinese",BepInDependency.DependencyFlags.SoftDependency)]
[DefaultExecutionOrder(15000)]
public sealed class Plugin : BaseUnityPlugin
{
    const string Id="ALAN_TEAM.AdvancedSpectator";
    static Plugin current;
    readonly Rig rig=new();
    readonly Harmony patcher=new(Id);
    SpectatorChat chat;
    ConfigEntry<bool> hudOn, reportOn, china, pictures, cameras, chatOn, chatPopup, autoTrackIndoors, darknessLift;
    ConfigEntry<float> darknessStrength, firstPersonFov;
    ConfigEntry<bool> indoorCutaway, foregroundBlur, localReveal;
    ConfigEntry<int> followResponse;
    ConfigEntry<Key> keyTrack, keyPov, keyFilm, keyNative, keyPrev, keyNext, keyCards;
    HUDManager host;
    Panel ui;
    bool watching, hudVisible, roster=true, failed, lastExternalSpectate, pickerOpen, cursorUnlockedByPicker;
    CursorLockMode savedCursorLock=CursorLockMode.Locked;
    bool savedCursorVisible;
    UiCompat.HoldToggleState tabHoldState;
    float next;
    PlayerControllerB last;

    void Awake()
    {
        var plugins=Chainloader.PluginInfos;
        if(plugins.ContainsKey("com.example.Advancedfeatures") || plugins.ContainsKey("Auuueser.EnhancedSpectator"))
        {
            Logger.LogWarning("Disable Advanced Features or Enhanced Spectator before running Advanced Spectator.");
            return;
        }
        hudOn=Config.Bind("View","Cards",true,"Show target, crew and speaker indicators.\n[中文] （仅客户端，即时生效，默认 true）开启后死亡观战时显示左上目标卡、底部头像条、右上返航投票卡及语音高亮；关闭后隐藏自定义观战卡片。");
        reportOn=Config.Bind("View","Report",true,"Show animated round results.\n[中文] （仅客户端，即时生效，默认 true）开启后使用自定义动态返航结算报告与印章；关闭后恢复游戏原版结算界面。");
        cameras=Config.Bind("View","Cameras",true,"Enable custom spectator camera modes (default F1-F4).\n[中文] （仅客户端，即时生效，默认 true）开启后启用跟拍/监视、第一人称、电影多机位等自定义观战镜头；关闭后保持原版观战镜头。");
        autoTrackIndoors=Config.Bind("View","AutoTrackIndoors",true,"Automatically enter F1 path tracking when the watched player enters a facility, until you manually pick a camera mode this life.\n[中文] （仅客户端，即时生效，默认 true）队友进入设施室内时自动切入 F1 路径跟拍；本次阵亡内只要你手动切过视角便不再自动接管。");
        darknessLift=Config.Bind("View","DarknessLift",true,"Gentle local visibility lift inside dark facilities while spectating (affects only your spectator camera, never living players).\n[中文] （仅客户端，即时生效，默认 true）观战室内黑暗区域时为本机观战镜头提供温和暗部提亮，不影响场景灯光或存活玩家。");
        darknessStrength=Config.Bind("View","DarknessLiftStrength",1.0f,new ConfigDescription("Intensity multiplier for spectator darkness lift (0 = off, 1 = balanced, 2.5 = bright).\n[中文] （仅客户端，即时生效，范围 0.0–2.5，默认 1.0）观战室内暗部提亮强度倍率；0 为关闭，1.0 为均衡氛围，2.5 为高亮度。",new AcceptableValueRange<float>(0f,2.5f)));
        indoorCutaway=Config.Bind("View","IndoorCutaway",true,
            "Fallback occlusion cutaway when walls momentarily block the indoor spectator view during sharp turns. Disable for strict solid camera collision.\n[中文] 仅本机观战，即时生效，默认开启。室内运镜优先沿可行空间规划，仅在急转弯等瞬间被墙体挡住时作为兜底启用透视补偿；关闭后改为严格实体避障。");
        localReveal=Config.Bind("View","LocalReveal",true,
            "Use a cropped local reveal window as the occlusion fallback when a wall momentarily blocks the target. Disable for cheaper near clipping.\n[中文] 仅本机观战，需开启 IndoorCutaway。仅在墙体瞬间遮挡目标时渲染局部透视窗作兜底补偿，视线通畅时自动关闭；关闭后改用近裁剪。");
        foregroundBlur=Config.Bind("View","ForegroundBlur",true,
            "Soften the foreground rim around an occluded indoor subject while fallback cutaway is active.\n[中文] 仅在兜底透视生效期间柔化目标周围的遮挡边缘。仅本机观战，即时生效，默认开启。");
        followResponse=Config.Bind("View","FollowResponse",1,new ConfigDescription("Camera follow responsiveness: 0 = Slow, 1 = Normal, 2 = Fast.\n[中文] （仅客户端，即时生效，0=慢 / 1=标准 / 2=快，默认 1）自定义观战镜头的跟随与转向响应速度档位。",new AcceptableValueRange<int>(0,2)));
        firstPersonFov=Config.Bind("View","FirstPersonFov",0f,new ConfigDescription("Custom field of view in F2 first-person spectating (0 = auto: inherits FOV Adjust if installed, otherwise game default; 50–110 = custom degrees).\n[中文] （仅客户端，即时生效，范围 0–110，默认 0）F2 队友第一人称观战的自定义视野角（FOV）；0 表示自动（装有 FOV Adjust 时实时继承其设定值，否则沿用游戏默认视野）。",new AcceptableValueRange<float>(0f,110f)));
        china=Config.Bind("View","Chinese",plugins.ContainsKey("ALAN_TEAM.LethalChinese"),"Use Chinese labels with a compatible font.\n[中文] （仅客户端，重新进房或重启生效，默认自动检测 LethalChinese）开启后界面与提示使用简体中文标签；关闭后使用英文标签。");
        pictures=Config.Bind("View","SteamAvatars",true,"Fetch small profile pictures.\n[中文] （仅客户端，重新进房或重启生效，默认 true）开启后在观战卡片与结算面板加载玩家 Steam 头像；关闭后不拉取头像。");
        chatOn=Config.Bind("Chat","Enable",true,"Enable spectator chat group (protocol-compatible with Enhanced-Spectator v5).\n[中文] （仅客户端，即时生效，默认 true）开启后启用死亡观战专属文字频道（与 Enhanced-Spectator v5 协议互通）；关闭后停用观战频道。");
        chatPopup=Config.Bind("Chat","Popup",true,"Pop up the spectator chat panel briefly when a new message arrives.\n[中文] （仅客户端，即时生效，默认 true）开启后收到新观战消息时短暂弹出聊天面板；关闭后仅在手动打开时查看。");
        keyTrack=Config.Bind("Keys","TrackCamera",Key.F1,"Indoor tracking / fixed monitor camera mode (Unity InputSystem Key name, None to disable).\n[中文] （仅客户端，即时生效，默认 F1）切换跟拍/监视运镜模式的快捷键（使用 Unity InputSystem 键名，设为 None 禁用）。");
        keyPov=Config.Bind("Keys","FirstPersonCamera",Key.F2,"First-person POV camera mode (None to disable).\n[中文] （仅客户端，即时生效，默认 F2）切换第一人称视角观战的快捷键（设为 None 禁用）。");
        keyFilm=Config.Bind("Keys","CinematicCamera",Key.F3,"Cinematic camera mode with 12 styles (None to disable).\n[中文] （仅客户端，即时生效，默认 F3）切换 12 种风格电影运镜模式的快捷键（设为 None 禁用）。");
        keyNative=Config.Bind("Keys","VanillaCamera",Key.F4,"Restore vanilla spectator camera (None to disable).\n[中文] （仅客户端，即时生效，默认 F4）恢复游戏原版观战镜头的快捷键（设为 None 禁用）。");
        keyPrev=Config.Bind("Keys","PreviousStyle",Key.Z,"Cycle to previous tracking / cinematic style (None to disable).\n[中文] （仅客户端，即时生效，默认 Z）切换到上一个跟拍/电影运镜风格的快捷键（设为 None 禁用）。");
        keyNext=Config.Bind("Keys","NextStyle",Key.X,"Cycle to next tracking / cinematic style (None to disable).\n[中文] （仅客户端，即时生效，默认 X）切换到下一个跟拍/电影运镜风格的快捷键（设为 None 禁用）。");
        keyCards=Config.Bind("Keys","ToggleCrewCards",Key.Tab,"Short press: toggle living crew cards panel. Hold: open cursor player selector to pick a spectate target (None to disable).\n[中文] （仅客户端，即时生效，默认 Tab）短按展开或折叠右下角存活船员卡片列表；长按呼出观战选人面板，可用鼠标点击或数字 1-9 直接切换观战目标（设为 None 禁用）。");
        try
        {
            patcher.PatchAll(typeof(Events));
            patcher.PatchAll(typeof(SpectatorChat.SubmitPatch));
            patcher.PatchAll(typeof(SpectatorChat.OpenPatch));
            patcher.PatchAll(typeof(SpectatorChat.HearPatch));
            chat=new SpectatorChat();
            current=this;

            Logger.LogInfo("Advanced Spectator 1.0.5-beta.20261226.4 ready.");
        }
        catch(Exception e){patcher.UnpatchSelf();Logger.LogError(e);}
    }
    [HarmonyPatch]
    static class Events
    {
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"FillEndGameStats")]
        static void Stats(HUDManager __instance,EndOfGameStats stats,int scrapCollected)
        {
            if(!current || !current.reportOn.Value)return;
            if(UiCompat.IsFailureLatchedForHost(current.failed,ReferenceEquals(__instance,current.host)))return;
            try
            {
                current.Attach(__instance);
                current.ui?.Snapshot(stats,scrapCollected);
            }
            catch(Exception e){current.Fail(e);}
        }
        [HarmonyPrefix,HarmonyPatch(typeof(Animator),"SetTrigger",new Type[]{typeof(string)})]
        static void Cue(Animator __instance,string __0)
        {
            if(__0!="displayStats" && __0!="displayStatsChallenge")return;
            if(!current || current.failed || current.ui==null || !current.host || current.host.endgameStatsAnimator!=__instance)return;
            try{current.ui.Open();}
            catch(Exception e){current.Fail(e);}
        }
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"ApplyPenalty")]
        static void Fine(){if(current && current.ui!=null)current.ui.Fine=true;}
        [HarmonyPostfix,HarmonyPatch(typeof(StartOfRound),"PassTimeToNextDay")]
        static void Close(){if(current)current.ui?.Close();}
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"HideHUD")]
        static void Unhide(bool hide){if(!hide && current)current.ui?.Close();}
        [HarmonyPrefix,HarmonyPatch(typeof(PlayerControllerB),"ActivateItem_performed")]
        static bool BlockPickerClick(PlayerControllerB __instance)
        {
            if(!current || !current.pickerOpen)return true;
            return !__instance || !__instance.isPlayerDead;
        }
    }
    bool CanLabelChinese(HUDManager hud)
    {
        if (!china.Value) return false;
        var font = hud && hud.spectatingPlayerText ? hud.spectatingPlayerText.font : null;
        return font && (Chainloader.PluginInfos.ContainsKey("ALAN_TEAM.LethalChinese")
            || font.HasCharacter('观',true,true));
    }
    void Attach(HUDManager h)
    {
        if(!ReferenceEquals(h,host))
        {
            Release();
            host=h;
            failed=false;
        }
        if(ui==null && h && h.spectatingPlayerText && h.spectatingPlayerText.font)
            ui=new Panel(h,CanLabelChinese(h),pictures.Value);
    }
    void Update(){if(current==this)rig.Restore();}
    void LateUpdate()
    {
        if(current!=this)return;
        try
        {
            var h=HUDManager.Instance;
            var round=StartOfRound.Instance;
            var me=round ? round.localPlayerController : null;
            if(!h || !me)
            {
                chat?.Tick(null,null,null,false,china.Value,chatOn.Value,chatPopup.Value);
                if(ui!=null || watching || hudVisible)Release();
                if(!h && host!=null){host=null;failed=false;}
                return;
            }
            if(!ReferenceEquals(h,host))
            {
                Release();
                host=h;
                failed=false;
            }
            if(UiCompat.IsFailureLatchedForHost(failed,ReferenceEquals(h,host)))
            {
                chat?.Tick(h,round,me,false,china.Value,chatOn.Value,chatPopup.Value);
                return;
            }

            // Keep Advanced-Features death spectate UI active whenever dead (including all-dead / solo autopilot takeoff),
            // while restricting custom camera posing strictly to active spectateCamera, yielding to vanilla on ship takeoff
            // (shipIsLeaving) and yielding to external spectator mods such as SpectateEnemies whenever they take over.
            ModCompat.TryGetSpectateEnemiesState(out bool externalSpectate, out bool externalMenu);
            bool deadHud=me.isPlayerDead && me.isInGameOverAnimation<=0;
            bool canPoseCamera=Shots.AllowCustomSpectateCamera(
                deadHud,round.overrideSpectateCamera,round.shipIsLeaving,externalSpectate,
                round.spectateCamera,round.activeCamera==round.spectateCamera);
            bool menuOpen=me.quickMenuManager && me.quickMenuManager.isMenuOpen;
            bool busy=me.isTypingChat || menuOpen || externalMenu;
            bool reporting=ui?.Reporting==true;

            // Always tick spectator chat while in-game (alive or dead) so the host/client social channel stays synced
            // and both AdvancedSpectator and Enhanced-Spectator peers can exchange spectator chat messages.
            chat?.EnsureFontUpdateCompat(patcher);
            chat?.Tick(h,round,me,deadHud && !menuOpen && !reporting,china.Value,chatOn.Value,chatPopup.Value);

            if(!deadHud && ui==null)return;
            Attach(h);
            if(!reportOn.Value)ui?.Close();

            if(!deadHud || ui?.Reporting==true)
            {
                tabHoldState=default;
                ClosePicker(!menuOpen && !externalMenu && !me.inSpecialMenu);
                if(watching){rig.Leave();watching=false;}
                if(hudVisible){ui?.Hide();hudVisible=false;last=null;lastExternalSpectate=false;next=0;}
                ui?.Animate(busy);
                return;
            }

            var bind=new KeyMap(keyTrack.Value,keyPov.Value,keyFilm.Value,keyNative.Value,keyPrev.Value,keyNext.Value,keyCards.Value);
            var keys=Keyboard.current;
            var mouse=Mouse.current;
            bool canOpenPicker=!busy && !reporting && Application.isFocused
                && !round.overrideSpectateCamera && !round.shipIsLeaving && !externalSpectate
                && HasLivingCrewmate(round,me);

            if(keys!=null && Application.isFocused && !busy)
            {
                var tabOut=UiCompat.StepHoldToggle(
                    ref tabHoldState,
                    Rig.Pressed(keys,bind.ToggleCards),
                    Rig.Held(keys,bind.ToggleCards),
                    Rig.Released(keys,bind.ToggleCards),
                    canOpenPicker,
                    Time.unscaledDeltaTime);
                if(tabOut.ShortTap){roster=!roster;next=0;}
                if(tabOut.HoldActive && !pickerOpen)
                {
                    OpenPicker();
                }
                else if(!tabOut.HoldActive && pickerOpen)
                {
                    ClosePicker(!menuOpen && !externalMenu && !me.inSpecialMenu);
                }
            }
            else
            {
                tabHoldState=default;
                ClosePicker(!menuOpen && !externalMenu && !me.inSpecialMenu);
            }

            if(pickerOpen && ui!=null)
            {
                if(Cursor.lockState!=CursorLockMode.None)Cursor.lockState=CursorLockMode.None;
                if(!Cursor.visible)Cursor.visible=true;
                string holdLabel=bind.ToggleCards!=Key.None ? Shots.FormatKeyName(bind.ToggleCards.ToString()) : "Tab";
                bool shown=ui.TickPicker(round,me,me.spectatedPlayerScript,rig.IsPlayerInsideFacility,holdLabel,mouse,keys,Time.unscaledDeltaTime,out var chosen);
                if(!shown)
                {
                    tabHoldState=default;
                    ClosePicker(!menuOpen && !externalMenu && !me.inSpecialMenu);
                }
                else if(chosen!=null && SwitchSpectateTarget(round,me,chosen))
                {
                    next=0;
                }
            }

            if(!busy && !pickerOpen && keys!=null && Application.isFocused)
            {
                if(canPoseCamera && cameras.Value && rig.Input(keys,mouse,bind))next=0;
            }

            var player=canPoseCamera ? me.spectatedPlayerScript : null;
            rig.Configure(autoTrackIndoors.Value,darknessLift.Value,darknessStrength.Value,followResponse.Value,firstPersonFov.Value,indoorCutaway.Value,foregroundBlur.Value,localReveal.Value);
            if(canPoseCamera && cameras.Value && player!=null)
            {
                if(!watching)
                {
                    RenderPipelineManager.beginCameraRendering-=rig.BeforeCamera;
                    RenderPipelineManager.endCameraRendering-=rig.AfterCamera;
                    RenderPipelineManager.beginCameraRendering+=rig.BeforeCamera;
                    RenderPipelineManager.endCameraRendering+=rig.AfterCamera;
                }
                watching=true;
                rig.Pose(round,player);
            }
            else if(watching)
            {
                rig.Leave();
                watching=false;
            }
            rig.SyncLightTarget(round,player,canPoseCamera);

            if(ui==null)return;
            ui.SuppressVanillaReport();
            if(!hudOn.Value || menuOpen)
            {
                if(hudVisible){ui.Hide();hudVisible=false;next=0;}
                return;
            }

            hudVisible=true;
            if(Time.unscaledTime>=next || player!=last || externalSpectate!=lastExternalSpectate)
            {
                string toggleHint=bind.ToggleCards!=Key.None ? Shots.FormatKeyName(bind.ToggleCards.ToString()) : "";
                string caption=canPoseCamera && cameras.Value
                    ? rig.Caption(CanLabelChinese(h),bind)
                    : (toggleHint.Length>0 ? (CanLabelChinese(h)?$"{toggleHint} 卡片":$"{toggleHint} Cards") : "");
                ui.Draw(round,me,player,roster,caption,toggleHint,externalSpectate);
                next=Time.unscaledTime+.08f;
                last=player;
                lastExternalSpectate=externalSpectate;
            }
            ui.TickVoice(round,me,player,Time.unscaledDeltaTime);
        }
        catch(Exception e){Fail(e);}
    }
    static bool HasLivingCrewmate(StartOfRound round,PlayerControllerB local)
    {
        if(!round || round.allPlayerScripts==null)return false;
        var all=round.allPlayerScripts;
        for(int i=0;i<all.Length;i++)
        {
            var p=all[i];
            if(!p || p==local || Panel.IsSlotDisconnected(round,i,p))continue;
            if(!p.isPlayerDead && p.isPlayerControlled)return true;
        }
        return false;
    }
    static bool SwitchSpectateTarget(StartOfRound round,PlayerControllerB me,PlayerControllerB target)
    {
        if(!round || !me || !target || target==me)return false;
        int slot=Array.IndexOf(round.allPlayerScripts,target);
        if(slot<0 || Panel.IsSlotDisconnected(round,slot,target) || target.isPlayerDead || !target.isPlayerControlled)
            return false;
        if(ReferenceEquals(me.spectatedPlayerScript,target))return false;
        me.spectatedPlayerScript=target;
        round.SetPlayerSafeInShip();
        me.SetSpectatedPlayerEffects(false);
        return true;
    }
    void OpenPicker()
    {
        pickerOpen=true;
        if(!cursorUnlockedByPicker)
        {
            savedCursorLock=Cursor.lockState;
            savedCursorVisible=Cursor.visible;
            cursorUnlockedByPicker=true;
        }
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        rig.ResetMouseLookFrame();
    }
    void ClosePicker(bool restoreCursor)
    {
        if(!pickerOpen && !cursorUnlockedByPicker)return;
        pickerOpen=false;
        ui?.HidePicker();
        rig.ResetMouseLookFrame();
        if(cursorUnlockedByPicker)
        {
            cursorUnlockedByPicker=false;
            if(restoreCursor && HUDManager.Instance && StartOfRound.Instance)
            {
                Cursor.lockState=savedCursorLock;
                Cursor.visible=savedCursorVisible;
            }
        }
    }
    void Fail(Exception ex)
    {
        failed=true;
        Release();
        Logger.LogError("Restoring game UI after spectator error. "+ex);
    }
    void Release()
    {
        tabHoldState=default;
        ClosePicker(true);
        rig.Leave();watching=false;hudVisible=false;last=null;lastExternalSpectate=false;next=0;
        ui?.Dispose();ui=null;
    }
    void OnDestroy()
    {
        if(current!=this)return;
        current=null;
        RenderPipelineManager.beginCameraRendering-=rig.BeforeCamera;
        RenderPipelineManager.endCameraRendering-=rig.AfterCamera;
        rig.Dispose();
        chat?.Dispose();chat=null;
        patcher.UnpatchSelf();Release();
    }
}
