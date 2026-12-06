using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

// This canvas belongs to the open settings Window and precedes its first browser frame.
internal sealed class NativeStartupCover {
    CoverPrintMount mount;
    Texture2D close;
    readonly StartupClosePress closePress=new();
    internal bool HoldingPointer()=>closePress.Held;
    float displayed;
    double changed,origin=-1;
    float from,target;
    readonly OpeningArt art=new();
    readonly Func<double,Texture> head;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SystemParametersInfo(uint action,uint parameter,out int value,uint flags);
    internal readonly bool ReducedMotion=SystemParametersInfo(0x1042,0,out int animations,0)&&animations==0;
    internal NativeStartupCover(Func<double,Texture> head=null){this.head=head;}
    internal void Release()=>art.Dispose();
    static double Ease(double t){
        double lo=0,hi=1;
        for(int i=0;i<12;i++){double m=(lo+hi)*.5,a=1-m;
            if(3*a*a*m*.22+3*a*m*m*.25+m*m*m<t)lo=m;else hi=m;}
        double u=(lo+hi)*.5,b=1-u;return 3*b*b*u*.72+3*b*u*u+u*u*u;
    }
    static Texture2D Art(string leaf)=>ContentFinder<Texture2D>.Get("SettingsCover/"+leaf,false);
    static readonly Color32 ink=new(118,48,79,255);

    internal bool Draw(Rect area,int completed){
        mount??=new CoverPrintMount(Art);
        var inner=mount.Arrange(area.width,out var canvas);
        float sx=area.width/canvas.x,sy=area.height/canvas.y;
        var white=new Rect(area.x+inner.x*sx,area.y+inner.y*sy,inner.width*sx,inner.height*sy);
        var hit=new Rect(white.xMax-54,white.y+10,42,42);
        var e=Event.current;
        bool over=hit.Contains(e.mousePosition);
        if(closePress.Handle(hit))return true;
        if(e.type!=EventType.Repaint)return false;
        mount.Draw(area);
        art.Background(white);
        double now=Time.realtimeSinceStartupAsDouble;
        if(origin<0)origin=now;
        float goal=Math.Clamp(completed/4f,0,1);
        if(goal>target){from=displayed;target=goal;changed=now;}
        double t=Math.Clamp((now-changed)/.370,0,1);
        displayed=ReducedMotion||t>=1?target:from+(target-from)*(float)Ease(t);
        float width=Math.Min(680,white.width*(white.width<420?.78f:.69f));
        float height=Math.Clamp(area.width*.0435f,32,46);
        var bar=new Rect(white.center.x-width*.5f,white.center.y-height*.5f,width,height);
        art.Meter(bar,displayed,ReducedMotion?0:now-origin,Math.Clamp(area.width*.0052f,3,5),Math.Max(.5f,Prefs.UIScale));
        var cursor=head?.Invoke(ReducedMotion?0:now-origin);
        if(cursor!=null&&cursor.width>0){
            float cw=Math.Clamp(area.width*.09f,62,110),ch=cw*cursor.height/cursor.width;
            GUI.DrawTexture(new Rect(bar.x+bar.width*displayed-cw*.5f,bar.center.y-ch*.55f,cw,ch),cursor,ScaleMode.StretchToFill,true);
        }
        close??=Art("CloseMark");
        var face=hit.ContractedBy(5);var previousColor=GUI.color;
        try{
            if(close!=null){
                var shape=new Rect(0,0,.5f,1);
                GUI.color=new Color32(191,117,151,255);GUI.DrawTextureWithTexCoords(face,close,shape,true);
                GUI.color=closePress.Held?new Color32(231,157,188,255):over?new Color32(237,171,199,255):new Color32(246,208,223,255);
                GUI.DrawTextureWithTexCoords(face.ContractedBy(1.4f),close,shape,true);
                GUI.color=ink;GUI.DrawTextureWithTexCoords(face,close,new Rect(.5f,0,.5f,1),true);
            }
        }finally{GUI.color=previousColor;}
        return false;
    }
}
