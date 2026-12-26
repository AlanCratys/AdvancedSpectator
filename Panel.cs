// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GameNetcodeStuff;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using Avatar=Steamworks.Data.Image;

namespace AlanTeam.Watch;

internal sealed class Panel : IDisposable
{
    readonly HUDManager hud;
    readonly TMP_FontAsset font;
    readonly bool cn, avatars;
    readonly Canvas canvas;
    readonly RectTransform watch;
    readonly Dictionary<ulong,Task<Avatar?>> fetching=new();
    readonly Dictionary<ulong,Texture2D> faces=new();

    // Advanced-Features inspired palette (obsidian translucent + warm amber outline + speaking orange fill)
    static readonly Color plateBg=new(.035f,.038f,.045f,.88f);
    static readonly Color chipBg=new(.05f,.055f,.062f,.86f);
    static readonly Color chipEdge=new(.24f,.25f,.27f,1f);
    static readonly Color rosterBg=new(.035f,.035f,.04f,.86f);
    static readonly Color outlineAmber=new(.96f,.55f,.20f,.65f);
    static readonly Color speakingFill=new(.88f,.42f,.10f,.62f);
    static readonly Color dark=new(.045f,.052f,.064f,.95f);
    static readonly Color amber=new(1f,.64f,.26f,1f);
    static readonly Color softAmber=new(1f,.73f,.47f,1f);
    static readonly Color mint=new(.40f,.92f,.68f,1f);
    static readonly Color rust=new(1f,.34f,.28f,1f);
    static readonly Color softText=new(.86f,.87f,.88f,1f);

    // Top-left spectating target plate (Advanced-Features SingleViewHud style)
    readonly Image targetPlate;
    readonly RawImage targetPhoto;
    readonly Image targetPhotoBg;
    readonly TextMeshProUGUI targetInitial, targetName, targetDetail, targetMode;
    readonly Vector3[] clockCorners=new Vector3[4];
    float targetSpeak, appliedTargetTopY=32f;

    // Bottom-center dead audience bar (Advanced-Features SplitScreenDeadBar style)
    readonly RectTransform deadBar;
    readonly List<DeadChip> deadChips=new();
    int deadCount;

    // Bottom-right living crew roster (Advanced-Features LocalRoster style)
    readonly Image rosterBox;
    readonly TextMeshProUGUI rosterHeading;
    readonly List<RosterRow> rosterRows=new();

    // Hold-Tab interactive spectate target picker overlay
    readonly RectTransform pickerRoot;
    readonly Image pickerBox;
    readonly TextMeshProUGUI pickerTitle, pickerSub;
    readonly List<PickerCard> pickerCards=new();
    int pickerCount;
    static readonly Color pickerDim=new(.012f,.015f,.020f,.44f);
    static readonly Color pickerCardBg=new(.055f,.062f,.076f,.92f);
    static readonly Color pickerCardHover=new(.14f,.12f,.095f,.96f);
    static readonly Color pickerCardActive=new(.22f,.13f,.055f,.94f);
    static readonly Color pickerCardEdge=new(.28f,.31f,.35f,.75f);
    static readonly Color insideTint=new(.56f,.86f,.98f,1f);

    // Top-right styled vote-to-leave early card
    readonly Image votePlate, voteAccent, voteBadge, voteBarTrack, voteBarFill;
    readonly TextMeshProUGUI voteBadgeText, voteTitle, voteSub, voteNote;
    float voteFill, lastRenderedVoteFill=-1f;
    string lastVoteRawText, lastVoteNoteText;
    int lastVoteFallbackCount=-1, lastVoteFallbackReq=-1, lastVoteShownCount=-1, lastVoteShownReq=-1, lastVoteHoldPct=-1;
    bool lastVoteLeaving, lastVoteVoted, lastVoteHolding, lastVoteHostOne, lastVoteExpanded;
    VoteDisplayInfo cachedVoteInfo;

    CanvasGroup native, nativeSpecText, nativeVoteText, nativeVoteCount, nativeVoteMeter;
    float alpha, specTextAlpha, voteTextAlpha, voteCountAlpha, voteMeterAlpha;
    bool added, hidden, specTextAdded, specTextHidden, voteTextAdded, voteTextHidden, voteCountAdded, voteCountHidden, voteMeterAdded, voteMeterHidden;

    internal Panel(HUDManager h,bool chinese,bool pictures)
    {
        hud=h;cn=chinese;avatars=pictures;font=h.spectatingPlayerText.font;
        var go=new GameObject("ALAN Crew",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        Object.DontDestroyOnLoad(go);
        canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
        var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.5f;
        watch=Stretch(canvas.transform,"WatchHUD");
        watch.gameObject.SetActive(false);

        // 1. Top-left target plate
        targetPlate=BlockTopLeft(watch,"TargetPlate",28,32,496,106,plateBg);
        Outline(targetPlate.rectTransform,outlineAmber,1f);
        targetPhotoBg=BlockTopLeft(targetPlate.transform,"AvatarBg",12,12,52,52,new Color(.14f,.16f,.20f,1f));
        targetInitial=TextTopLeft(targetPhotoBg.transform,0,0,52,52,22,Color.white,true);
        targetPhoto=TopLeft(targetPlate.transform,"Avatar",12,12,52,52).gameObject.AddComponent<RawImage>();
        targetPhoto.raycastTarget=false;targetPhoto.uvRect=new Rect(0,1,1,-1);targetPhoto.enabled=false;
        targetName=TextTopLeft(targetPlate.transform,74,10,408,32,24,Color.white);
        targetName.fontStyle=FontStyles.Bold;
        targetDetail=TextTopLeft(targetPlate.transform,74,40,408,24,17,softAmber);
        targetMode=TextTopLeft(targetPlate.transform,12,72,472,26,16,softText);
        targetMode.enableAutoSizing=true;targetMode.fontSizeMin=13;targetMode.fontSizeMax=16;

        // 2. Bottom-center dead player chip bar
        deadBar=(RectTransform)new GameObject("DeadAudienceBar",typeof(RectTransform)).transform;
        deadBar.SetParent(watch,false);
        deadBar.anchorMin=new Vector2(0,0);deadBar.anchorMax=new Vector2(1,0);deadBar.pivot=new Vector2(.5f,0);
        deadBar.anchoredPosition=new Vector2(0,12);
        deadBar.sizeDelta=new Vector2(0,42);

        // 3. Bottom-right living crew roster
        rosterBox=new GameObject("LivingRoster",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        rosterBox.transform.SetParent(watch,false);
        rosterBox.raycastTarget=false;rosterBox.color=rosterBg;
        var rr=rosterBox.rectTransform;
        rr.anchorMin=rr.anchorMax=rr.pivot=new Vector2(1,0);
        rr.anchoredPosition=new Vector2(-20,66);
        rr.sizeDelta=new Vector2(232,48);
        Outline(rr,new Color(.96f,.55f,.20f,.55f),1f);
        rosterHeading=TextTopLeft(rosterBox.transform,10,5,240,28,17,amber);
        rosterHeading.fontStyle=FontStyles.Bold;
        rosterHeading.enableAutoSizing=true;rosterHeading.fontSizeMin=12;rosterHeading.fontSizeMax=17;
        rosterBox.gameObject.SetActive(false);

        // 3b. Hold-Tab centered interactive spectate target selector
        pickerRoot=Stretch(canvas.transform,"TargetPickerOverlay");
        var dim=pickerRoot.gameObject.AddComponent<Image>();
        dim.raycastTarget=false;dim.color=pickerDim;
        pickerBox=Block(pickerRoot,0,0,640,260,plateBg);
        Outline(pickerBox.rectTransform,outlineAmber,1.5f);
        pickerTitle=TextTopLeft(pickerBox.transform,22,14,380,30,22,amber);
        pickerTitle.fontStyle=FontStyles.Bold;
        pickerSub=TextTopLeft(pickerBox.transform,22,16,380,26,15,softText);
        pickerSub.alignment=TextAlignmentOptions.MidlineRight;
        pickerRoot.gameObject.SetActive(false);

        // 4. Top-right vote-to-leave card (mirrors top-left targetPlate)
        votePlate=new GameObject("VoteLeavePlate",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        votePlate.transform.SetParent(watch,false);
        votePlate.raycastTarget=false;votePlate.color=plateBg;
        var vr=votePlate.rectTransform;
        vr.anchorMin=vr.anchorMax=vr.pivot=new Vector2(1,1);
        vr.anchoredPosition=new Vector2(-28,-32);
        vr.sizeDelta=new Vector2(368,74);
        Outline(vr,outlineAmber,1f);
        voteAccent=BlockTopLeft(votePlate.transform,"Accent",0,0,4,74,amber);
        voteBadge=BlockTopLeft(votePlate.transform,"KeyBadge",12,14,64,28,new Color(.11f,.13f,.16f,.92f));
        Outline(voteBadge.rectTransform,new Color(.96f,.55f,.20f,.55f),1f);
        voteBadgeText=TextTopLeft(voteBadge.transform,0,0,64,28,15,amber,true);
        voteBadgeText.fontStyle=FontStyles.Bold;
        voteTitle=TextTopLeft(votePlate.transform,86,10,270,28,18,Color.white);
        voteTitle.fontStyle=FontStyles.Bold;
        voteSub=TextTopLeft(votePlate.transform,86,38,270,24,15,softAmber);
        voteNote=TextTopLeft(votePlate.transform,12,64,344,24,14,amber);
        voteNote.enableAutoSizing=true;voteNote.fontSizeMin=12;voteNote.fontSizeMax=14;
        voteNote.gameObject.SetActive(false);
        voteBarTrack=BlockTopLeft(votePlate.transform,"ProgressTrack",4,68,364,5,new Color(1f,1f,1f,.08f));
        voteBarFill=BlockTopLeft(voteBarTrack.transform,"ProgressFill",0,0,364,5,amber);
        var vf=voteBarFill.rectTransform;
        vf.anchorMin=vf.anchorMax=vf.pivot=new Vector2(0f,.5f);
        vf.anchoredPosition=Vector2.zero;
        vf.localScale=new Vector3(0f,1f,1f);
        votePlate.gameObject.SetActive(false);
    }

    static RectTransform Stretch(Transform parent,string name)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
        r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
        return r;
    }
    static void Place(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);
    }
    static void PlaceTopLeft(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);
    }
    static RectTransform Frame(Transform parent,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject("Layer",typeof(RectTransform)).transform;
        r.SetParent(parent,false);Place(r,x,y,w,h);return r;
    }
    static RectTransform TopLeft(Transform parent,string name,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);PlaceTopLeft(r,x,y,w,h);return r;
    }
    static Image Block(Transform parent,float x,float y,float w,float h,Color color)
    {
        var img=Frame(parent,x,y,w,h).gameObject.AddComponent<Image>();
        img.raycastTarget=false;img.color=color;return img;
    }
    static Image BlockTopLeft(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var img=TopLeft(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        img.raycastTarget=false;img.color=color;return img;
    }
    static void Outline(RectTransform parent,Color color,float t)
    {
        Edge(parent,"Top",0,1,1,1,0,-t,0,0,color);
        Edge(parent,"Bottom",0,0,1,0,0,0,0,t,color);
        Edge(parent,"Left",0,0,0,1,0,0,t,0,color);
        Edge(parent,"Right",1,0,1,1,-t,0,0,0,color);
    }
    static void Edge(RectTransform parent,string n,float x0,float y0,float x1,float y1,float l,float b,float r,float top,Color c)
    {
        var img=new GameObject("Edge_"+n,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent,false);img.raycastTarget=false;img.color=c;
        var rt=img.rectTransform;
        rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);
        rt.offsetMin=new Vector2(l,b);rt.offsetMax=new Vector2(r,top);
    }
    TextMeshProUGUI Text(Transform parent,float x,float y,float w,float h,float size,Color color,bool center=false)
    {
        var t=Frame(parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        ConfigureText(t,size,color,center);return t;
    }
    TextMeshProUGUI TextTopLeft(Transform parent,float x,float y,float w,float h,float size,Color color,bool center=false)
    {
        var t=TopLeft(parent,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        ConfigureText(t,size,color,center);return t;
    }
    void ConfigureText(TextMeshProUGUI t,float size,Color color,bool center)
    {
        t.font=font;t.fontSharedMaterial=hud.spectatingPlayerText.fontSharedMaterial;
        t.fontSize=size;t.color=color;t.raycastTarget=false;t.richText=false;
        t.alignment=center?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;
        t.overflowMode=TextOverflowModes.Ellipsis;t.enableWordWrapping=false;
    }
    Texture2D Face(ulong id)
    {
        if(!avatars || id==0 || !SteamClient.IsValid)return null;
        if(faces.TryGetValue(id,out var tex))return tex;
        if(!fetching.TryGetValue(id,out var pending))
        {
            if(faces.Count+fetching.Count>=64)return null;
            try{fetching[id]=SteamFriends.GetSmallAvatarAsync(id);}catch{faces[id]=null;}
            return null;
        }
        if(!pending.IsCompleted)return null;
        fetching.Remove(id);
        if(pending.Status==TaskStatus.RanToCompletion && pending.Result is Avatar data)
        {
            tex=new Texture2D((int)data.Width,(int)data.Height,TextureFormat.RGBA32,false);
            tex.LoadRawTextureData(data.Data);tex.Apply(false,true);
        }
        else if(pending.IsFaulted){_ = pending.Exception;}
        return faces[id]=tex;
    }
    static string InitialOf(string name) =>
        string.IsNullOrEmpty(name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant();

    static float VoiceIntensity(StartOfRound round,PlayerControllerB p,PlayerControllerB local)
    {
        if(!p)return 0f;
        try
        {
            var state=p.voicePlayerState;
            if(p==local)
            {
                var chat=round ? round.voiceChatModule : null;
                if(!chat || !chat.isActiveAndEnabled || chat.IsMuted || string.IsNullOrEmpty(chat.LocalPlayerName))return 0f;
                state=chat.FindPlayer(chat.LocalPlayerName);
            }
            if(state==null)return 0f;
            if(!state.IsLocalPlayer)
            {
                var playback=state.Playback;
                if(playback==null || (playback is Object pbObj && !pbObj))return 0f;
            }
            if(!state.IsSpeaking)return 0f;
            return Mathf.Clamp01(0.35f + state.Amplitude * 3.2f);
        }
        catch(NullReferenceException){return 0f;}
        catch(MissingReferenceException){return 0f;}
    }

    sealed class DeadChip
    {
        internal RectTransform root;
        internal Image bg, avatarBg;
        internal RawImage avatar;
        internal TextMeshProUGUI initial, name;
        internal PlayerControllerB player;
        internal ulong steamId;
        internal float speak, nameWidth;
    }
    sealed class RosterRow
    {
        internal Image bg, marker;
        internal TextMeshProUGUI name;
    }
    sealed class PickerCard
    {
        internal Image bg, accent, avatarBg, hoverTop, hoverBot, hoverLeft, hoverRight;
        internal RawImage avatar;
        internal TextMeshProUGUI initial, name, status, hotkey;
        internal PlayerControllerB player;
        internal ulong steamId;
        internal float speak;
    }

    PickerCard CreatePickerCard()
    {
        var bg=BlockTopLeft(pickerBox.transform,"PickCard",0,0,276,58,pickerCardBg);
        var rt=bg.rectTransform;
        var top=MakeEdge(rt,"HTop",0,1,1,1,0,-1.5f,0,0,pickerCardEdge);
        var bot=MakeEdge(rt,"HBot",0,0,1,0,0,0,0,1.5f,pickerCardEdge);
        var left=MakeEdge(rt,"HLeft",0,0,0,1,0,0,1.5f,0,pickerCardEdge);
        var right=MakeEdge(rt,"HRight",1,0,1,1,-1.5f,0,0,0,pickerCardEdge);
        var acc=BlockTopLeft(bg.transform,"Accent",0,0,4,58,amber);
        var abg=BlockTopLeft(bg.transform,"AvatarBg",12,9,40,40,Color.gray);
        var ini=TextTopLeft(abg.transform,0,0,40,40,18,Color.white,true);
        var av=TopLeft(bg.transform,"Avatar",12,9,40,40).gameObject.AddComponent<RawImage>();
        av.raycastTarget=false;av.uvRect=new Rect(0,1,1,-1);av.enabled=false;
        var nm=TextTopLeft(bg.transform,60,6,184,26,18,Color.white);
        nm.fontStyle=FontStyles.Bold;
        var st=TextTopLeft(bg.transform,60,32,206,20,13,softText);
        var hk=TextTopLeft(bg.transform,248,6,20,20,13,new Color(.70f,.73f,.78f,.72f),true);
        return new PickerCard{
            bg=bg,accent=acc,avatarBg=abg,hoverTop=top,hoverBot=bot,hoverLeft=left,hoverRight=right,
            avatar=av,initial=ini,name=nm,status=st,hotkey=hk
        };
    }

    static Image MakeEdge(RectTransform parent,string n,float x0,float y0,float x1,float y1,float l,float b,float r,float top,Color c)
    {
        var img=new GameObject("Edge_"+n,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent,false);img.raycastTarget=false;img.color=c;
        var rt=img.rectTransform;
        rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);
        rt.offsetMin=new Vector2(l,b);rt.offsetMax=new Vector2(r,top);
        return img;
    }

    DeadChip CreateDeadChip()
    {
        var bg=BlockTopLeft(deadBar,"DeadChip",0,0,128,34,chipBg);
        Outline(bg.rectTransform,chipEdge,1f);
        var abg=BlockTopLeft(bg.transform,"AvatarBg",5,5,24,24,Color.gray);
        var ini=TextTopLeft(abg.transform,0,0,24,24,14,Color.white,true);
        var av=TopLeft(bg.transform,"Avatar",5,5,24,24).gameObject.AddComponent<RawImage>();
        av.raycastTarget=false;av.uvRect=new Rect(0,1,1,-1);av.enabled=false;
        var nm=TextTopLeft(bg.transform,34,0,150,34,15,softText);
        return new DeadChip{root=bg.rectTransform,bg=bg,avatarBg=abg,avatar=av,initial=ini,name=nm};
    }

    RosterRow CreateRosterRow()
    {
        var bg=BlockTopLeft(rosterBox.transform,"CrewRow",8,36,204,32,new Color(1,1,1,.045f));
        var mk=BlockTopLeft(bg.transform,"Current",0,0,3,32,amber);
        var nm=TextTopLeft(bg.transform,12,0,184,32,18,softText);
        return new RosterRow{bg=bg,marker=mk,name=nm};
    }

    void SuppressVanillaSpectateBoxes()
    {
        if(hud.SpectateBoxesContainer)
        {
            if(!hidden)
            {
                native=hud.SpectateBoxesContainer.GetComponent<CanvasGroup>();added=!native;
                if(added)native=hud.SpectateBoxesContainer.gameObject.AddComponent<CanvasGroup>();
                alpha=native.alpha;hidden=true;
            }
            if(native && native.alpha!=0f)native.alpha=0f;
        }
        SuppressCanvas(hud.spectatingPlayerText,ref nativeSpecText,ref specTextAlpha,ref specTextAdded,ref specTextHidden);
        SuppressCanvas(hud.holdButtonToEndGameEarlyText,ref nativeVoteText,ref voteTextAlpha,ref voteTextAdded,ref voteTextHidden);
        SuppressCanvas(hud.holdButtonToEndGameEarlyVotesText,ref nativeVoteCount,ref voteCountAlpha,ref voteCountAdded,ref voteCountHidden);
        SuppressCanvas(hud.holdButtonToEndGameEarlyMeter,ref nativeVoteMeter,ref voteMeterAlpha,ref voteMeterAdded,ref voteMeterHidden);
    }

    internal static bool IsSlotDisconnected(StartOfRound r,int slotIndex,PlayerControllerB p)
    {
        if(!p)return true;
        if(p.isPlayerControlled)return false;
        var map=r ? r.ClientPlayerList : null;
        bool hasList=map!=null && map.Count>0;
        bool inList=false;
        if(hasList)
        {
            if(map.TryGetValue(p.actualClientId,out int mapped) && mapped==slotIndex)
                inList=true;
            else
                inList=map.ContainsValue(slotIndex);
        }
        return UiCompat.IsDisconnectedSlot(p.disconnectedMidGame,p.isPlayerControlled,hasList,inList);
    }

    void UpdateVoteCard(StartOfRound r,PlayerControllerB local,float dt)
    {
        var tod=TimeOfDay.Instance;
        bool hasTime=r && r.currentLevel && r.currentLevel.planetHasTime;
        bool canShow=hasTime && !r.inShipPhase && !r.shipIsLeaving && local && local.isPlayerDead && r.livingPlayers>0
            && hud && hud.holdButtonToEndGameEarlyText
            && (hud.holdButtonToEndGameEarlyText.enabled || (tod && (tod.votedShipToLeaveEarlyThisRound || tod.shipLeavingAlertCalled || tod.votesForShipToLeaveEarly>0)));
        if(votePlate.gameObject.activeSelf!=canShow)
        {
            votePlate.gameObject.SetActive(canShow);
            if(canShow)lastVoteShownReq=-1;
        }
        if(!canShow){voteFill=0f;lastRenderedVoteFill=-1f;return;}

        int rawVotes=tod ? Mathf.Max(0,tod.votesForShipToLeaveEarly) : 0;
        int fallbackRequired=deadCount>0 ? deadCount : Mathf.Max(1,r.connectedPlayersAmount+1-r.livingPlayers);
        string rawVotesText=hud.holdButtonToEndGameEarlyVotesText ? hud.holdButtonToEndGameEarlyVotesText.text : null;
        if(!string.Equals(rawVotesText,lastVoteRawText,StringComparison.Ordinal)
            || rawVotes!=lastVoteFallbackCount || fallbackRequired!=lastVoteFallbackReq)
        {
            lastVoteRawText=rawVotesText;
            lastVoteFallbackCount=rawVotes;
            lastVoteFallbackReq=fallbackRequired;
            cachedVoteInfo=UiCompat.ParseVoteInfo(rawVotesText,rawVotes,fallbackRequired);
        }

        bool hostOneVote=ModCompat.IsAntiCheatHostOneVote(r);
        int votes=Mathf.Max(rawVotes,cachedVoteInfo.Votes);
        int required=hostOneVote ? 1 : cachedVoteInfo.Required;
        bool leavingEarly=tod && tod.shipLeavingAlertCalled;
        bool voted=tod && tod.votedShipToLeaveEarlyThisRound;
        float rawFill=leavingEarly || voted
            ? 1f
            : (hud.holdButtonToEndGameEarlyMeter && hud.holdButtonToEndGameEarlyMeter.gameObject.activeSelf
                ? Mathf.Clamp01(hud.holdButtonToEndGameEarlyMeter.fillAmount)
                : 0f);

        if(dt>0f)
        {
            float rate=rawFill>voteFill ? 24f : 14f;
            voteFill=Mathf.Lerp(voteFill,rawFill,1f-Mathf.Exp(-dt*rate));
            if(Mathf.Abs(voteFill-rawFill)<.004f)voteFill=rawFill;
        }
        else if(Mathf.Abs(rawFill-voteFill)>.5f)
        {
            voteFill=rawFill;
        }

        bool holding=!leavingEarly && !voted && rawFill>.01f;
        int holdPct=holding ? Mathf.Clamp(Mathf.FloorToInt(rawFill*100f),1,99) : 0;
        string noteText=string.Empty;
        if(!leavingEarly)
        {
            if(cachedVoteInfo.ExtraNote.Length>0)noteText=cachedVoteInfo.ExtraNote;
            else if(hostOneVote && !voted)noteText=cn?"你是房主，投票直接起飞！":"Host: 1 vote triggers autopilot!";
        }

        bool stateChanged=leavingEarly!=lastVoteLeaving || voted!=lastVoteVoted || holding!=lastVoteHolding
            || holdPct!=lastVoteHoldPct || votes!=lastVoteShownCount || required!=lastVoteShownReq
            || hostOneVote!=lastVoteHostOne || !string.Equals(noteText,lastVoteNoteText,StringComparison.Ordinal);

        if(stateChanged)
        {
            lastVoteLeaving=leavingEarly;
            lastVoteVoted=voted;
            lastVoteHolding=holding;
            lastVoteHoldPct=holdPct;
            lastVoteShownCount=votes;
            lastVoteShownReq=required;
            lastVoteHostOne=hostOneVote;
            lastVoteNoteText=noteText;

            bool showNote=noteText.Length>0;
            if(showNote!=lastVoteExpanded)
            {
                lastVoteExpanded=showNote;
                float h=showNote ? 96f : 74f;
                votePlate.rectTransform.sizeDelta=new Vector2(368f,h);
                voteAccent.rectTransform.sizeDelta=new Vector2(4f,h);
                PlaceTopLeft(voteBarTrack.rectTransform,4f,h-6f,364f,5f);
                voteNote.gameObject.SetActive(showNote);
            }
            if(showNote)
            {
                voteNote.text="★ "+noteText;
                voteNote.color=hostOneVote ? amber : softAmber;
            }

            if(leavingEarly)
            {
                voteAccent.color=voteBarFill.color=voteBadgeText.color=rust;
                voteBadgeText.text="!";
                voteTitle.text=cn?"飞船即将提前起飞":"SHIP LEAVING EARLY";
                voteSub.text=cn?$"已触发提前返航  ·  {votes}/{required} 票":$"EARLY DEPARTURE  ·  {votes}/{required}";
                voteSub.color=rust;
            }
            else if(voted)
            {
                voteAccent.color=voteBarFill.color=voteBadgeText.color=mint;
                voteBadgeText.text="✓";
                voteTitle.text=cn?"已投票提前返航":"VOTED TO LEAVE EARLY";
                voteSub.text=cn?$"当前票数 {votes} / {required}  ·  等待其他阵亡队友":$"VOTES {votes} / {required}  ·  WAITING ON CREW";
                voteSub.color=mint;
            }
            else
            {
                voteBadgeText.color=amber;
                voteBadgeText.text=cn?"右键":"RMB";
                voteTitle.text=holding
                    ? (cn?$"正在确认提前返航… {holdPct}%":$"HOLDING TO VOTE… {holdPct}%")
                    : (hostOneVote
                        ? (cn?"按住右键 · 房主一票起飞":"HOLD RMB · HOST FORCE LEAVE")
                        : (cn?"按住右键 · 投票提前返航":"HOLD RMB · VOTE TO LEAVE"));
                voteSub.text=hostOneVote
                    ? (cn?"房主权限 · 长按右键立即返航":"HOST OVERRIDE · 1 VOTE TO LEAVE")
                    : (votes>0
                        ? (cn?$"当前票数 {votes} / {required}  ·  长按右键附议":$"VOTES {votes} / {required}  ·  HOLD RMB TO JOIN")
                        : (cn?$"当前票数 0 / {required}  ·  长按发起投票":$"VOTES 0 / {required}  ·  HOLD TO VOTE"));
                voteSub.color=hostOneVote ? amber : softAmber;
            }
        }

        if(!leavingEarly && !voted)
        {
            Color stateColor=holding ? Color.Lerp(amber,mint,voteFill) : amber;
            voteAccent.color=voteBarFill.color=stateColor;
        }
        float clampedFill=Mathf.Clamp01(voteFill);
        if(Mathf.Abs(clampedFill-lastRenderedVoteFill)>.0005f)
        {
            lastRenderedVoteFill=clampedFill;
            voteBarFill.rectTransform.localScale=new Vector3(clampedFill,1f,1f);
        }
    }

    static bool IsHierarchyVisible(Transform t)
    {
        for(Transform cur=t;cur!=null;cur=cur.parent)
        {
            var cg=cur.GetComponent<CanvasGroup>();
            if(cg && cg.alpha<=.05f)return false;
        }
        return true;
    }

    void UpdateTargetPlatePosition()
    {
        float desiredTop=32f;
        var canvasRect=(RectTransform)canvas.transform;
        float canvasW=canvasRect.rect.width;
        float canvasH=canvasRect.rect.height;

        if(hud && hud.clockNumber && hud.clockNumber.gameObject.activeInHierarchy
            && hud.clockNumber.enabled && !string.IsNullOrEmpty(hud.clockNumber.text)
            && IsHierarchyVisible(hud.clockNumber.transform))
        {
            var clockRt=hud.clockNumber.rectTransform;
            // Encompass both vanilla Box (1 level) and custom wide top-left clocks such as PikminStyledClock (ClockUI/Icon/Number, 2 levels).
            for(int depth=0;depth<2;depth++)
            {
                if(clockRt.parent is RectTransform parentRt
                    && parentRt.rect.width>10f && parentRt.rect.width<=760f
                    && parentRt.rect.height>10f && parentRt.rect.height<=220f)
                {
                    clockRt=parentRt;
                }
                else break;
            }

            var clockCanvas=clockRt.GetComponentInParent<Canvas>();
            Camera clockCam=clockCanvas && clockCanvas.renderMode!=RenderMode.ScreenSpaceOverlay ? clockCanvas.worldCamera : null;
            clockRt.GetWorldCorners(clockCorners);

            float minX=float.PositiveInfinity, maxX=float.NegativeInfinity;
            float minY=float.PositiveInfinity, maxY=float.NegativeInfinity;
            bool ok=true;
            for(int i=0;i<4;i++)
            {
                Vector2 screenPt=RectTransformUtility.WorldToScreenPoint(clockCam,clockCorners[i]);
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screenPt,null,out Vector2 localPt))
                {
                    ok=false;
                    break;
                }
                if(localPt.x<minX)minX=localPt.x;
                if(localPt.x>maxX)maxX=localPt.x;
                if(localPt.y<minY)minY=localPt.y;
                if(localPt.y>maxY)maxY=localPt.y;
            }
            if(ok)
            {
                float leftFromLeft=minX+canvasW*.5f;
                float rightFromLeft=maxX+canvasW*.5f;
                float topFromTop=canvasH*.5f-maxY;
                float bottomFromTop=canvasH*.5f-minY;
                bool overlapsTopLeft=rightFromLeft>20f && leftFromLeft<540f && topFromTop<220f && bottomFromTop>20f && bottomFromTop<260f;
                desiredTop=UiCompat.ComputeTargetPlateTopY(32f,overlapsTopLeft,bottomFromTop,canvasH,106f,10f);
            }
        }

        if(Mathf.Abs(desiredTop-appliedTargetTopY)>.5f)
        {
            appliedTargetTopY=desiredTop;
            targetPlate.rectTransform.anchoredPosition=new Vector2(28f,-desiredTop);
        }
    }

    public void Draw(StartOfRound r,PlayerControllerB local,PlayerControllerB target,bool expanded,string mode,string toggleHint,bool externalSpectate=false)
    {
        if(!watch.gameObject.activeSelf)watch.gameObject.SetActive(true);
        SuppressVanillaSpectateBoxes();
        UpdateTargetPlatePosition();

        int living=0, totalDead=0;
        deadCount=0;
        var all=r.allPlayerScripts;
        for(int i=0;i<all.Length;i++)
        {
            var p=all[i];
            if(IsSlotDisconnected(r,i,p))continue;
            if(p.isPlayerDead)
            {
                totalDead++;
                if(deadCount>=48)continue;
                if(deadCount==deadChips.Count)deadChips.Add(CreateDeadChip());
                var chip=deadChips[deadCount++];
                chip.player=p;
                chip.steamId=p.playerSteamId;
                chip.root.gameObject.SetActive(true);
                string u=string.IsNullOrEmpty(p.playerUsername)?"?":p.playerUsername;
                if(chip.name.text!=u)
                {
                    chip.name.text=u;
                    chip.initial.text=InitialOf(u);
                    chip.nameWidth=Mathf.Min(Mathf.Ceil(chip.name.GetPreferredValues(u,4096,0).x),160f);
                }
                chip.avatarBg.color=Color.HSVToRGB((p.playerClientId * .137f) % 1f,.45f,.55f);
            }
            else if(p.isPlayerControlled)
            {
                living++;
            }
        }
        for(int i=deadCount;i<deadChips.Count;i++)deadChips[i].root.gameObject.SetActive(false);

        // Layout bottom-center dead audience bar
        deadBar.gameObject.SetActive(deadCount>0);
        if(deadCount>0)
        {
            float barWidth=((RectTransform)canvas.transform).rect.width;
            const float pad=5f, avatar=24f, gap=6f, chipH=34f;
            float full=0f, compact=0f;
            for(int i=0;i<deadCount;i++){full+=pad*3+avatar+deadChips[i].nameWidth+gap;compact+=chipH+gap;}
            bool showNames=(full-gap)<=barWidth-32f;
            float x=Mathf.Round((barWidth-((showNames?full:compact)-gap))*.5f);
            for(int i=0;i<deadCount;i++)
            {
                var chip=deadChips[i];
                float w=showNames ? pad*3+avatar+chip.nameWidth : chipH;
                PlaceTopLeft(chip.root,x,4,w,chipH);
                float aLeft=showNames ? pad : Mathf.Round((chipH-avatar)*.5f);
                PlaceTopLeft(chip.avatar.rectTransform,aLeft,5,avatar,avatar);
                PlaceTopLeft(chip.avatarBg.rectTransform,aLeft,5,avatar,avatar);
                chip.name.gameObject.SetActive(showNames);
                PlaceTopLeft(chip.name.rectTransform,pad*2+avatar,0,chip.nameWidth,chipH);
                x+=w+gap;
            }
        }

        // Top-left spectating target plate (supports living teammates + external spectator targets such as SpectateEnemies)
        if(target!=null)
        {
            if(!targetPlate.gameObject.activeSelf)targetPlate.gameObject.SetActive(true);
            string uname=string.IsNullOrEmpty(target.playerUsername)?"?":target.playerUsername;
            if(targetName.text!=uname){targetName.text=uname;targetInitial.text=InitialOf(uname);}
            targetPhotoBg.color=Color.HSVToRGB((target.playerClientId * .137f) % 1f,.45f,.55f);
            targetDetail.text=cn?$"正在观战  |  存活 {living} · 阵亡 {totalDead}":$"SPECTATING  |  {living} ALIVE · {totalDead} DEAD";
            if(ModCompat.HasSpectateEnemies && hud && hud.holdButtonToEndGameEarlyText)
            {
                string swapTip=UiCompat.ExtractExternalControlHint(hud.holdButtonToEndGameEarlyText.text,cn);
                int cut=swapTip.IndexOf("  ·  ",StringComparison.Ordinal);
                if(cut>0)swapTip=swapTip.Substring(0,cut);
                targetMode.text=swapTip.Length>0 && !string.IsNullOrEmpty(mode) ? $"{mode} · {swapTip}" : mode;
            }
            else
            {
                targetMode.text=mode;
            }
            var face=Face(target.playerSteamId);
            targetPhoto.texture=face;targetPhoto.enabled=face!=null;
            targetPhotoBg.gameObject.SetActive(face==null);
        }
        else
        {
            string rawExt=hud && hud.spectatingPlayerText ? hud.spectatingPlayerText.text : null;
            var ext=UiCompat.ParseExternalTarget(rawExt);
            bool showExt=externalSpectate && ext.Valid;
            if(targetPlate.gameObject.activeSelf!=showExt)targetPlate.gameObject.SetActive(showExt);
            if(showExt)
            {
                targetSpeak=0f;
                targetPlate.color=plateBg;
                targetPhoto.enabled=false;
                targetPhotoBg.gameObject.SetActive(true);
                targetPhotoBg.color=new Color(.52f,.18f,.14f,1f);
                if(targetName.text!=ext.Name){targetName.text=ext.Name;targetInitial.text=InitialOf(ext.Name);}
                string detail=cn?"观察怪物":"SPECTATING ENEMY";
                if(ext.Zoom.Length>0)detail+="  |  "+ext.Zoom;
                if(ext.Secondary.Length>0)detail+="  ·  "+ext.Secondary;
                targetDetail.text=detail;
                string extHint=UiCompat.ExtractExternalControlHint(hud && hud.holdButtonToEndGameEarlyText ? hud.holdButtonToEndGameEarlyText.text : null,cn);
                if(extHint.Length==0)extHint=cn?"E 切回队友 · 右键 手电 · 滚轮 缩放":"E Players · RMB Light · Scroll Zoom";
                if(!string.IsNullOrEmpty(toggleHint))extHint+=cn?$" · {toggleHint} 卡片":$" · {toggleHint} Cards";
                targetMode.text=extHint;
            }
        }

        // Bottom-right living crew roster
        bool showRoster=expanded && living>0;
        rosterBox.gameObject.SetActive(showRoster);
        if(showRoster)
        {
            int count=Mathf.Min(48,living);
            int cols=count<=8?1:count<=16?2:count<=24?3:count<=32?4:5;
            int perCol=(count+cols-1)/cols;
            rosterBox.rectTransform.sizeDelta=new Vector2(16+cols*212,46+perCol*35);
            string keyStr=string.IsNullOrEmpty(toggleHint)?"":(cols==1
                ? $"  [{toggleHint}] "+(cn?"长按选人":"HOLD PICK")
                : $"  [{toggleHint}] "+(cn?"收起 · 长按选人":"HIDE · HOLD PICK"));
            rosterHeading.text=(cn?$"存活船员 ({living})":$"ALIVE ({living})")+keyStr;
            rosterHeading.rectTransform.sizeDelta=new Vector2(Mathf.Max(204,cols*212-4),28);

            int idx=0;
            for(int i=0;i<all.Length && idx<count;i++)
            {
                var p=all[i];
                if(IsSlotDisconnected(r,i,p) || p.isPlayerDead || !p.isPlayerControlled)continue;
                if(idx==rosterRows.Count)rosterRows.Add(CreateRosterRow());
                var row=rosterRows[idx];
                row.bg.gameObject.SetActive(true);
                PlaceTopLeft(row.bg.rectTransform,8+(idx/perCol)*212,36+(idx%perCol)*35,204,32);
                bool current=p==target;
                row.marker.gameObject.SetActive(current);
                row.bg.color=current?new Color(.96f,.55f,.20f,.18f):new Color(1,1,1,.045f);
                row.name.color=current?new Color(.98f,.86f,.70f,1f):softText;
                string u=string.IsNullOrEmpty(p.playerUsername)?"?":p.playerUsername;
                if(row.name.text!=u)row.name.text=u;
                idx++;
            }
            for(int i=idx;i<rosterRows.Count;i++)rosterRows[i].bg.gameObject.SetActive(false);
        }

        // Top-right styled vote-to-leave card
        UpdateVoteCard(r,local,0f);
    }

    public void TickVoice(StartOfRound r,PlayerControllerB local,PlayerControllerB target,float dt)
    {
        if(!watch.gameObject.activeSelf)return;
        SuppressVanillaSpectateBoxes();
        UpdateVoteCard(r,local,dt);

        for(int i=0;i<deadCount;i++)
        {
            var chip=deadChips[i];
            float v=VoiceIntensity(r,chip.player,local);
            float rate=v>chip.speak ? .05f : .22f;
            chip.speak=Mathf.Lerp(chip.speak,v,1f-Mathf.Exp(-dt/rate));
            if(Mathf.Abs(chip.speak-v)<.005f)chip.speak=v;
            chip.bg.color=Color.Lerp(chipBg,speakingFill,chip.speak);
            var face=Face(chip.steamId);
            if(chip.avatar.texture!=face)chip.avatar.texture=face;
            bool hasFace=face!=null;
            if(chip.avatar.enabled!=hasFace){chip.avatar.enabled=hasFace;chip.avatarBg.gameObject.SetActive(!hasFace);}
        }

        if(target!=null && targetPlate.gameObject.activeSelf)
        {
            float tv=VoiceIntensity(r,target,local);
            float rate=tv>targetSpeak ? .05f : .22f;
            targetSpeak=Mathf.Lerp(targetSpeak,tv,1f-Mathf.Exp(-dt/rate));
            targetPlate.color=Color.Lerp(plateBg,speakingFill,targetSpeak);
            var face=Face(target.playerSteamId);
            if(targetPhoto.texture!=face)targetPhoto.texture=face;
            bool hasFace=face!=null;
            if(targetPhoto.enabled!=hasFace){targetPhoto.enabled=hasFace;targetPhotoBg.gameObject.SetActive(!hasFace);}
        }
    }

    public bool TickPicker(
        StartOfRound r,
        PlayerControllerB local,
        PlayerControllerB currentTarget,
        Func<PlayerControllerB,bool> isInsideFacility,
        string holdKeyLabel,
        Mouse mouse,
        Keyboard keys,
        float dt,
        out PlayerControllerB picked)
    {
        picked=null;
        if(!r || r.allPlayerScripts==null)
        {
            HidePicker();
            return false;
        }

        pickerCount=0;
        var all=r.allPlayerScripts;
        for(int i=0;i<all.Length && pickerCount<48;i++)
        {
            var p=all[i];
            if(IsSlotDisconnected(r,i,p) || p.isPlayerDead || !p.isPlayerControlled)continue;
            if(pickerCount==pickerCards.Count)pickerCards.Add(CreatePickerCard());
            var card=pickerCards[pickerCount++];
            card.player=p;
            card.steamId=p.playerSteamId;
            card.bg.gameObject.SetActive(true);
            string u=string.IsNullOrEmpty(p.playerUsername)?"?":p.playerUsername;
            if(card.name.text!=u){card.name.text=u;card.initial.text=InitialOf(u);}
            card.avatarBg.color=Color.HSVToRGB((p.playerClientId * .137f) % 1f,.45f,.55f);
            var face=Face(card.steamId);
            if(card.avatar.texture!=face)card.avatar.texture=face;
            bool hasFace=face!=null;
            if(card.avatar.enabled!=hasFace){card.avatar.enabled=hasFace;card.avatarBg.gameObject.SetActive(!hasFace);}
        }
        for(int i=pickerCount;i<pickerCards.Count;i++)pickerCards[i].bg.gameObject.SetActive(false);

        if(pickerCount==0)
        {
            HidePicker();
            return false;
        }

        if(!pickerRoot.gameObject.activeSelf)pickerRoot.gameObject.SetActive(true);
        const float cardW=276f, cardH=58f, gapX=10f, gapY=8f, padX=22f, headH=58f, padBot=20f;
        int cols=UiCompat.PickerColumns(pickerCount);
        int rowCount=(pickerCount+cols-1)/cols;
        float gridW=cols*cardW+(cols-1)*gapX;
        float boxW=Mathf.Max(520f,padX*2f+gridW);
        float boxH=headH+rowCount*cardH+(rowCount-1)*gapY+padBot;
        Place(pickerBox.rectTransform,0f,0f,boxW,boxH);

        float titleW=Mathf.Min(360f,boxW*.48f);
        PlaceTopLeft(pickerTitle.rectTransform,padX,14f,titleW,30f);
        PlaceTopLeft(pickerSub.rectTransform,padX+titleW,16f,boxW-padX*2f-titleW,26f);
        string keyTag=string.IsNullOrEmpty(holdKeyLabel)?"Tab":holdKeyLabel;
        pickerTitle.text=cn?$"选择观战目标 ({pickerCount})":$"SELECT SPECTATE TARGET ({pickerCount})";
        pickerSub.text=cn?$"左键点击 / 数字 1-9 切换  ·  松开 [{keyTag}] 关闭":$"Click or 1-9 to switch  ·  Release [{keyTag}] to close";

        Vector2 mousePos=mouse!=null ? mouse.position.ReadValue() : new Vector2(-9999f,-9999f);
        bool clicked=mouse!=null && mouse.leftButton.wasPressedThisFrame;
        float startX=(boxW-gridW)*.5f;

        for(int i=0;i<pickerCount;i++)
        {
            var card=pickerCards[i];
            int col=i%cols, row=i/cols;
            PlaceTopLeft(card.bg.rectTransform,startX+col*(cardW+gapX),headH+row*(cardH+gapY),cardW,cardH);

            var p=card.player;
            bool isCurrent=p==currentTarget;
            bool hovered=mouse!=null && RectTransformUtility.RectangleContainsScreenPoint(card.bg.rectTransform,mousePos,null);

            float v=VoiceIntensity(r,p,local);
            float rate=v>card.speak ? .05f : .22f;
            card.speak=Mathf.Lerp(card.speak,v,1f-Mathf.Exp(-dt/rate));
            if(Mathf.Abs(card.speak-v)<.005f)card.speak=v;

            Color baseBg=hovered ? pickerCardHover : (isCurrent ? pickerCardActive : pickerCardBg);
            card.bg.color=Color.Lerp(baseBg,speakingFill,card.speak*.75f);
            Color edgeCol=hovered ? amber : (isCurrent ? outlineAmber : pickerCardEdge);
            card.hoverTop.color=card.hoverBot.color=card.hoverLeft.color=card.hoverRight.color=edgeCol;
            card.accent.gameObject.SetActive(isCurrent || hovered);
            card.accent.color=hovered ? Color.white : amber;
            card.name.color=hovered || isCurrent ? Color.white : softText;

            bool inShip=p.isInHangarShipRoom;
            bool inside=!inShip && isInsideFacility!=null && isInsideFacility(p);
            string loc=inShip ? (cn?"飞船内":"Ship") : (inside ? (cn?"设施内":"Inside") : (cn?"室外":"Outside"));
            string st=isCurrent ? (cn?$"{loc}  ·  当前观战":$"{loc}  ·  WATCHING") : loc;
            if(card.status.text!=st)card.status.text=st;
            card.status.color=isCurrent ? amber : (inShip ? softAmber : (inside ? insideTint : softText));

            bool showDigit=i<9;
            if(card.hotkey.gameObject.activeSelf!=showDigit)card.hotkey.gameObject.SetActive(showDigit);
            if(showDigit)
            {
                string d=(i+1).ToString();
                if(card.hotkey.text!=d)card.hotkey.text=d;
            }

            if(hovered && clicked)picked=p;
        }

        if(picked==null && keys!=null)
        {
            int maxDigit=Mathf.Min(9,pickerCount);
            for(int i=0;i<maxDigit;i++)
            {
                Key dk=(Key)((int)Key.Digit1+i);
                if(Rig.Pressed(keys,dk))
                {
                    picked=pickerCards[i].player;
                    break;
                }
            }
        }

        return true;
    }

    public void HidePicker()
    {
        if(pickerRoot && pickerRoot.gameObject.activeSelf)pickerRoot.gameObject.SetActive(false);
        pickerCount=0;
    }

    public void Hide()
    {
        if(watch)watch.gameObject.SetActive(false);
        if(hidden && native){native.alpha=alpha;if(added)Object.Destroy(native);}
        hidden=added=false;native=null;
        RestoreCanvas(ref nativeSpecText,specTextAlpha,ref specTextAdded,ref specTextHidden);
        RestoreCanvas(ref nativeVoteText,voteTextAlpha,ref voteTextAdded,ref voteTextHidden);
        RestoreCanvas(ref nativeVoteCount,voteCountAlpha,ref voteCountAdded,ref voteCountHidden);
        RestoreCanvas(ref nativeVoteMeter,voteMeterAlpha,ref voteMeterAdded,ref voteMeterHidden);
        voteFill=0f;lastRenderedVoteFill=-1f;lastVoteShownReq=-1;
    }

    // --- End-of-round animated report card (full native FPS live backdrop, zero low-FPS RenderTexture blit) ---
    sealed class Tag
    {
        internal Image tile,edge;
        internal RawImage photo;
        internal TextMeshProUGUI name,line,initial;
        internal ulong id;
        internal float top;
        internal CanvasGroup group;
    }
    sealed class Result
    {
        internal string user,state,notes,renderedNotes;
        internal bool notesRevealed;
        internal Color tint;
        internal ulong id;
        internal int index;
        internal Tag card;
    }
    readonly List<Result> rows=new(32);
    RectTransform sheet,seal;
    CanvasGroup fade;
    Image circle,wave,flash,meter;
    Sprite sprite;
    Texture2D ring;
    RawImage back;
    TextMeshProUGUI grade,total,rank,change,fees,summary;
    CanvasGroup nativeStats, nativeLevel;
    float statsAlpha, levelAlpha;
    bool statsAdded, statsHidden, levelAdded, levelHidden;
    float pendingAt;

    float start,refresh,closing=-1,levelAt;
    int initialLevel,amount;
    bool pending,wiped;
    public bool Fine;
    public bool Reporting=>sheet;

    static void SuppressCanvas(Component anchor,ref CanvasGroup group,ref float savedAlpha,ref bool addedComp,ref bool isHidden)
    {
        if(!anchor)return;
        var go=anchor.gameObject;
        if(!isHidden)
        {
            group=go.GetComponent<CanvasGroup>();
            addedComp=!group;
            if(addedComp)group=go.AddComponent<CanvasGroup>();
            savedAlpha=group.alpha;
            isHidden=true;
        }
        if(group)
        {
            if(group.alpha!=0f)group.alpha=0f;
            if(group.blocksRaycasts)group.blocksRaycasts=false;
        }
    }

    static void RestoreCanvas(ref CanvasGroup group,float savedAlpha,ref bool addedComp,ref bool isHidden)
    {
        if(isHidden && group)
        {
            group.alpha=savedAlpha;
            if(addedComp)Object.Destroy(group);
        }
        isHidden=addedComp=false;
        group=null;
    }

    public void SuppressVanillaReport()
    {
        if(!hud)return;
        if(!sheet && pending && Time.unscaledTime-pendingAt>30f)
        {
            pending=false;
            RestoreVanillaReport();
            return;
        }
        if(!pending && !sheet)return;
        SuppressCanvas(hud.endgameStatsAnimator,ref nativeStats,ref statsAlpha,ref statsAdded,ref statsHidden);
        SuppressCanvas(hud.playerLevelBoxAnimator,ref nativeLevel,ref levelAlpha,ref levelAdded,ref levelHidden);
    }

    void RestoreVanillaReport()
    {
        RestoreCanvas(ref nativeStats,statsAlpha,ref statsAdded,ref statsHidden);
        RestoreCanvas(ref nativeLevel,levelAlpha,ref levelAdded,ref levelHidden);
    }

    Tag MakeResultCard(Transform parent)
    {
        var t=new Tag{tile=Block(parent,0,0,1,1,dark)};
        var root=t.tile.transform;
        t.edge=Block(root,0,0,1,1,mint);
        t.group=root.gameObject.AddComponent<CanvasGroup>();
        t.photo=Frame(root,0,0,1,1).gameObject.AddComponent<RawImage>();
        t.photo.raycastTarget=false;t.photo.uvRect=new Rect(0,1,1,-1);
        t.initial=Text(root,0,0,32,32,20,amber,true);
        t.name=Text(root,0,0,1,1,20,Color.white);
        t.line=Text(root,0,0,1,1,16,mint);
        return t;
    }
    void Portrait(Tag tag)
    {
        var face=Face(tag.id);
        tag.photo.texture=face;tag.photo.enabled=face;
        tag.initial.enabled=!face;
    }
    void BindResultCard(Tag t,float x,float y,float w,float h,string user,ulong id,string detail,Color edge,int columns)
    {
        t.top=y;t.id=id;
        if(!t.tile.gameObject.activeSelf)t.tile.gameObject.SetActive(true);
        Place(t.tile.rectTransform,x,y,w,h);
        Place(t.edge.rectTransform,-w/2+2,0,4,h);
        float maxAvatar=columns>=4?34f:columns==3?40f:48f;
        float a=Mathf.Max(22f,Mathf.Min(maxAvatar,h-10f));
        float padL=columns>=4?9f:12f;
        float left=-w/2+padL+a/2;
        Place(t.photo.rectTransform,left,0,a,a);
        Place(t.initial.rectTransform,left,0,a,a);
        float span=Mathf.Max(60f,w-a-padL-16f),mid=(padL+a-6f)*.5f;
        bool one=string.IsNullOrEmpty(detail);
        Place(t.name.rectTransform,mid,one?0:-h*.19f,span,h*.52f);
        Place(t.line.rectTransform,mid,h*.20f,span,h*.44f);
        t.edge.color=t.line.color=edge;
        t.name.fontSize=Mathf.Min(columns>=4?17f:columns==3?19f:22f,h*.38f);
        t.line.fontSize=Mathf.Min(columns>=4?13f:columns==3?15f:17f,h*.29f);
        t.line.text=detail;
        if(t.name.text!=user || string.IsNullOrEmpty(t.initial.text))
        {
            t.name.text=user;
            t.initial.text=InitialOf(user);
        }
        Portrait(t);
    }

    public void Snapshot(EndOfGameStats stats,int scrap)
    {
        var round=StartOfRound.Instance;
        if(!round)return;
        Discard();
        rows.Clear();
        initialLevel=hud.localPlayerLevel;
        amount=scrap;Fine=false;wiped=round.allPlayersDead;
        var all=round.allPlayerScripts;
        bool hasClientList=round.ClientPlayerList!=null && round.ClientPlayerList.Count>0;
        var statesUi=hud && hud.statsUIElements!=null ? hud.statsUIElements.playerStates : null;
        for(int i=0;i<all.Length && rows.Count<48;i++)
        {
            var p=all[i];
            if(!p)continue;
            bool slotDc=IsSlotDisconnected(round,i,p);
            bool vanillaShown=statesUi!=null && i<statesUi.Length && statesUi[i] && statesUi[i].enabled;
            if(!UiCompat.ShouldIncludeInRoundReport(p.isPlayerControlled,p.isPlayerDead,slotDc,hasClientList,vanillaShown))continue;
            var note=stats?.allPlayerStats!=null && i<stats.allPlayerStats.Length?stats.allPlayerStats[i]:null;
            bool lost=p.isPlayerDead && (!p.deadBody || !p.deadBody.isInShip);
            string initialNotes=note?.playerNotes!=null && note.playerNotes.Count!=0
                ? string.Join(" · ",note.playerNotes)
                : (note!=null && note.stepsTaken>0 ? (cn?$"步数 {note.stepsTaken}":$"{note.stepsTaken} steps") : string.Empty);
            rows.Add(new Result{
                user=string.IsNullOrEmpty(p.playerUsername)?"?":p.playerUsername,id=p.playerSteamId,index=i,
                state=lost?(cn?"失踪":"Missing"):p.isPlayerDead?(cn?"阵亡":"Deceased"):(cn?"生还":"Alive"),
                tint=lost?amber:p.isPlayerDead?rust:mint,
                notes=initialNotes
            });
        }
        pending=rows.Count>0;
        if(pending)
        {
            pendingAt=Time.unscaledTime;
            SuppressVanillaReport();
        }
    }

    public void Open()
    {
        if(!pending || sheet || !hud)return;
        pending=false;
        Hide();
        SuppressCanvas(hud.endgameStatsAnimator,ref nativeStats,ref statsAlpha,ref statsAdded,ref statsHidden);
        SuppressCanvas(hud.playerLevelBoxAnimator,ref nativeLevel,ref levelAlpha,ref levelAdded,ref levelHidden);
        var r=StartOfRound.Instance;
        if(!r){RestoreVanillaReport();return;}
        start=Time.unscaledTime;refresh=0;closing=levelAt=-1;
        sheet=Frame(canvas.transform,0,0,1920,1080);
        sheet.localScale=Vector3.one*Mathf.Min(1,((RectTransform)canvas.transform).rect.width/1800,((RectTransform)canvas.transform).rect.height/990);
        fade=sheet.gameObject.AddComponent<CanvasGroup>();fade.alpha=0;fade.blocksRaycasts=false;
        Block(sheet,0,0,5000,4000,new Color(.01f,.015f,.025f,1f));

        // Bind live game viewport texture directly at full native framerate (zero 10-FPS RenderTexture blit).
        back=Frame(sheet,0,0,1920,1080).gameObject.AddComponent<RawImage>();
        back.raycastTarget=false;
        back.color=new Color(.34f,.38f,.44f,1f);
        if(hud.playerScreenTexture && hud.playerScreenTexture.texture)
            back.texture=hud.playerScreenTexture.texture;
        else
            back.enabled=false;

        Block(sheet,0,0,1640,884,new Color(.027f,.038f,.055f,.92f));
        Outline(Block(sheet,0,0,1640,884,Color.clear).rectTransform,new Color(.25f,.30f,.36f,.75f),1f);
        Block(sheet,-800,-373,9,70,amber);
        int aliveTotal=0;
        for(int i=0;i<rows.Count;i++)if(rows[i].tint==mint)aliveTotal++;
        int deadTotal=rows.Count-aliveTotal;
        Text(sheet,-470,-378,580,80,49,Color.white).text=r.isChallengeFile?(cn?"挑战报告":"CHALLENGE"):(cn?"返航报告":"CREW REPORT");
        var crewStat=Text(sheet,60,-374,460,46,21,softAmber);
        crewStat.alignment=TextAlignmentOptions.MidlineLeft;
        crewStat.text=cn?$"共 {rows.Count} 人  ·  生还 {aliveTotal}  ·  阵亡 {deadTotal}":$"{rows.Count} CREW  ·  {aliveTotal} ALIVE  ·  {deadTotal} LOST";
        Text(sheet,520,-378,500,70,29,amber,true).text=r.currentLevel?r.currentLevel.PlanetName:"";
        Block(sheet,0,-312,1540,2,new Color(.3f,.43f,.47f));
        int columns=Shots.Columns(rows.Count),lines=(rows.Count+columns-1)/columns;
        float gapX=columns>=4?8f:12f, gapY=lines>=7?7f:11f;
        float w=1030f/columns,h=Mathf.Min(123f,630f/lines);
        for(int i=0;i<rows.Count;i++)
        {
            var v=rows[i];v.card=MakeResultCard(sheet);
            BindResultCard(v.card,-775+w*(.5f+i%columns),-292+h*(.5f+i/columns),w-gapX,h-gapY,v.user,v.id,v.state,v.tint,columns);
            v.card.group.alpha=0;
            v.card.name.enableAutoSizing=true;
            v.card.name.fontSizeMin=columns>=4?10:columns==3?11:13;
            v.card.name.fontSizeMax=columns>=4?18:columns==3?20:23;
            v.card.line.enableWordWrapping=lines<=4 && columns<=2;
            v.card.line.enableAutoSizing=true;
            v.card.line.fontSizeMin=columns>=4?9:columns==3?10:12;
            v.card.line.fontSizeMax=columns>=4?13:(lines<=4?16:18);
        }
        Block(sheet,520,-145,486,282,dark);
        seal=Frame(sheet,520,-145,202,202);
        var tex=new Texture2D(192,192,TextureFormat.RGBA32,false);ring=tex;
        var px=new Color32[192*192];
        for(int i=0;i<px.Length;i++)
        {
            float dist=new Vector2(i%192-95.5f,i/192-95.5f).magnitude;
            if(dist>86 && dist<93 || dist>80 && dist<82)px[i]=Color.white;
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        sprite=Sprite.Create(tex,new Rect(0,0,192,192),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        wave=Block(seal,0,0,214,214,Color.clear);wave.sprite=sprite;
        circle=Block(seal,0,0,214,214,amber);circle.sprite=sprite;circle.type=Image.Type.Filled;
        circle.fillMethod=Image.FillMethod.Radial360;circle.fillOrigin=(int)Image.Origin360.Top;circle.fillAmount=0;
        grade=Text(seal,0,0,218,184,120,amber,true);grade.alpha=0;
        flash=Block(sheet,520,-145,486,282,Color.clear);
        summary=Text(sheet,520,42,485,70,26,rust,true);
        total=Text(sheet,520,107,480,90,38,mint,true);
        fees=Text(sheet,520,206,480,112,22,amber,true);fees.enableWordWrapping=true;
        change=Text(sheet,520,305,480,70,34,amber,true);
        rank=Text(sheet,-291,373,974,60,26,Color.white);
        Block(sheet,-260,410,1020,6,Color.gray);
        meter=Block(sheet,-770,410,1020,8,mint);
        meter.rectTransform.pivot=new Vector2(0,.5f);
        meter.rectTransform.localScale=new Vector3(0,1,1);
    }
    static string Read(TMP_Text t)=>t ? (t.text ?? "").Trim() : "";
    public void Animate(bool busy)
    {
        if(!sheet)
        {
            if(pending)SuppressVanillaReport();
            return;
        }
        SuppressVanillaReport();
        float now=Time.unscaledTime,age=now-start;
        if(age>43)Close();
        if(closing>=0 && now-closing>=.27f){Discard();return;}
        fade.alpha=busy?0:closing>=0?1-Shots.Unit((now-closing)/.27f):Shots.Pop(age/.33f);

        // Keep live game viewport bound directly every frame at native FPS.
        if(back && hud.playerScreenTexture && hud.playerScreenTexture.texture)
        {
            if(!ReferenceEquals(back.texture,hud.playerScreenTexture.texture))
                back.texture=hud.playerScreenTexture.texture;
            if(!back.enabled)back.enabled=true;
        }

        var data=hud.statsUIElements;
        if(data==null){Discard();return;}
        if(now>=refresh)
        {
            refresh=now+.10f;
            foreach(var v in rows)
            {
                Portrait(v.card);
                if(data.playerNotesText!=null && v.index<data.playerNotesText.Length)
                {
                    string s=UiCompat.CleanReportNotes(Read(data.playerNotesText[v.index]));
                    if(s.Length>0)v.notes=s;
                }
            }
            grade.text=Read(data.gradeLetter);
            var color=grade.text.StartsWith("S")?mint:grade.text.StartsWith("F")?rust:amber;
            grade.color=circle.color=color;
            if(age>5.25f)summary.text=wiped?(cn?"全员阵亡":"CREW LOST"):(cn?"回收总额":"SALVAGE");
            if(age>5.43f)
            {
                var value=Read(data.quotaNumerator);
                string cap=Read(data.quotaDenominator);
                var r=StartOfRound.Instance;
                total.text=r && r.isChallengeFile ? Read(data.challengeCollectedText)+" "+Read(data.challengeRankText) :
                    (value.Length==0?"$"+amount:value)+(cap.Length==0?"":" / "+cap);
            }
            if(Fine)fees.text=Read(data.penaltyAddition)+"\n"+Read(data.penaltyTotal);
            rank.text=Read(hud.playerLevelText)+"     "+Read(hud.playerLevelXPCounter);
            if(hud.playerLevelMeter)meter.rectTransform.localScale=new Vector3(hud.playerLevelMeter.fillAmount,1,1);
            if(hud.localPlayerLevel!=initialLevel && levelAt<0)
            {
                levelAt=now;
                bool up=hud.localPlayerLevel>initialLevel;
                change.text=up?(cn?"升级！":"PROMOTED"):(cn?"降级":"DEMOTED");
                change.color=up?mint:rust;
            }
        }
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];var c=row.card;
            float d=age-.4f-i*(4.1f/Mathf.Max(rows.Count,4));
            c.group.alpha=Shots.Pop(d/.34f);
            var pos=c.tile.rectTransform.anchoredPosition;
            pos.y=-c.top-(1-c.group.alpha)*23;
            c.tile.rectTransform.anchoredPosition=pos;
            if(d>.45f && row.notes.Length>0 && (!row.notesRevealed || !string.Equals(row.renderedNotes,row.notes,StringComparison.Ordinal)))
            {
                row.notesRevealed=true;
                row.renderedNotes=row.notes;
                c.line.text=row.state+"  /  "+row.notes;
            }
        }
        float p=Shots.GradeTime(age),hit=age-7.24f;
        circle.fillAmount=Shots.Unit((age-6.47f)/.4f);
        grade.alpha=p;grade.rectTransform.localScale=Vector3.one*(2.2f-1.2f*Shots.Pop(p));
        seal.localRotation=Quaternion.Euler(0,0,-8+(hit<0?0:Mathf.Sin(hit*64)*4*Mathf.Exp(-hit*11)));
        float ripple=hit<0?1:Shots.Unit(hit/.58f);
        var tint=circle.color;tint.a=(1-ripple)*.58f;wave.color=tint;
        wave.rectTransform.localScale=Vector3.one*(1+.75f*Shots.Pop(ripple));
        flash.color=new Color(1,1,1,hit<0?0:.32f*(1-Shots.Unit(hit/.32f)));
        if(levelAt>=0)change.rectTransform.localScale=Vector3.one*(2-Shots.Pop((now-levelAt)/.32f));
    }
    public void Close()
    {
        bool hadPending=pending;
        pending=false;
        if(sheet && closing<0)closing=Time.unscaledTime;
        else if(!sheet && hadPending)RestoreVanillaReport();
    }
    void Discard()
    {
        RestoreVanillaReport();
        if(back)back.texture=null;
        if(sheet)Object.Destroy(sheet.gameObject);
        if(sprite)Object.Destroy(sprite);
        if(ring)Object.Destroy(ring);
        sheet=null;back=null;sprite=null;ring=null;
        rows.Clear();pending=false;
    }
    public void Dispose()
    {
        HidePicker();Hide();Discard();
        foreach(var face in faces.Values)if(face)Object.Destroy(face);
        if(canvas)Object.Destroy(canvas.gameObject);
    }
}
