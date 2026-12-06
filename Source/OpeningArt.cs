using System;
using UnityEngine;

namespace RatkinSettingsEntryProof;

internal sealed class OpeningArt : IDisposable {
    Texture2D paper,meter;
    Color32[] track;
    int logicalW,logicalH;
    static Color32 Mix(Color32 a,Color32 b,float k)=>
        new((byte)(a.r+(b.r-a.r)*k+.5f),(byte)(a.g+(b.g-a.g)*k+.5f),(byte)(a.b+(b.b-a.b)*k+.5f),255);
    static readonly Color32 start=new(248,217,230,255),mid=new(255,249,248,255),end=new(244,200,218,255),speck=new(183,86,126,255);
    static readonly Color32 outline=new(117,51,78,255),empty=new(245,201,218,255),fill=new(174,78,120,255),dot=new(255,219,230,255);
    static Texture2D Texture(int w,int h)=>new(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
    // CSS gradient coordinates use a line through the center, projected along the CSS angle.
    internal void Background(Rect r){
        int w=Math.Max(1,(int)Math.Round(r.width)),h=Math.Max(1,(int)Math.Round(r.height));
        if(w!=logicalW||h!=logicalH){
            if(paper!=null)UnityEngine.Object.Destroy(paper);
            logicalW=w;logicalH=h;
            // The repeating 8px paper grain stays in logical pixels at all window sizes.
            var pixels=new Color32[w*h];
            Span<float> grain=stackalloc float[64];
            for(int j=0;j<8;j++)for(int i=0;i<8;i++){
                float d=MathF.Sqrt((i-3.5f)*(i-3.5f)+(j-3.5f)*(j-3.5f));
                grain[j*8+i]=.27f*Math.Clamp((1.65f-d)/.65f,0,1);
            }
            float length=.5735764f*w+.819152f*h,fadeLength=.6691306f*w+.7431448f*h;
            for(int y=0;y<h;y++){
                float v=(y+.5f)*.819152f,v2=(y+.5f)*.7431448f;
                int line=(h-y-1)*w;
                for(int x=0;x<w;x++){
                    float g=((x+.5f)*.5735764f+v)/length, f=((x+.5f)*.6691306f+v2)/fadeLength;
                    var baseColor=g<.45f?Mix(start,mid,g/.45f):g>.65f?Mix(mid,end,(g-.65f)/.35f):mid;
                    pixels[line+x]=Mix(baseColor,speck,grain[(y&7)*8+(x&7)]*Math.Max(0,Math.Max(1-f/.37f,(f-.67f)/.33f)));
                }
            }
            paper=Texture(w,h);paper.SetPixelData(pixels,0);paper.Apply(false,true);
        }
        GUI.DrawTexture(r,paper,ScaleMode.StretchToFill,true);
    }
    static double Noise(int i,int j){
        uint k=unchecked((uint)(i*374761393)^(uint)(j*668265263)^97531u);
        k=unchecked((k^(k>>13))*1274126177u);
        return (k^(k>>16))/(double)uint.MaxValue;
    }
    internal void Meter(Rect r,float progress,double time,float stroke,float scale){
        int w=Math.Max(1,(int)Math.Round(r.width*scale)),h=Math.Max(1,(int)Math.Round(r.height*scale));
        if(meter==null||meter.width!=w||meter.height!=h){
            if(meter!=null)UnityEngine.Object.Destroy(meter);
            meter=Texture(w,h);track=new Color32[w*h];
        }
        float rad=h*.5f,edge=stroke*scale,front=edge+progress*(w-2*edge);
        for(int y=0;y<h;y++){
            float dy=y+.5f-rad;
            float a=rad-MathF.Sqrt(Math.Max(0,rad*rad-dy*dy)),ir=Math.Max(0,rad-edge);
            float b=Math.Abs(dy)>=ir?w*.5f:rad-MathF.Sqrt(ir*ir-dy*dy);
            int line=(h-1-y)*w;
            for(int x=0;x<w;x++){
                float dist=Math.Min(x+.5f,w-x-.5f);
                Color32 c=Mix(outline,x+.5f<front?fill:empty,Math.Abs(dy)>=ir?0:Math.Clamp(dist-b+.5f,0,1));
                c.a=(byte)(255*Math.Clamp(dist-a+.5f,0,1));
                track[line+x]=c;
            }
        }
        // Wrap indices, not the phase, so existing dots keep their pulse across pitch boundaries.
        double tx=-18*time,ty=13*time;
        int j0=(int)Math.Floor((-ty-4)/9),j1=(int)Math.Ceiling((r.height-ty+4)/9);
        for(int j=j0;j<=j1;j++){
            double cy=(j*9+ty)*scale, shift=tx+(j%2!=0?4.5:0);
            int i0=(int)Math.Floor((-shift-4)/9),i1=(int)Math.Ceiling((front/scale-shift+4)/9);
            for(int i=i0;i<=i1;i++){
                double cx=(i*9+shift)*scale,q=Noise(i,j);
                double phase=2*Math.PI*(.47*time+i*.095+j*.19+q*.28);
                double s=.5+.5*Math.Sin(phase+.42*Math.Sin(.78*time+i*.49-j*.19));s=s*s*(3-2*s);
                double radius=(.72+(1.15+q*1.28)*s)*scale;
                for(int y=Math.Max(0,(int)Math.Floor(cy-radius));y<Math.Min(h,cy+radius+1);y++){
                    for(int x=Math.Max(0,(int)Math.Floor(cx-radius));x<Math.Min(front,cx+radius+1)&&x<w;x++){
                        int k=(h-y-1)*w+x;
                        var c=track[k];if(c.r!=fill.r||c.g!=fill.g)continue;
                        double dx=x+.5-cx,dy=y+.5-cy;
                        track[k]=Mix(c,dot,.83f*(float)Math.Clamp(radius+.5-Math.Sqrt(dx*dx+dy*dy),0,1));
                    }
                }
            }
        }
        meter.SetPixelData(track,0);meter.Apply(false,false);GUI.DrawTexture(r,meter,ScaleMode.StretchToFill,true);
    }
    public void Dispose(){
        if(paper!=null)UnityEngine.Object.Destroy(paper);
        if(meter!=null)UnityEngine.Object.Destroy(meter);
        paper=meter=null;track=null;logicalW=logicalH=0;
    }
}