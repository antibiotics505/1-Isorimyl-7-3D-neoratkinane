using System;
namespace SettingsPresentation;

internal static class OpeningReveal {
    // Both buffers are straight RGBA in the game's bottom-up texture orientation.
    internal static void Apply(byte[] source,byte[] mask,int w,int h,float scale,double phase){
        if(phase<=0){Array.Clear(mask);return;}
        if(phase>=1){Buffer.BlockCopy(source,0,mask,0,source.Length);return;}
        double d=(w/scale<560?6:8)*scale,band=9*d;
        double lead=-d+(w+.48*h+13*d)*phase;
        for(int y=0;y<h;y++){
            int offset=(h-y-1)*w*4;
            double py=y+.5,edge=lead-.48*py;
            int left=Math.Clamp((int)Math.Floor(edge-band-d),0,w);
            int right=Math.Clamp((int)Math.Ceiling(edge+2*d),left,w);
            Buffer.BlockCopy(source,offset,mask,offset,right*4);
            Array.Clear(mask,offset+right*4,(w-right)*4);
            int gy=(int)Math.Floor(py/d);
            for(int x=left;x<right;x++){
                double px=x+.5,cover=0;int gx=(int)Math.Floor(px/d);
                for(int j=gy;j<=gy+1;j++)for(int i=gx;i<=gx+1;i++){
                    double cx=i*d,cy=j*d,r=d*.715*Math.Clamp((lead-cx-.48*cy)/band,0,1);
                    if(r<=0)continue;
                    double dx=px-cx,dy=py-cy;
                    cover=Math.Max(cover,r+.5-Math.Sqrt(dx*dx+dy*dy));
                }
                int a=offset+x*4+3;mask[a]=(byte)(source[a]*Math.Min(1,cover)+.5);
            }
        }
    }
}