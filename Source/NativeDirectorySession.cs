using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GameUi.Translation;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

internal sealed class NativeDirectorySession : ISettingsPageSession {
    record Item(string Id,string Label);
    record Chapter(string Id,string Label,Item[] Items);
    record Design(int Schema,string Locale,Chapter[] Chapters,string Closed,string Open,string Hover,string OpenHover,
       string Pressed,string OpenPressed,string Sub,float Radius,float ItemRadius,string ItemHover,string Selected,
       string SelectedHover,float ColorMs,float[] Ease,float OpenMs,float[] OpenEase,string SourceHash);
    sealed class Ink {
        readonly MotionTrack timing;
        Color from,target;
        internal Ink(Design d,Color idle){timing=new(d.ColorMs,d.Ease);from=target=idle;}
        internal Color At(float now,Color next){
            Color current=Color.Lerp(from,target,timing.Sample(now));
            if(next!=target){from=current;target=next;timing.ResetAndStart(0,1,now);}
            return current;
        }
    }
    sealed class Group {
        internal readonly Chapter Chapter;
        internal readonly Ink Header;
        internal readonly Ink[] Items;
        internal readonly MotionTrack Opening;
        internal Group(Design d,Chapter chapter,Color closed,Color sub){
            Chapter=chapter;Header=new(d,closed);Items=chapter.Items.Select(_=>new Ink(d,sub)).ToArray();
            Opening=new(d.OpenMs,d.OpenEase);
        }
    }
    sealed record Hit(Rect Rect,int Group,string Item);
    static readonly JsonSerializerOptions json=new(){PropertyNameCaseInsensitive=true};
    readonly Design d;
#if RATKIN_UI_QA
    readonly string output;
#endif
    readonly bool test;
    readonly Action<string> activate;
    readonly Font bodyFont;
    readonly Dictionary<(int Size,bool Bold),GUIStyle> lettering=new();
    static readonly Color titleInk=new Color32(182,88,137,255), titleRim=new Color32(255,225,239,255),
        titleEdge=new Color32(105,43,79,255), itemInk=new Color32(89,43,66,255), currentInk=new Color32(83,33,58,255);
    readonly Dictionary<(string,GUIStyle),float> inkWidths=new();
    static readonly Vector2[] outline={new(-1,-1),new(0,-1),new(1,-1),new(-1,0),new(1,0),new(-1,1),new(0,1),new(1,1)};
    GUIStyle Lettering(int size,bool bold){
        if(lettering.TryGetValue((size,bold),out var style))return style;
        style=new GUIStyle(Text.CurFontStyle){font=bodyFont??Text.CurFontStyle.font,fontSize=size,
            fontStyle=bold?FontStyle.Bold:FontStyle.Normal,alignment=TextAnchor.MiddleLeft,wordWrap=false,
            clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
        style.normal.background=null;style.normal.textColor=Color.white;
        lettering.Add((size,bold),style);return style;
    }
    void DrawLettering(Rect area,string label,int size,bool chapter,bool selected){
        bool bold=chapter||selected;
        var style=Lettering(size,bold);
        while(size>12){
            var key=(label,style);
            if(!inkWidths.TryGetValue(key,out float width)){
                width=style.CalcSize(new GUIContent(label)).x;inkWidths[key]=width;
            }
            if(width<=area.width-4)break;
            style=Lettering(--size,bold);
        }
        var oldColor=GUI.color;
        var oldContent=GUI.contentColor;
        try{
            GUI.contentColor=Color.white;
            void Draw(Color color,float x,float y){
                var rect=area;rect.x+=x;rect.y+=y;GUI.color=color;GUI.Label(rect,label,style);
            }
            if(chapter){
                float stroke=Math.Max(1,size*.0625f);
                Draw(titleEdge,0,stroke+1);
                foreach(var offset in outline)Draw(titleRim,offset.x*stroke,offset.y*stroke);
                Draw(titleInk,0,0);
            }else Draw(selected?currentInk:itemInk,0,0);
        }finally{GUI.color=oldColor;GUI.contentColor=oldContent;}
    }
    readonly Group[] groups;
    readonly List<Hit> hits=new(24);
    readonly Dictionary<(int,int,int),Texture2D> masks=new();
    readonly Color closed,open,hover,openHover,pressed,openPressed,sub,itemHover,selectedInk,selectedHover;
    int expanded=-1;bool ended;
#if RATKIN_UI_QA
    int draws,fixtureStep,actions;

    float began=-1,stepAt;
    bool completed,hoverAnimated,leaveAnimated,expandAnimated,switched,selectionSurvived,collapsedItemsBlocked;
    int chaptersOpened;
#endif
    string selected;
    Vector2 scroll;
    public Vector2 Size=>new(490,620);
    internal NativeDirectorySession(string design,string output,bool test,Action<string> activate=null,Font bodyFont=null){
#if RATKIN_UI_QA
        this.output=output;
#else
        if(test)throw new InvalidOperationException("QA fixture is not compiled into this mod");
#endif
        this.test=test;this.activate=activate;this.bodyFont=bodyFont;
        d=JsonSerializer.Deserialize<Design>(File.ReadAllText(design),json)??throw new InvalidDataException("Empty design");
        if(d.Schema!=2||d.Chapters is not {Length: >0 and <=8}||d.Radius<=0||d.Radius>32||d.ItemRadius<=0||d.ItemRadius>24||
            d.Chapters.Any(g=>g.Items is not {Length: >0 and <=16}||string.IsNullOrWhiteSpace(g.Id)||string.IsNullOrWhiteSpace(g.Label))||
            d.Chapters.SelectMany(g=>g.Items).GroupBy(i=>i.Id).Any(g=>g.Count()!=1))
            throw new InvalidDataException("Invalid directory contract");
        closed=Parse(d.Closed);open=Parse(d.Open);hover=Parse(d.Hover);openHover=Parse(d.OpenHover);
        pressed=Parse(d.Pressed);openPressed=Parse(d.OpenPressed);sub=Parse(d.Sub);
        itemHover=Parse(d.ItemHover);selectedInk=Parse(d.Selected);selectedHover=Parse(d.SelectedHover);
        groups=d.Chapters.Select(g=>new Group(d,g,closed,sub)).ToArray();
    }
    static Color Parse(string v)=> ColorUtility.TryParseHtmlString(v,out Color c)?c:throw new InvalidDataException("Invalid color");
    void Dispatch(Hit hit,float now){
        if(hit.Item!=null){
            if(expanded!=hit.Group||selected==hit.Item)return;
            selected=hit.Item;
#if RATKIN_UI_QA
            actions++;
#endif
            activate?.Invoke(hit.Item);return;
        }
        int next=expanded==hit.Group?-1:hit.Group;
        if(expanded>=0)groups[expanded].Opening.Retarget(0,now);
        if(next>=0)groups[next].Opening.Retarget(1,now);
#if RATKIN_UI_QA
        if(next>=0)chaptersOpened|=1<<next;
#endif
        expanded=next;
    }
#if RATKIN_UI_QA
    Hit Target(int group,string item=null)=>hits.FirstOrDefault(h=>h.Group==group&&h.Item==item);
    bool ClickFixture(int group,float now,string item=null){
        Hit desired=Target(group,item);
        if(desired==null)return false;
        var hit=hits.FirstOrDefault(h=>h.Rect.Contains(desired.Rect.center));
        if(hit!=desired)return false;
        Dispatch(hit,now);return true;
    }
    void Fixture(float now){
        if(now-stepAt<.22f)return;
        string first=groups[0].Chapter.Items[0].Id;
        bool advance=false;
        switch(fixtureStep){
            case 0:
                if(now-began>.55f)advance=ClickFixture(0,now);
                break;
            case 1:
                advance=ClickFixture(0,now,first);
                break;
            case 2:
                if(ClickFixture(0,now,first)){
                    if(actions!=1)throw new InvalidOperationException("Repeat fired an action");
                    advance=ClickFixture(1,now);
                    switched=advance&&expanded==1;
                    selectionSurvived=selected==first;
                }
                break;
            case 3:
                collapsedItemsBlocked=Target(0,first)==null;
                advance=ClickFixture(2,now);break;
            case 4:advance=ClickFixture(3,now);break;
            case 5:advance=ClickFixture(3,now);break;
            case 6:
                if(groups.Any(g=>g.Opening.Sample(now)>0))break;
                completed=true;
                var evidence=JsonSerializer.Serialize(new{hoverAnimated,leaveAnimated,expandAnimated,switched,selectionSurvived,collapsedItemsBlocked,
                    closedAgain=expanded==-1,finalClosed=expanded==-1,allChapters=chaptersOpened==(1<<groups.Length)-1,
                    callbacks=actions,testClickFixture=true,draws,chapterCount=groups.Length,itemCount=groups.Sum(g=>g.Chapter.Items.Length),
                    d.Locale,d.SourceHash,runtimeBrowser=false});
                var file=Path.Combine(output,"native-motion.json");
                File.WriteAllText(file+".tmp",evidence);File.Move(file+".tmp",file,true);
                return;
        }
        if(advance){fixtureStep++;stepAt=now;}
    }
#endif
    public bool Draw(Rect content){
        var e=Event.current;
        if(e==null||ended)return false;
        float now=Time.realtimeSinceStartup,total=18;
        foreach(var g in groups)total+=65+(g.Chapter.Items.Length*30+14)*g.Opening.Sample(now);
        if(total<=content.height){
            scroll=Vector2.zero;
            return DrawContents(content,true);
        }
        bool pointerInside=content.Contains(e.mousePosition);
        const float bar=18;
        var canvas=new Rect(0,0,Math.Max(24,content.width-bar),Math.Max(total,content.height));
        scroll.y=Mathf.Clamp(scroll.y,0,Math.Max(0,canvas.height-content.height));
        Widgets.BeginScrollView(content,ref scroll,canvas);
        try{return DrawContents(canvas,pointerInside);}
        finally{Widgets.EndScrollView();}
    }
    bool DrawContents(Rect content,bool pointerInside){
        var e=Event.current;if(e==null||ended)return false;
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){e.Use();return true;}
        if(e.type!=EventType.Repaint){
            if(!test&&pointerInside)foreach(var h in hits)if(Widgets.ButtonInvisible(h.Rect)){Dispatch(h,Time.realtimeSinceStartup);break;}
            return false;
        }
        float now=Time.realtimeSinceStartup;
#if RATKIN_UI_QA
        if(began<0)began=stepAt=now;
        float elapsed=now-began;
#endif
        var pointer=pointerInside?e.mousePosition:new Vector2(content.x-1,content.y-1);
#if RATKIN_UI_QA
        if(test){
            var first=Target(0);
            pointer=first!=null&&elapsed>.1f&&elapsed<.37f?first.Rect.center:new Vector2(content.x-1,content.y-1);
        }
#endif
        hits.Clear();
        var previousFont=Text.Font;
        try{
            // The enclosing book owns the rail background and its halftone.
            float y=content.y+18;
            for(int i=0;i<groups.Length;i++){
                Group g=groups[i];
                var box=new Rect(content.x+14,y,content.width-28,55);
                hits.Add(new Hit(box,i,null));
                bool over=box.Contains(pointer),down=over&&!test&&Input.GetMouseButton(0),isOpen=expanded==i;
                var target=isOpen?(down?openPressed:over?openHover:open):(down?pressed:over?hover:closed);
                Color fill=g.Header.At(now,target);
                Paint(box,fill,d.Radius);
                DrawLettering(new Rect(box.x+18,box.y+4,box.width-36,box.height-8),g.Chapter.Label,Math.Clamp((int)Math.Round(box.width*.095f),23,32),true,false);
#if RATKIN_UI_QA
                if(test&&i==0&&fixtureStep==0){
                    hoverAnimated|=over&&fill!=closed&&fill!=hover;
                    leaveAnimated|=!over&&elapsed>.37f&&fill!=closed&&fill!=hover;
                }
#endif
                float fullHeight=10+g.Chapter.Items.Length*30,p=g.Opening.Sample(now);
#if RATKIN_UI_QA
                expandAnimated|=isOpen&&p>0&&p<1;
#endif
                float visible=Math.Min(fullHeight*p,Math.Max(0,content.yMax-box.yMax-5));
                if(visible>0){
                    var clip=new Rect(box.x,box.yMax+4,box.width,visible);
                    Widgets.BeginGroup(clip);
                    try{
                        Paint(new Rect(0,0,clip.width,fullHeight),sub,d.Radius);

                        for(int row=0;row<g.Chapter.Items.Length;row++){
                            Item item=g.Chapter.Items[row];
                            var r=new Rect(10,5+row*30,clip.width-20,28);
                            var global=new Rect(clip.x+r.x,clip.y+r.y,r.width,r.height);
                            bool active=isOpen&&r.yMax<=visible;
                            bool oh=active&&global.Contains(pointer),sel=selected==item.Id;
                            Paint(r,g.Items[row].At(now,sel?(oh?selectedHover:selectedInk):(oh?itemHover:sub)),d.ItemRadius);
                            DrawLettering(new Rect(r.x+10,r.y+1,r.width-20,r.height-2),item.Label,17,false,sel);
                            if(active)hits.Add(new Hit(global,i,item.Id));
                        }
                    }finally{Widgets.EndGroup();}
                }
                y=box.yMax+10+(visible>0?visible+4:0);
            }
#if RATKIN_UI_QA
            draws++;
            if(test&&!completed)Fixture(now);
#endif
        }finally{Text.Font=previousFont;}
        return false;
    }
    void Paint(Rect r,Color color,float radius){
        int w=Math.Max(1,(int)Math.Round(r.width)),h=Math.Max(1,(int)Math.Round(r.height)),rr=(int)Math.Round(radius);
        if(!masks.TryGetValue((w,h,rr),out Texture2D mask)){
            // Stable, full-size surfaces only. Disclosure animates the clip, not texture size.
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            var px=new Color32[w*h];
            float rv=Math.Min(rr,Math.Min(w,h)/2f);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float a=Math.Max(rv-Math.Min(x+.5f,w-x-.5f),0),b=Math.Max(rv-Math.Min(y+.5f,h-y-.5f),0);
                px[y*w+x]=new Color32(255,255,255,(byte)Math.Round(255*Mathf.Clamp01(rv+.5f-Mathf.Sqrt(a*a+b*b))));
            }
            tex.SetPixels32(px);tex.Apply(false,true); masks.Add((w,h,rr),mask=tex);
        }
        var previous=GUI.color;GUI.color=color;
        try{GUI.DrawTexture(r,mask,ScaleMode.StretchToFill,true);}finally{GUI.color=previous;}
    }
    public void DiscardUnappliedAndDispose(){
        ended=true;
        foreach(var mask in masks.Values)UnityEngine.Object.Destroy(mask);
        masks.Clear();
    }
}
