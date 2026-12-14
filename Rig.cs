// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace AlanTeam.Watch;

internal sealed class Rig
{
    enum Perspective { Native, Route, Eyes, Rail }
    Perspective mode;
    readonly string[] zh={"环绕","右侧平移","左侧平移","越肩","迎面","升降","俯瞰","低机位","推拉","弧线","长距跟拍","居中"};
    readonly string[] en={"Orbit","Truck R","Truck L","Shoulder","Lead","Crane","Aerial","Low","Dolly","Arc","Long","Center"};
    int style;
    bool fixedPoint, outside, placed;
    PlayerControllerB subject;
    Camera borrowed;
    Vector3 original, filtered, station;
    Quaternion orientation, aim;
    float clip, time, probe, heading;
    readonly Vector3[] trail=new Vector3[36];
    int head, length;
    readonly List<Renderer> hide=new();
    readonly List<(Renderer part,bool prior)> saved=new();
    float refresh;
    SkinnedMeshRenderer arms;
    bool enabled, off;
    ShadowCastingMode shadow;
    int mask;

    public string Caption(bool cn) => mode switch {
        Perspective.Eyes => cn ? "F4  第一人称   ·   F7 原版" : "F4  First person   /   F7 Back",
        Perspective.Route when outside => cn ? "室外暂用原版  ·  F7 退出" : "Outdoor fallback   /   F7 Back",
        Perspective.Route => fixedPoint ? (cn?"F1  定点监视  ← →":"F1  Monitor  ← →") : (cn?"F1  路径跟随  ← →":"F1  Travelling  ← →"),
        Perspective.Rail => "F5  "+(cn?zh:en)[style]+"  ← →",
        _ => cn?"F1 运镜   F4 第一人称   F5 电影   F7 原版":"F1 Track   F4 POV   F5 Film   F7 Back"
    };

    void Restart()
    {
        length=0;
        placed=false;
        time=probe=refresh=0;
        hide.Clear();
    }
    public void Leave()
    {
        Restore();
        subject=null;
        mode=Perspective.Native;
        Restart();
    }

    public void Input(Keyboard keys)
    {
        if(keys==null || !Application.isFocused)return;
        var before=mode;
        if(keys.f7Key.wasPressedThisFrame) mode=Perspective.Native;
        else if(keys.f4Key.wasPressedThisFrame) mode=Perspective.Eyes;
        else if(keys.f5Key.wasPressedThisFrame) mode=Perspective.Rail;
        else if(keys.f1Key.wasPressedThisFrame) mode=Perspective.Route;
        if(before!=mode) Restart();
        int dir=(keys.rightArrowKey.wasPressedThisFrame?1:0)-(keys.leftArrowKey.wasPressedThisFrame?1:0);
        if(dir==0)return;
        if(mode==Perspective.Rail){style=Shots.Cycle(style,dir,12);time=0;}
        if(mode==Perspective.Route){fixedPoint=!fixedPoint;Restart();}
    }

    static Vector3 Limit(Vector3 pivot,Vector3 goal,int layer)
    {
        var d=goal-pivot;
        float distance=d.magnitude;
        if(distance<.01f)return goal;
        return Physics.SphereCast(pivot,.17f,d/distance,out var hit,distance,layer,QueryTriggerInteraction.Ignore)
            ?pivot+d*(Mathf.Max(.06f,hit.distance-.08f)/distance):goal;
    }

    Vector3 Follow(Vector3 focus,Vector3 back,int layer)
    {
        if(length==0 || (trail[head]-focus).sqrMagnitude>.09f)
        {
            head=(head+1)%trail.Length;
            trail[head]=focus;
            length=Mathf.Min(length+1,trail.Length);
        }
        if(!fixedPoint)
        {
            // Travel along the subject's recent path, including ramps, instead of orbiting on the spot.
            var p=trail[Shots.Cycle(head,-Mathf.Min(length-1,9),trail.Length)];
            if((focus-p).sqrMagnitude<1.6f)p=focus+back*2.6f;
            return p+Vector3.up*.64f;
        }
        if(time>=probe)
        {
            probe=time+.32f;
            if(!placed || (station-focus).sqrMagnitude>46 || Physics.Linecast(station,focus,layer,QueryTriggerInteraction.Ignore))
            {
                float best=-1;
                for(int i=0;i<6;i++)
                {
                    var v=Limit(focus,focus+Quaternion.Euler(0,30+60*i,0)*back*4.1f+Vector3.up*1.7f,layer);
                    float score=(v-focus).sqrMagnitude;
                    if(score>best){station=v;best=score;}
                }
            }
        }
        return station;
    }

    public void Pose(StartOfRound round,PlayerControllerB p)
    {
        if(mode==Perspective.Native || !p || p.isPlayerDead || !p.isPlayerControlled || !p.gameplayCamera)return;
        if(subject!=p || outside==p.isInsideFactory){Restart();subject=p;outside=!p.isInsideFactory;}
        if(mode==Perspective.Route && outside)return;
        var eye=p.gameplayCamera.transform;
        var position=eye.position;
        var rotation=eye.rotation;
        float dt=Mathf.Min(.09f,Time.unscaledDeltaTime);
        time+=dt;
        if(mode!=Perspective.Eyes)
        {
            Vector3 focus=Vector3.Lerp(p.transform.position,position,.69f);
            if(placed && (filtered-focus).sqrMagnitude>144){Restart();time=dt;}
            float yaw=p.transform.eulerAngles.y;
            heading=placed ? Mathf.LerpAngle(heading,yaw,1-Mathf.Exp(-dt*(style==10?2:5))) : yaw;
            Quaternion facing=Quaternion.Euler(0,heading,0);
            int layer=round.collidersAndRoomMaskAndDefault;
            Vector3 dest;
            if(mode==Perspective.Route)dest=Follow(focus,facing*Vector3.back,layer);
            else
            {
                var rail=Shots.Rail(style,time);
                dest=p.transform.position+facing*new Vector3(rail.x,rail.y,rail.z);
            }
            float ease=1-Mathf.Exp(-dt*6);
            filtered=Limit(focus,placed?Vector3.Lerp(filtered,dest,ease):dest,layer);
            if((focus-filtered).sqrMagnitude<.018f)return;
            var look=Quaternion.LookRotation(focus-filtered);
            aim=placed?Quaternion.Slerp(aim,look,1-Mathf.Exp(-dt*12)):look;
            placed=true;position=filtered;rotation=aim;
        }
        else if(time>=refresh)
        {
            refresh=time+1;
            hide.Clear();
            hide.Add(p.thisPlayerModel);hide.Add(p.thisPlayerModelLOD1);hide.Add(p.thisPlayerModelLOD2);
            if(p.headCostumeContainer)
                foreach(var r in p.headCostumeContainer.GetComponentsInChildren<Renderer>(true))
                    if(!hide.Contains(r))hide.Add(r);
        }
        borrowed=round.spectateCamera;
        var lens=borrowed.transform;
        original=lens.localPosition;
        orientation=lens.localRotation;
        clip=borrowed.nearClipPlane;
        mask=borrowed.cullingMask;
        lens.SetPositionAndRotation(position,rotation);
        if(mode==Perspective.Eyes)borrowed.nearClipPlane=Mathf.Min(clip,.04f);
    }
    public void BeforeCamera(ScriptableRenderContext _,Camera c)
    {
        if(!borrowed || borrowed!=c || mode!=Perspective.Eyes || !subject || saved.Count>0)return;
        foreach(var part in hide) if(part){saved.Add((part,part.forceRenderingOff));part.forceRenderingOff=true;}
        arms=subject.thisPlayerModelArms;
        if(!arms)return;
        enabled=arms.enabled;off=arms.forceRenderingOff;shadow=arms.shadowCastingMode;
        arms.enabled=true;arms.forceRenderingOff=false;arms.shadowCastingMode=ShadowCastingMode.Off;
        c.cullingMask |= 1<<arms.gameObject.layer;
    }
    public void AfterCamera(ScriptableRenderContext _,Camera c){if(c==borrowed)Restore();}
    public void Restore()
    {
        if(ReferenceEquals(borrowed,null))return;
        if(arms){arms.enabled=enabled;arms.forceRenderingOff=off;arms.shadowCastingMode=shadow;}
        arms=null;
        foreach(var pair in saved)if(pair.part)pair.part.forceRenderingOff=pair.prior;
        saved.Clear();
        if(borrowed)
        {
            borrowed.transform.SetLocalPositionAndRotation(original,orientation);
            borrowed.nearClipPlane=clip;
            borrowed.cullingMask=mask;
        }
        borrowed=null;
    }
}
