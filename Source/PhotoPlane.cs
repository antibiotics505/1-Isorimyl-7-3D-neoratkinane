using System;
using System.Numerics;

namespace RatkinSettingsPreview;

// Corners come from the same composed paper plane as the caption and buttons, in backing pixels.
internal readonly record struct PhotoPlane(Vector2 TopLeft, Vector2 TopRight, Vector2 BottomRight, Vector2 BottomLeft) {
    internal bool TryMap(out Matrix4x4 map,out Matrix4x4 inverse) {
        map=inverse=default;
        Vector2 a=TopLeft,b=TopRight,c=BottomRight,d=BottomLeft;
        static float Cross(Vector2 u,Vector2 v)=>u.X*v.Y-u.Y*v.X;
        if (!(Cross(b-a,c-b)>1 && Cross(c-b,d-c)>1 && Cross(d-c,a-d)>1 && Cross(a-d,b-a)>1))return false;
        Vector2 u=b-c,v=d-c,sum=a-b+c-d;
        float det=Cross(u,v), g=Cross(sum,v)/det,h=Cross(u,sum)/det;
        if (!(1+g>0 && 1+h>0 && 1+g+h>0))return false;
        // Numerics uses row vectors. x/w and y/w are screen-space pixel coordinates.
        map=new(b.X-a.X+g*b.X,b.Y-a.Y+g*b.Y,0,g,
                d.X-a.X+h*d.X,d.Y-a.Y+h*d.Y,0,h, 0,0,1,0, a.X,a.Y,0,1);
        return Matrix4x4.Invert(map,out inverse);
    }
    internal static Vector2 At(Matrix4x4 transform,Vector2 p){
        var q=Vector4.Transform(new Vector4(p,0,1),transform);
        return new Vector2(q.X,q.Y)/q.W;
    }
    internal (int w,int h) Raster(float scale){
        float w=Math.Max(Vector2.Distance(TopLeft,TopRight),Vector2.Distance(BottomLeft,BottomRight));
        float h=Math.Max(Vector2.Distance(TopLeft,BottomLeft),Vector2.Distance(TopRight,BottomRight));
        if(!TryMap(out _,out _)||!float.IsFinite(w+h)||Math.Min(w,h)<2)return default;
        // Fixed 16px buckets minimize reallocations during small tilt fluctuations.
        scale=Math.Min(Math.Clamp(scale,1f,2f),Math.Min(1536f/w,1024f/h));
        return ((int)MathF.Ceiling(w*scale/16)*16,(int)MathF.Ceiling(h*scale/16)*16);
    }
}