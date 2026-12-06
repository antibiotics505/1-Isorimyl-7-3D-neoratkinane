using UnityEngine;

namespace RatkinFacePlaybackTest;

// Geometry, inks and masks come from the approved .binding::after and .stage::before.
// Standard-width skins use the browser-rendered plates. Other sizes retain the CSS pitch in logical pixels.
internal sealed class CoverPaper : SettingsPresentation.IBookPaper {
    sealed class Layer : IDisposable {
        internal Texture2D Printed;
        internal (int W,int H,float Width,float Height) Key;
        internal CancellationTokenSource Stop;
        internal Task<byte[]> Job;
        public void Dispose(){Stop?.Cancel();Stop?.Dispose();Stop=null;Job=null;if(Printed!=null)UnityEngine.Object.Destroy(Printed);Printed=null;}
    }
    readonly Layer binding=new(),stage=new();
    readonly Texture2D bakedBinding,bakedStage;
    public CoverPaper(Texture2D binding,Texture2D stage){bakedBinding=binding;bakedStage=stage;}
    public Texture2D For(Rect rect,bool left,float scale){
        var reference=left?bakedBinding:bakedStage;
        if(reference!=null && scale<=2.01f && Math.Abs(rect.width-(left?365.4f:649.6f))<.55f && Math.Abs(rect.height-(left?680:609))<.55f)return reference;
        var layer=left?binding:stage;
        int w=Math.Clamp((int)MathF.Round(rect.width*scale),1,4096),h=Math.Clamp((int)MathF.Round(rect.height*scale),1,4096);
        var key=(w,h,rect.width,rect.height);
        if(layer.Key!=key){
            layer.Dispose();layer.Key=key;layer.Stop=new CancellationTokenSource();
            var ct=layer.Stop.Token;
            layer.Job=Task.Run(()=>Raster(w,h,rect.width,rect.height,left,ct),ct);
        }
        if(layer.Job?.IsCompletedSuccessfully==true){
            var pixels=layer.Job.Result;layer.Job=null;
            layer.Printed=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            layer.Printed.SetPixelData(pixels,0,0);layer.Printed.Apply(false,true);
        }
        return layer.Printed;
    }
    static byte[] Raster(int w,int h,float width,float height,bool left,CancellationToken token){
        var data=new byte[checked(w*h*4)];
        double pitch=left?6:7,inner=left?1.1:1.25,outer=left?1.45:1.6,cut=left?.76:.44;
        double angle=(left?174:124)*Math.PI/180,ax=Math.Sin(angle),ay=-Math.Cos(angle);
        double extent=Math.Abs(width*ax)+Math.Abs(height*ay);
        for(int y=0;y<h;y++){
            token.ThrowIfCancellationRequested();double py=(y+.5)*height/h,dy=py%pitch-pitch*.5;
            int offset=(h-1-y)*w*4;
            for(int x=0;x<w;x++){
                double px=(x+.5)*width/w,dx=px%pitch-pitch*.5;
                double gradient=.5+((px-width*.5)*ax+(py-height*.5)*ay)/extent;
                double mask=Math.Clamp((gradient-cut)/(1-cut),0,1)*(left?.33:.41);
                double dot=Math.Clamp((outer-Math.Sqrt(dx*dx+dy*dy))/(outer-inner),0,1);
                double ray=0;
                if(!left){
                    double arc=(Math.Atan2(px-width*.88,height*.47-py)*180/Math.PI-24+720)%360;
                    ray=arc%28<13?14d/255:28d/255;
                }
                int i=offset+4*x;
                for(int c=0;c<3;c++){
                    double baseValue=left?(c==0?237:c==1?172:196):(c==0?255:c==1?247:244);
                    double ink=left?(c==0?164:c==1?71:104):(c==0?172:c==1?69:108);
                    double rayValue=ray==14d/255?(c==0?240:c==1?178:199):(c==0?242:c==1?168:195);
                    data[i+c]=(byte)Math.Clamp(Math.Round(baseValue+mask*((ink-baseValue)*dot*(1-ray)+(rayValue-baseValue)*ray)),0,255);
                }
                data[i+3]=255;
            }
        }
        return data;
    }
    public void Dispose(){binding.Dispose();stage.Dispose();}
}
