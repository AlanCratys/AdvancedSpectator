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

[BepInPlugin(Id,"Advanced Spectator","2.0.0")]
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
    ConfigEntry<bool> hudOn, reportOn, china, pictures, cameras;
    HUDManager host;
    Panel ui;
    bool watching, roster=true, failed;
    float next;
    PlayerControllerB last;

    void Awake()
    {
        var plugins=Chainloader.PluginInfos;
        if(plugins.ContainsKey("com.example.Advancedfeatures") || plugins.ContainsKey("Auuueser.EnhancedSpectator"))
        {
            Logger.LogWarning("Disable legacy spectator plugins before starting Advanced Spectator 2.");
            return;
        }
        hudOn=Config.Bind("View","Cards",true,"Show target, crew and speaker indicators.");
        reportOn=Config.Bind("View","Report",true,"Show animated round results.");
        cameras=Config.Bind("View","Cameras",true,"Enable F1, F4, F5 and F7.");
        china=Config.Bind("View","Chinese",plugins.ContainsKey("ALAN_TEAM.LethalChinese"),"Use Chinese labels with a compatible font.");
        pictures=Config.Bind("View","SteamAvatars",true,"Fetch small profile pictures.");
        try
        {
            patcher.PatchAll(typeof(Events));
            current=this;
            RenderPipelineManager.beginCameraRendering+=rig.BeforeCamera;
            RenderPipelineManager.endCameraRendering+=rig.AfterCamera;
            Logger.LogInfo("Advanced Spectator 2 single camera ready.");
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
            if(!h || !me){if(ui!=null || watching)Release();return;}
            if(failed && ReferenceEquals(h,host))return;
            bool observe=me.isPlayerDead && me.isInGameOverAnimation<=0 && !round.overrideSpectateCamera &&
                round.spectateCamera && round.activeCamera==round.spectateCamera;
            if(!observe && ui==null)return;
            Attach(h);
            bool busy=me.isTypingChat || (me.quickMenuManager && me.quickMenuManager.isMenuOpen);
            if(!reportOn.Value)ui?.Close();
            if(!observe || ui?.Reporting==true)
            {
                if(watching){rig.Leave();watching=false;ui?.Hide();last=null;next=0;}
                ui?.Animate(busy);
                return;
            }
            watching=true;
            var keys=Keyboard.current;
            if(!busy && keys!=null && Application.isFocused)
            {
                if(cameras.Value)rig.Input(keys);
                if(keys.oKey.wasPressedThisFrame){roster=!roster;next=0;}
            }
            var player=me.spectatedPlayerScript;
            if(cameras.Value)rig.Pose(round,player);else rig.Leave();
            if(ui==null)return;
            if(!hudOn.Value || busy){ui.Hide();next=0;return;}
            if(Time.unscaledTime>=next || player!=last)
            {
                ui.Draw(round,player,roster,cameras.Value?rig.Caption(china.Value):"");
                next=Time.unscaledTime+.10f;
                last=player;
            }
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
        rig.Leave();watching=false;last=null;next=0;
        ui?.Dispose();ui=null;
    }
    void OnDestroy()
    {
        if(current!=this)return;
        current=null;
        RenderPipelineManager.beginCameraRendering-=rig.BeforeCamera;
        RenderPipelineManager.endCameraRendering-=rig.AfterCamera;
        patcher.UnpatchSelf();Release();
    }
}
