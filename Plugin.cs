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

[BepInPlugin(Id,"Advanced Spectator","1.0.0")]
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
    ConfigEntry<bool> hudOn, reportOn, china, pictures, cameras, chatOn, chatPopup;
    ConfigEntry<Key> keyTrack, keyPov, keyFilm, keyNative, keyPrev, keyNext, keyCards;
    HUDManager host;
    Panel ui;
    bool watching, hudVisible, roster=true, failed;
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
        hudOn=Config.Bind("View","Cards",true,"Show target, crew and speaker indicators.");
        reportOn=Config.Bind("View","Report",true,"Show animated round results.");
        cameras=Config.Bind("View","Cameras",true,"Enable custom spectator camera modes (default F1-F4).");
        china=Config.Bind("View","Chinese",plugins.ContainsKey("ALAN_TEAM.LethalChinese"),"Use Chinese labels with a compatible font.");
        pictures=Config.Bind("View","SteamAvatars",true,"Fetch small profile pictures.");
        chatOn=Config.Bind("Chat","Enable",true,"Enable spectator chat group (protocol-compatible with Enhanced-Spectator v5).");
        chatPopup=Config.Bind("Chat","Popup",true,"Pop up the spectator chat panel briefly when a new message arrives.");
        keyTrack=Config.Bind("Keys","TrackCamera",Key.F1,"Indoor tracking / fixed monitor camera mode (Unity InputSystem Key name, None to disable).");
        keyPov=Config.Bind("Keys","FirstPersonCamera",Key.F2,"First-person POV camera mode (None to disable).");
        keyFilm=Config.Bind("Keys","CinematicCamera",Key.F3,"Cinematic camera mode with 12 styles (None to disable).");
        keyNative=Config.Bind("Keys","VanillaCamera",Key.F4,"Restore vanilla spectator camera (None to disable).");
        keyPrev=Config.Bind("Keys","PreviousStyle",Key.Z,"Cycle to previous tracking / cinematic style (None to disable).");
        keyNext=Config.Bind("Keys","NextStyle",Key.X,"Cycle to next tracking / cinematic style (None to disable).");
        keyCards=Config.Bind("Keys","ToggleCrewCards",Key.Tab,"Toggle living crew cards panel (None to disable).");
        try
        {
            patcher.PatchAll(typeof(Events));
            patcher.PatchAll(typeof(SpectatorChat.SubmitPatch));
            patcher.PatchAll(typeof(SpectatorChat.OpenPatch));
            patcher.PatchAll(typeof(SpectatorChat.HearPatch));
            chat=new SpectatorChat();
            current=this;
            RenderPipelineManager.beginCameraRendering+=rig.BeforeCamera;
            RenderPipelineManager.endCameraRendering+=rig.AfterCamera;
            Logger.LogInfo("Advanced Spectator 1.0.0 ready.");
        }
        catch(Exception e){patcher.UnpatchSelf();Logger.LogError(e);}
    }
    [HarmonyPatch]
    static class Events
    {
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"FillEndGameStats")]
        static void Stats(HUDManager __instance,EndOfGameStats stats,int scrapCollected)
        {
            if(!current || current.failed || !current.reportOn.Value)return;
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
            if(!current || current.ui==null || !current.host || current.host.endgameStatsAnimator!=__instance)return;
            try{current.ui.Open();}
            catch(Exception e){current.Fail(e);}
        }
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"ApplyPenalty")]
        static void Fine(){if(current && current.ui!=null)current.ui.Fine=true;}
        [HarmonyPostfix,HarmonyPatch(typeof(StartOfRound),"PassTimeToNextDay")]
        static void Close(){if(current)current.ui?.Close();}
        [HarmonyPostfix,HarmonyPatch(typeof(HUDManager),"HideHUD")]
        static void Unhide(bool hide){if(!hide && current)current.ui?.Close();}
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
            ui=new Panel(h,china.Value,pictures.Value);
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
            if(!h || !me){chat?.Tick(null,null,null,false,china.Value,chatOn.Value,chatPopup.Value);if(ui!=null || watching || hudVisible)Release();return;}
            if(failed && ReferenceEquals(h,host)){chat?.Tick(h,round,me,false,china.Value,chatOn.Value,chatPopup.Value);return;}

            // Keep Advanced-Features death spectate UI active whenever dead (including all-dead / solo autopilot takeoff),
            // while restricting custom camera posing strictly to active spectateCamera.
            bool deadHud=me.isPlayerDead && me.isInGameOverAnimation<=0;
            bool canPoseCamera=deadHud && !round.overrideSpectateCamera &&
                round.spectateCamera && round.activeCamera==round.spectateCamera;
            bool menuOpen=me.quickMenuManager && me.quickMenuManager.isMenuOpen;
            bool busy=me.isTypingChat || menuOpen;
            bool reporting=ui?.Reporting==true;

            // Always tick spectator chat while in-game (alive or dead) so the host/client social channel stays synced
            // and both AdvancedSpectator and Enhanced-Spectator peers can exchange spectator chat messages.
            chat?.Tick(h,round,me,deadHud && !menuOpen && !reporting,china.Value,chatOn.Value,chatPopup.Value);

            if(!deadHud && ui==null)return;
            Attach(h);
            if(!reportOn.Value)ui?.Close();

            if(!deadHud || ui?.Reporting==true)
            {
                if(watching){rig.Leave();watching=false;}
                if(hudVisible){ui?.Hide();hudVisible=false;last=null;next=0;}
                ui?.Animate(busy);
                return;
            }

            var bind=new KeyMap(keyTrack.Value,keyPov.Value,keyFilm.Value,keyNative.Value,keyPrev.Value,keyNext.Value,keyCards.Value);
            var keys=Keyboard.current;
            if(!busy && keys!=null && Application.isFocused)
            {
                if(canPoseCamera && cameras.Value && rig.Input(keys,Mouse.current,bind))next=0;
                if(Rig.Pressed(keys,bind.ToggleCards)){roster=!roster;next=0;}
            }

            var player=canPoseCamera ? me.spectatedPlayerScript : null;
            if(canPoseCamera && cameras.Value && player!=null)
            {
                watching=true;
                rig.Pose(round,player);
            }
            else if(watching)
            {
                rig.Leave();
                watching=false;
            }

            if(ui==null)return;
            ui.SuppressVanillaReport();
            if(!hudOn.Value || menuOpen)
            {
                if(hudVisible){ui.Hide();hudVisible=false;next=0;}
                return;
            }

            hudVisible=true;
            if(Time.unscaledTime>=next || player!=last)
            {
                string toggleHint=bind.ToggleCards!=Key.None ? Shots.FormatKeyName(bind.ToggleCards.ToString()) : "";
                string caption=canPoseCamera && cameras.Value
                    ? rig.Caption(china.Value,bind)
                    : (toggleHint.Length>0 ? (china.Value?$"{toggleHint} 卡片":$"{toggleHint} Cards") : "");
                ui.Draw(round,me,player,roster,caption,toggleHint);
                next=Time.unscaledTime+.08f;
                last=player;
            }
            ui.TickVoice(round,me,player,Time.unscaledDeltaTime);
        }
        catch(Exception e){Fail(e);}
    }
    void Fail(Exception ex)
    {
        failed=true;
        Release();
        Logger.LogError("Restoring game UI after spectator error. "+ex);
    }
    void Release()
    {
        rig.Leave();watching=false;hudVisible=false;last=null;next=0;
        ui?.Dispose();ui=null;
    }
    void OnDestroy()
    {
        if(current!=this)return;
        current=null;
        RenderPipelineManager.beginCameraRendering-=rig.BeforeCamera;
        RenderPipelineManager.endCameraRendering-=rig.AfterCamera;
        chat?.Dispose();chat=null;
        patcher.UnpatchSelf();Release();
    }
}
