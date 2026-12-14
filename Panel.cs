// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GameNetcodeStuff;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using Avatar=Steamworks.Data.Image;

namespace AlanTeam.Watch;

internal sealed class Panel : IDisposable
{
    readonly HUDManager hud;
    readonly TMP_FontAsset font;
    readonly bool cn,avatars;
    readonly Canvas canvas;
    readonly RectTransform watch;
    readonly Dictionary<ulong,Task<Avatar?>> fetching=new();
    readonly Dictionary<ulong,Texture2D> faces=new();
    readonly List<Tag> cards=new();
    static readonly Color dark=new(.045f,.065f,.09f,.95f), amber=new(1,.64f,.26f), mint=new(.4f,.96f,.79f), rust=new(1,.36f,.28f);
    CanvasGroup native;
    float alpha;
    bool added,hidden;
    int used;

    internal Panel(HUDManager h,bool chinese,bool pictures)
    {
        hud=h;cn=chinese;avatars=pictures;font=h.spectatingPlayerText.font;
        var go=new GameObject("ALAN Crew",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        Object.DontDestroyOnLoad(go);
        canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31770;
        var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.5f;
        watch=Frame(canvas.transform,0,0,1920,1080);
        watch.gameObject.SetActive(false);
    }

    static void Place(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);
    }
    static RectTransform Frame(Transform parent,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject("Layer",typeof(RectTransform)).transform;
        r.SetParent(parent,false);Place(r,x,y,w,h);return r;
    }
    static Image Block(Transform parent,float x,float y,float w,float h,Color color)
    {
        var img=Frame(parent,x,y,w,h).gameObject.AddComponent<Image>();
        img.raycastTarget=false;img.color=color;return img;
    }
    TextMeshProUGUI Text(Transform parent,float x,float y,float w,float h,float size,Color color,bool center=false)
    {
        var t=Frame(parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font=font;t.fontSharedMaterial=hud.spectatingPlayerText.fontSharedMaterial;
        t.fontSize=size;t.color=color;t.raycastTarget=false;t.richText=false;
        t.alignment=center?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;
        t.overflowMode=TextOverflowModes.Ellipsis;t.enableWordWrapping=false;
        return t;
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
    sealed class Tag
    {
        internal Image tile,edge;
        internal RawImage photo;
        internal TextMeshProUGUI name,line,initial;
        internal ulong id;
        internal float top;
        internal CanvasGroup group;
    }
    Tag Make(Transform parent)
    {
        var t=new Tag {tile=Block(parent,0,0,1,1,dark)};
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
    void Bind(Tag t,float x,float y,float w,float h,string user,ulong id,string detail,Color edge)
    {
        t.top=y;t.id=id;
        if(!t.tile.gameObject.activeSelf)t.tile.gameObject.SetActive(true);
        Place(t.tile.rectTransform,x,y,w,h);
        Place(t.edge.rectTransform,-w/2+2,0,4,h);
        float a=Mathf.Min(48,h-12), left=-w/2+12+a/2;
        Place(t.photo.rectTransform,left,0,a,a);
        Place(t.initial.rectTransform,left,0,a,a);
        float span=w-a-32,mid=(a+10)/2;
        bool one=string.IsNullOrEmpty(detail);
        Place(t.name.rectTransform,mid,one?0:-h*.18f,span,h*.53f);
        Place(t.line.rectTransform,mid,h*.19f,span,h*.45f);
        t.edge.color=t.line.color=edge;
        t.name.fontSize=Mathf.Min(22,h*.40f);
        t.line.fontSize=Mathf.Min(17,h*.30f);
        t.line.text=detail;
        if(t.name.text!=user || string.IsNullOrEmpty(t.initial.text))
        {
            t.name.text=user;
            t.initial.text=string.IsNullOrEmpty(user)?"?":System.Globalization.StringInfo.GetNextTextElement(user);
        }
        Portrait(t);
    }
    Tag Slot()
    {
        if(used==cards.Count)cards.Add(Make(watch));
        return cards[used++];
    }
    public void Draw(StartOfRound r,PlayerControllerB target,bool expanded,string mode)
    {
        if(!watch.gameObject.activeSelf)watch.gameObject.SetActive(true);
        if(!hidden && hud.SpectateBoxesContainer)
        {
            native=hud.SpectateBoxesContainer.GetComponent<CanvasGroup>();added=!native;
            if(added)native=hud.SpectateBoxesContainer.gameObject.AddComponent<CanvasGroup>();
            alpha=native.alpha;native.alpha=0;hidden=true;
        }
        used=0;
        var size=((RectTransform)canvas.transform).rect.size*.5f;
        float left=-size.x+32,top=-size.y+32;
        int living=0,dead=0;
        foreach(var p in r.allPlayerScripts)
        {
            if(!p || p.disconnectedMidGame)continue;
            if(p.isPlayerDead)dead++;else if(p.isPlayerControlled)living++;
        }
        if(target)
        {
            string title=target.playerUsername+(cn?$"   ·   存活 {living}":$"   /   {living} alive");
            Bind(Slot(),left+214,top+40,428,80,title,target.playerSteamId,mode,amber);
        }
        int a=0,b=0,perRow=Mathf.Max(1,Mathf.Min(10,(int)((size.x*2-50)/165)));
        foreach(var p in r.allPlayerScripts)
        {
            if(!p || p.disconnectedMidGame)continue;
            bool talking=p.voicePlayerState?.IsSpeaking==true;
            if(p.isPlayerDead && b<32)
            {
                int n=Mathf.Min(perRow,Mathf.Min(32,dead)-b/perRow*perRow);
                Bind(Slot(),(b%perRow-(n-1)*.5f)*165,size.y-48-b/perRow*53,158,47,p.playerUsername,p.playerSteamId,
                    talking?(cn?"发言中":"Speaking"):"",talking?mint:Color.gray);
                b++;
            }
            else if(expanded && !p.isPlayerDead && p.isPlayerControlled && a<32)
            {
                Bind(Slot(),size.x-148-a/10*252,top+28+a%10*56,242,50,p.playerUsername,p.playerSteamId,
                    p==target?(cn?"当前目标":"Watching"):talking?(cn?"发言中":"Speaking"):"",
                    talking?mint:p==target?amber:Color.gray);
                a++;
            }
        }
        for(int i=used;i<cards.Count;i++)cards[i].tile.gameObject.SetActive(false);
    }
    public void Hide()
    {
        if(watch)watch.gameObject.SetActive(false);
        if(hidden && native){native.alpha=alpha;if(added)Object.Destroy(native);}
        hidden=added=false;native=null;
    }
    sealed class Result
    {
        internal string user,state,notes;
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
    RenderTexture miniature;
    TextMeshProUGUI grade,total,rank,change,fees,summary;
    float start,refresh,closing=-1,levelAt;
    int initialLevel,amount;
    bool pending,wiped;
    public bool Fine;
    public bool Reporting=>sheet;
    public void Snapshot(EndOfGameStats stats,int scrap)
    {
        var round=StartOfRound.Instance;
        if(!round)return;
        Discard();
        rows.Clear();
        initialLevel=hud.localPlayerLevel;
        amount=scrap;Fine=false;wiped=round.allPlayersDead;
        var all=round.allPlayerScripts;
        for(int i=0;i<all.Length && rows.Count<32;i++)
        {
            var p=all[i];
            if(!p || p.disconnectedMidGame || (!p.isPlayerControlled && !p.isPlayerDead))continue;
            var note=stats?.allPlayerStats!=null && i<stats.allPlayerStats.Length?stats.allPlayerStats[i]:null;
            bool lost=p.isPlayerDead && (!p.deadBody || !p.deadBody.isInShip);
            rows.Add(new Result{
                user=p.playerUsername,id=p.playerSteamId,index=i,
                state=lost?(cn?"失踪":"Missing"):p.isPlayerDead?(cn?"阵亡":"Deceased"):(cn?"生还":"Alive"),
                tint=lost?amber:p.isPlayerDead?rust:mint,
                notes=note?.playerNotes!=null && note.playerNotes.Count!=0?string.Join(" · ",note.playerNotes):
                    note==null?"":(cn?$"步数 {note.stepsTaken}":$"{note.stepsTaken} steps")
            });
        }
        pending=rows.Count>0;
    }

    public void Open()
    {
        if(!pending || sheet || !hud)return;
        pending=false;
        Hide();
        var r=StartOfRound.Instance;
        start=Time.unscaledTime;refresh=0;closing=levelAt=-1;
        sheet=Frame(canvas.transform,0,0,1920,1080);
        sheet.localScale=Vector3.one*Mathf.Min(1,((RectTransform)canvas.transform).rect.width/1800,((RectTransform)canvas.transform).rect.height/990);
        fade=sheet.gameObject.AddComponent<CanvasGroup>();fade.alpha=0;fade.blocksRaycasts=false;
        Block(sheet,0,0,5000,4000,Color.black);
        back=Frame(sheet,0,0,1920,1080).gameObject.AddComponent<RawImage>();
        back.raycastTarget=false;back.color=new Color(.19f,.24f,.30f);
        if(hud.playerScreenTexture && hud.playerScreenTexture.texture)
        {
            miniature=RenderTexture.GetTemporary(96,54,0);
            miniature.filterMode=FilterMode.Bilinear;
            back.texture=miniature;
            Graphics.Blit(hud.playerScreenTexture.texture,miniature);
        }
        else back.enabled=false;
        Block(sheet,0,0,1640,884,new Color(.027f,.043f,.067f,.94f));
        Block(sheet,-800,-373,9,70,amber);
        Text(sheet,-258,-378,1008,80,49,Color.white).text=r.isChallengeFile?(cn?"挑战报告":"CHALLENGE"):(cn?"返航报告":"CREW REPORT");
        Text(sheet,520,-378,500,70,29,amber,true).text=r.currentLevel?r.currentLevel.PlanetName:"";
        Block(sheet,0,-312,1540,2,new Color(.3f,.43f,.47f));
        int columns=Shots.Columns(rows.Count),lines=(rows.Count+columns-1)/columns;
        float w=1030f/columns,h=Mathf.Min(123,632f/lines);
        for(int i=0;i<rows.Count;i++)
        {
            var v=rows[i];v.card=Make(sheet);
            Bind(v.card,-775+w*(.5f+i%columns),-285+h*(.5f+i/columns),w-12,h-11,v.user,v.id,v.state,v.tint);
            v.card.group.alpha=0;
            v.card.name.enableAutoSizing=true;v.card.name.fontSizeMin=13;v.card.name.fontSizeMax=23;
            v.card.line.enableAutoSizing=true;v.card.line.fontSizeMin=12;v.card.line.fontSizeMax=18;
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
        if(!sheet)return;
        float now=Time.unscaledTime,age=now-start;
        if(age>43)Close();
        if(closing>=0 && now-closing>=.27f){Discard();return;}
        fade.alpha=busy?0:closing>=0?1-Shots.Unit((now-closing)/.27f):Shots.Pop(age/.33f);
        var data=hud.statsUIElements;
        if(data==null){Discard();return;}
        if(now>=refresh)
        {
            refresh=now+.10f;
            if(miniature && !busy && hud.playerScreenTexture && hud.playerScreenTexture.texture)
                Graphics.Blit(hud.playerScreenTexture.texture,miniature);
            foreach(var v in rows)
            {
                Portrait(v.card);
                if(data.playerNotesText!=null && v.index<data.playerNotesText.Length)
                {
                    string s=Read(data.playerNotesText[v.index]);
                    if(!string.IsNullOrWhiteSpace(s))v.notes=s.Replace('\n',' ');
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
                total.text=StartOfRound.Instance.isChallengeFile ? Read(data.challengeCollectedText)+" "+Read(data.challengeRankText) :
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
            if(d>.45f && c.line.text==row.state && row.notes.Length>0)c.line.text=row.state+"  /  "+row.notes;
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
    public void Close(){pending=false;if(sheet && closing<0)closing=Time.unscaledTime;}
    void Discard()
    {
        if(sheet)Object.Destroy(sheet.gameObject);
        if(miniature){back.texture=null;RenderTexture.ReleaseTemporary(miniature);}
        if(sprite)Object.Destroy(sprite);
        if(ring)Object.Destroy(ring);
        sheet=null;miniature=null;sprite=null;ring=null;
        rows.Clear();pending=false;
    }
    public void Dispose()
    {
        Hide();Discard();
        foreach(var face in faces.Values)if(face)Object.Destroy(face);
        if(canvas)Object.Destroy(canvas.gameObject);
    }
}
