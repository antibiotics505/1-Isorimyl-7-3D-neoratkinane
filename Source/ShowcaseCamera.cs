using System;
using System.Numerics;

namespace RatkinSettingsPreview;

// Framing is supplied by the model adapter. Heights use model space, angles use degrees.
public enum ShowcaseShot { FullBody, Eyes, Rear }
public sealed class ShowcaseCamera {
    readonly Vector4 full, eyes, rear;
    readonly Vector4 settleTolerance;
    Vector4 position, velocity, destination;
    double start;
    internal const float DefaultDecay=8f;
    float decay=DefaultDecay;

    public ShowcaseCamera(Vector4 fullBody, Vector4 eyeCloseup, Vector4 rearOverhead, double now)
        : this(fullBody,eyeCloseup,rearOverhead,now,Vector4.Zero) {}

    internal ShowcaseCamera(Vector4 fullBody, Vector4 eyeCloseup, Vector4 rearOverhead, double now, Vector4 settleTolerance){
        full=position=destination=fullBody; eyes=eyeCloseup; rear=rearOverhead; start=now;
        this.settleTolerance=settleTolerance;
    }
    internal bool AtRest=>position==destination && velocity==Vector4.Zero;
    public Vector4 At(double now)=>Evaluate(now,out _);
    Vector4 Evaluate(double now,out Vector4 speed){
        float t=(float)Math.Max(0,now-start);
        var delta=position-destination;
        var b=velocity+decay*delta;
        float e=MathF.Exp(-decay*t);
        speed=(velocity-decay*t*b)*e;
        var residual=(delta+t*b)*e;
        bool settled=settleTolerance==Vector4.Zero
            ? residual.LengthSquared()<=1e-8f && speed.LengthSquared()<=1e-6f
            : Within(Vector4.Abs(residual),settleTolerance) && Within(Vector4.Abs(speed),settleTolerance*8f);
        if(settled){
            position=destination;velocity=speed=Vector4.Zero;
            return destination;
        }
        return destination+residual;
    }
    static bool Within(Vector4 value,Vector4 bound)=>value.X<=bound.X&&value.Y<=bound.Y&&value.Z<=bound.Z&&value.W<=bound.W;
    public void Select(ShowcaseShot next,double now){
        var target=next switch {
            ShowcaseShot.Eyes=>eyes, ShowcaseShot.Rear=>rear, ShowcaseShot.FullBody=>full,
            _=>throw new ArgumentOutOfRangeException(nameof(next))
        };
        Select(target,now);
    }
    internal void Select(Vector4 target,double now,float nextDecay=DefaultDecay){
        // Re-selecting the same framing (including a strength change) preserves travel and velocity.
        if(MathF.Abs(MathF.IEEERemainder(target.X-destination.X,360))<.0001f &&
           target.Y==destination.Y && target.Z==destination.Z && target.W==destination.W)return;
        var current=Evaluate(now,out var speed);
        // Orbit via the closest equivalent heading, including when retargeted mid-turn.
        target.X=current.X+MathF.IEEERemainder(target.X-current.X,360);
        position=current; velocity=speed; destination=target; start=now; decay=nextDecay;
    }
}
