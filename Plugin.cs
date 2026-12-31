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

[BepInPlugin(Id,"Advanced Spectator","1.0.6")]
[BepInDependency("com.example.Advancedfeatures",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Auuueser.EnhancedSpectator",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("ALAN_TEAM.LethalChinese",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(LethalConfigBridge.LethalConfigGuid,BepInDependency.DependencyFlags.SoftDependency)]
[DefaultExecutionOrder(15000)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Id="ALAN_TEAM.AdvancedSpectator";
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
        bool sysZh=Application.systemLanguage==SystemLanguage.Chinese
            || Application.systemLanguage==SystemLanguage.ChineseSimplified
            || Application.systemLanguage==SystemLanguage.ChineseTraditional;
        bool defaultZh=UiCompat.DetectChineseDefault(plugins.ContainsKey("ALAN_TEAM.LethalChinese"),null,sysZh);
        bool chinaDescZh=LethalConfigBridge.TryPeekOrphan(Config,"View","Chinese",out string savedChinese)
            && bool.TryParse(savedChinese.Trim(),out bool parsedZh)
            ? parsedZh
            : defaultZh;
        china=Config.Bind("View","Chinese",defaultZh,UiCompat.GetConfigDescription("Chinese",chinaDescZh));
        bool zh=china.Value;

        hudOn=Config.Bind("View","Cards",true,UiCompat.GetConfigDescription("Cards",zh));
        reportOn=Config.Bind("View","Report",true,UiCompat.GetConfigDescription("Report",zh));
        cameras=Config.Bind("View","Cameras",true,UiCompat.GetConfigDescription("Cameras",zh));
        autoTrackIndoors=Config.Bind("View","AutoTrackIndoors",true,UiCompat.GetConfigDescription("AutoTrackIndoors",zh));
        darknessLift=Config.Bind("View","DarknessLift",true,UiCompat.GetConfigDescription("DarknessLift",zh));
        darknessStrength=Config.Bind("View","DarknessLiftStrength",1.0f,new ConfigDescription(UiCompat.GetConfigDescription("DarknessLiftStrength",zh),new AcceptableValueRange<float>(0f,2.5f)));
        indoorCutaway=Config.Bind("View","IndoorCutaway",true,UiCompat.GetConfigDescription("IndoorCutaway",zh));
        localReveal=Config.Bind("View","LocalReveal",true,UiCompat.GetConfigDescription("LocalReveal",zh));
        foregroundBlur=Config.Bind("View","ForegroundBlur",true,UiCompat.GetConfigDescription("ForegroundBlur",zh));
        followResponse=Config.Bind("View","FollowResponse",1,new ConfigDescription(UiCompat.GetConfigDescription("FollowResponse",zh),new AcceptableValueRange<int>(0,2)));
        firstPersonFov=Config.Bind("View","FirstPersonFov",0f,new ConfigDescription(UiCompat.GetConfigDescription("FirstPersonFov",zh),new AcceptableValueRange<float>(0f,110f)));
        pictures=Config.Bind("View","SteamAvatars",true,UiCompat.GetConfigDescription("SteamAvatars",zh));
        chatOn=Config.Bind("Chat","Enable",true,UiCompat.GetConfigDescription("Enable",zh));
        chatPopup=Config.Bind("Chat","Popup",true,UiCompat.GetConfigDescription("Popup",zh));
        keyTrack=Config.Bind("Keys","TrackCamera",Key.F1,UiCompat.GetConfigDescription("TrackCamera",zh));
        keyPov=Config.Bind("Keys","FirstPersonCamera",Key.F2,UiCompat.GetConfigDescription("FirstPersonCamera",zh));
        keyFilm=Config.Bind("Keys","CinematicCamera",Key.F3,UiCompat.GetConfigDescription("CinematicCamera",zh));
        keyNative=Config.Bind("Keys","VanillaCamera",Key.F4,UiCompat.GetConfigDescription("VanillaCamera",zh));
        keyPrev=Config.Bind("Keys","PreviousStyle",Key.Z,UiCompat.GetConfigDescription("PreviousStyle",zh));
        keyNext=Config.Bind("Keys","NextStyle",Key.X,UiCompat.GetConfigDescription("NextStyle",zh));
        keyCards=Config.Bind("Keys","ToggleCrewCards",Key.Tab,UiCompat.GetConfigDescription("ToggleCrewCards",zh));

        LethalConfigBridge.TryRegister(
            patcher,zh,
            china,hudOn,reportOn,cameras,autoTrackIndoors,darknessLift,darknessStrength,
            indoorCutaway,localReveal,foregroundBlur,followResponse,firstPersonFov,pictures,
            chatOn,chatPopup,
            keyTrack,keyPov,keyFilm,keyNative,keyPrev,keyNext,keyCards,
            Logger);
        try
        {
            patcher.PatchAll(typeof(Events));
            patcher.PatchAll(typeof(SpectatorChat.SubmitPatch));
            patcher.PatchAll(typeof(SpectatorChat.OpenPatch));
            patcher.PatchAll(typeof(SpectatorChat.HearPatch));
            chat=new SpectatorChat();
            current=this;

            Logger.LogInfo("Advanced Spectator 1.0.6 ready.");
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
                chat?.Tick(h,round,me,false,CanLabelChinese(h),chatOn.Value,chatPopup.Value);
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
            chat?.Tick(h,round,me,deadHud && !menuOpen && !reporting,CanLabelChinese(h),chatOn.Value,chatPopup.Value);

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
