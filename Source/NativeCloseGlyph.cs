using System;
using System.IO;
using System.Text.Json;
using GameUi.Translation;
using UnityEngine;

namespace RatkinSettingsEntryProof;

// Small native equivalent of the authored SVG and its CSS motion; no Browser.
internal sealed class NativeCloseGlyph : IDisposable {
    internal record Decor(float Width,float Height,float Right,float Top,float Angle,float ParentAngle,string Color,float Opacity,float[] Points);
    internal Decor Tape=>spec.Tape;
    Texture2D tapeTexture;
    internal void PaintTape(Rect parent){
        var t=spec.Tape;float angle=t.Angle+t.ParentAngle;
        var (x,y)=SurfaceLayout.AnchorEnd(parent.x,parent.y,parent.width,t.Width,t.Right,t.Top);
        var (cx,cy)=SurfaceLayout.RotatePoint(x+t.Width*.5f,y+t.Height*.5f,parent.center.x,parent.center.y,t.ParentAngle);
        float ext=MathF.Ceiling(MathF.Sqrt(t.Width*t.Width+t.Height*t.Height));
        float side=ext+4;
        tapeTexture??=RasterPolygon(t,side,angle);
        GUI.DrawTexture(new Rect(cx-side*.5f,cy-side*.5f,side,side),tapeTexture);
    }
    static Texture2D RasterPolygon(Decor t,float side,float degrees){
        int n=(int)side*2;
        var colors=new Color32[n*n];
        float si=MathF.Sin(degrees*MathF.PI/180),co=MathF.Cos(degrees*MathF.PI/180);
        var xy=t.Points;
        Color tint=Parse(t.Color);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int hits=0;
            for(int j=0;j<2;j++)for(int i=0;i<2;i++){
                float u=(x+(i+.5f)/2)*side/n-side*.5f,v=side*.5f-(y+(j+.5f)/2)*side/n;
                float px=(u*co+v*si)/t.Width+.5f,py=(-u*si+v*co)/t.Height+.5f;
                bool inside=false;
                for(int a=0,b=xy.Length-2;a<xy.Length;b=a,a+=2)
                    if((xy[a+1]>py)!=(xy[b+1]>py)&&px<(xy[b]-xy[a])*(py-xy[a+1])/(xy[b+1]-xy[a+1])+xy[a])inside=!inside;
                if(inside)hits++;
            }
            colors[y*n+x]=(Color32)new Color(tint.r,tint.g,tint.b,t.Opacity*hits/4f);
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
        tex.SetPixels32(colors);tex.Apply(false,true);return tex;
    }
    internal Rect Hit(float right,float top)=>new(right-spec.CloseRight-spec.CloseWidth,top+spec.CloseTop,spec.CloseWidth,spec.CloseHeight);
    record Spec(int Schema,float OriginX,float OriginY,float CloseWidth,float CloseHeight,float CloseTop,float CloseRight,Decor Tape,float Size,float Stroke,string Normal,string Hover,string Pressed,float Squash,float Fade,float Spin,float[] Ease,float[] SpinEase);
    readonly Spec spec;
    readonly Color idle,hot,pressed;
    readonly MotionTrack fade,turn,press;
    Color from,target;
    bool previousHover;
    float began=float.NegativeInfinity;
    readonly Texture2D[] frames=new Texture2D[30];
    internal NativeCloseGlyph(string source){
        spec=JsonSerializer.Deserialize<Spec>(File.ReadAllText(source),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Close glyph contract");
        if(spec.Schema!=2||spec.Tape?.Points is not {Length:>=6}||spec.Tape.Points.Length%2!=0||spec.OriginX!=.5f||spec.OriginY!=.5f||spec.Size<=0||spec.Size>64||spec.Stroke<=0||spec.Stroke>10||spec.Squash<=0||spec.Squash>1) throw new InvalidDataException("Close glyph bounds");
        idle=Parse(spec.Normal);hot=Parse(spec.Hover);pressed=Parse(spec.Pressed);from=target=idle;
        fade=new(spec.Fade,spec.Ease);turn=new(spec.Spin,spec.SpinEase);press=new(100,spec.Ease,1);
    }
    static Color Parse(string str)=>ColorUtility.TryParseHtmlString(str,out var c)?c:throw new InvalidDataException("Invalid color");
    internal void Paint(Rect hit,bool hover,bool down,bool reduce){
        float now=Time.realtimeSinceStartup;
        if(!reduce&&hover&&!previousHover&&now-began>=spec.Spin/1000f){began=now;turn.ResetAndStart(0,360,now);}
        previousHover=hover;
        press.Retarget(down?spec.Squash:1,now);
        var to=down?pressed:hover?hot:idle;
        var current=Color.Lerp(from,target,fade.Sample(now));
        if(to!=target){from=current;target=to;fade.ResetAndStart(0,1,now);}
        float size=spec.Size*(reduce?1:press.Sample(now));
        var dest=new Rect(hit.center-Vector2.one*(size/2),Vector2.one*size);
        var old=GUI.color;
        try{
            GUI.color=reduce?to:current;
            int i=reduce?0:(int)MathF.Round(turn.Sample(now)/3f)%frames.Length;
            GUI.DrawTexture(dest,frames[i]??=MakeGlyph(i*3));
        }finally{GUI.color=old;}
    }
    Texture2D MakeGlyph(float angle){
        const int n=112;var values=new Color32[n*n];
        float Dist(float x,float y,float ax,float ay,float bx,float by){
            float dx=bx-ax,dy=by-ay,t=Mathf.Clamp01(((x-ax)*dx+(y-ay)*dy)/(dx*dx+dy*dy));
            float a=x-ax-t*dx,b=y-ay-t*dy;return Mathf.Sqrt(a*a+b*b);
        }
        float sin=MathF.Sin(angle*MathF.PI/180),cos=MathF.Cos(angle*MathF.PI/180),ox=spec.OriginX*20,oy=spec.OriginY*20;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=(x+.5f)*20/n-ox,v=(y+.5f)*20/n-oy,a=ox+u*cos-v*sin,b=oy+u*sin+v*cos;
            float d=Math.Min(Dist(a,b,5,5,15,15),Dist(a,b,15,5,5,15));
            values[y*n+x]=new Color32(255,255,255,(byte)Math.Round(255*Mathf.Clamp01(.5f+(spec.Stroke*.5f-d)*n/20)));
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
        tex.SetPixels32(values);tex.Apply(false,true);return tex;
    }
    public void Dispose(){if(tapeTexture!=null){UnityEngine.Object.Destroy(tapeTexture);tapeTexture=null;}for(int i=0;i<frames.Length;i++)if(frames[i]!=null){UnityEngine.Object.Destroy(frames[i]);frames[i]=null;}}
}
