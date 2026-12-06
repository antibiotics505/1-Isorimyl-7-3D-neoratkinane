using System;

namespace GameUi.Translation;

// Shared, engine-independent timing. Individual pages own state and callbacks.
public sealed class MotionTrack {
    readonly float durationSeconds;
    readonly float x1,y1,x2,y2;
    float began,from,destination;
    public MotionTrack(float milliseconds,float[] curve,float initial=0){
        if(!float.IsFinite(milliseconds)||milliseconds<=0||curve?.Length!=4||
          Array.Exists(curve,v=>!float.IsFinite(v)||v<0||v>1))
            throw new ArgumentException("Unsupported easing");
        durationSeconds=milliseconds/1000f;
        (x1,y1,x2,y2)=(curve[0],curve[1],curve[2],curve[3]);
        from=destination=initial;
    }
    public float Sample(float now){
        if(now<=began||from==destination)return from;
        float elapsed=(now-began)/durationSeconds;
        if(elapsed>=1)return destination;
        float lo=0,hi=1;
        for(int i=0;i<12;i++){float m=(lo+hi)*.5f;if(Point(x1,x2,m)<elapsed)lo=m;else hi=m;}
        return from+(destination-from)*Point(y1,y2,(lo+hi)*.5f);
    }
    public void ResetAndStart(float initial,float goal,float now){from=initial;destination=goal;began=now;}
    public void Retarget(float value,float now){
        if(value==destination)return;
        from=Sample(now);destination=value;began=now;
    }
    static float Point(float a,float b,float t){float u=1-t;return 3*u*u*t*a+3*u*t*t*b+t*t*t;}
}

public static class SurfaceLayout {
    public static (float X,float Y) RotatePoint(float x,float y,float originX,float originY,float degrees){
        float a=degrees*MathF.PI/180f;
        float c=MathF.Cos(a),s=MathF.Sin(a),dx=x-originX,dy=y-originY;
        return (originX+dx*c-dy*s,originY+dx*s+dy*c);
    }
    public static (float X,float Y) AnchorEnd(float x,float y,float width,float childWidth,float end,float top)
        =>(x+width*(1-end)-childWidth,y+top);
}
