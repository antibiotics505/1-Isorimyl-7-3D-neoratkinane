using System;
using System.Numerics;

namespace RatkinFacePlaybackTest;

// Motion in the head's resting coordinate system. The render adapters supply
// their own continuous time and existing root or idle pose.
internal sealed class HairMotionSignal {
    const float MaxTranslation=.025f, MaxTwist=.095f;
    Vector2 previousPosition, speed, shift, shiftVelocity;
    double previousTime;
    float previousYaw, yawSpeed, twist, twistVelocity;
    bool started;

    internal void Reset(){
        started=false;
        speed=shift=shiftVelocity=Vector2.Zero;
        yawSpeed=twist=twistVelocity=0;
    }

    internal Vector3 Sample(double time,Vector2 position,float yaw,float idle,bool enabled){
        if(!enabled||!double.IsFinite(time)||!float.IsFinite(position.X)||!float.IsFinite(position.Y)||
           !float.IsFinite(yaw)||!float.IsFinite(idle)){
            Reset();
            return Vector3.Zero;
        }

        float dt=(float)(time-previousTime);
        var delta=position-previousPosition;
        if(!started||dt<0||dt>.25f||delta.LengthSquared()>.7f*.7f){
            Reset();
            previousTime=time;
            previousPosition=position;
            previousYaw=yaw;
            started=true;
            return Vector3.Zero;
        }
        if(dt<.0001f)return new(shift,twist);

        float filter=1-MathF.Exp(-dt*12);
        var velocity=delta/dt;
        var accel=Limit((velocity-speed)*12,24);
        speed+=(velocity-speed)*filter;
        float rawTurn=MathF.IEEERemainder(yaw-previousYaw,360)/dt;
        yawSpeed+=(Math.Clamp(rawTurn,-400,400)-yawSpeed)*filter;
        previousTime=time;
        previousPosition=position;
        previousYaw=yaw;

        float angle=yaw*MathF.PI/180;
        float sin=MathF.Sin(angle),cos=MathF.Cos(angle);
        Vector2 Local(Vector2 v)=>new(cos*v.X-sin*v.Y,sin*v.X+cos*v.Y);
        var target=Limit(Local(-speed*.0045f-accel*.001f)+new Vector2(0,idle*.075f),MaxTranslation);
        float twistTarget=Math.Clamp(-yawSpeed*.00040f,-MaxTwist,MaxTwist);
        ElasticSignal52.Spring(ref shift.X,ref shiftVelocity.X,target.X,13,.69f,dt);
        ElasticSignal52.Spring(ref shift.Y,ref shiftVelocity.Y,target.Y,13,.69f,dt);
        ElasticSignal52.Spring(ref twist,ref twistVelocity,twistTarget,12,.72f,dt);
        shift=Limit(shift,MaxTranslation);
        twist=Math.Clamp(twist,-MaxTwist,MaxTwist);
        return new(shift,twist);
    }

    static Vector2 Limit(Vector2 value,float bound){
        float length=value.LengthSquared();
        return length>bound*bound?value*(bound/MathF.Sqrt(length)):value;
    }
}