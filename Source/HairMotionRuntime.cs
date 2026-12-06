using System;
using System.Runtime.CompilerServices;
using IsoRim;
using UnityEngine;
using Verse;
using Numerics=System.Numerics;

namespace RatkinFacePlaybackTest;

internal static class HairMotionRuntime {
    // Draw adapters pass the hair's existing matrix. Shader positions, probe
    // positions and the garment envelope all follow the same attachment pose.
    static readonly int BendId=Shader.PropertyToID("_HairBend5028");
    static readonly int FlexId=Shader.PropertyToID("_HairFlex5028");
    static readonly ConditionalWeakTable<Pawn,FigureState> mapMotion=new();
    static readonly ConditionalWeakTable<Mesh,Profile> profiles=new();
    static readonly ConditionalWeakTable<Pawn,Contact> mapContacts=new(),bookContacts=new();
    static readonly ConditionalWeakTable<Mesh,Profile>.CreateValueCallback prepareProfile=CreateProfile;

    sealed class FigureState {
        public readonly HairMotionSignal Signal=new();
        public int MapId=int.MinValue;
        public string HairStyle;
        public int RenderSession, ClockDomain;
    }

    sealed class Profile {
        public readonly float Length;
        public readonly Vector3[] Probes;
        public Profile(Mesh mesh){
            Length=Math.Clamp(.985f-mesh.bounds.min.y,.24f,.39f);
            // Keep two sides of each polar XY slice. The probes constrain
            // motion relative to the fitted garment; neutral geometry is immutable.
            const int angles=8,heights=4;
            var min=new Vector3?[angles*heights];
            var max=new Vector3?[angles*heights];
            var low=new float[angles*heights];Array.Fill(low,float.PositiveInfinity);
            var high=new float[angles*heights];
            foreach(var p in mesh.vertices){
                if(p.y>=.895f||p.y<.46f)continue;
                int h=Math.Clamp((int)((p.y-.46f)/.435f*heights),0,heights-1);
                int a=Math.Min(angles-1,(int)((MathF.Atan2(p.x,p.z)+MathF.PI)/(2*MathF.PI)*angles));
                int i=h*angles+a;
                float r=p.x*p.x+p.z*p.z;
                if(r<low[i]){low[i]=r;min[i]=p;}
                if(r>high[i]){high[i]=r;max[i]=p;}
            }
            var points=new System.Collections.Generic.List<Vector3>(min.Length*2);
            for(int i=0;i<min.Length;i++){
                if(min[i] is Vector3 inner)points.Add(inner);
                if(max[i] is Vector3 outer&&outer!=min[i])points.Add(outer);
            }
            Probes=points.ToArray();
        }
    }

    static Profile CreateProfile(Mesh mesh)=>new(mesh);

    readonly record struct ContactPlane(float Gap,Vector3 Response,int Side);
    sealed class Contact {
        Mesh mesh;
        Matrix4x4 fit;
        float root;
        GarmentEnvelope59[] outfit;
        GarmentEnvelope59 book;
        ContactPlane[] planes=Array.Empty<ContactPlane>();
        int planeCount;

        internal (float Left,float Right) Limit(Mesh source,Profile profile,float height,Matrix4x4 hairToBody,
            GarmentEnvelope59[] garments,GarmentEnvelope59 bookGarment,Numerics.Vector3 motion){
            if(mesh!=source||root!=height||!fit.Equals(hairToBody)||!ReferenceEquals(outfit,garments)||!ReferenceEquals(book,bookGarment)){
                int count=0;
                const float sample=.012f;
                var x=hairToBody.MultiplyVector(Vector3.right*sample);
                var z=hairToBody.MultiplyVector(Vector3.forward*sample);
                foreach(var probe in profile.Probes){
                    float weight=FlexAt(probe.y,height,profile.Length);
                    if(weight<.02f)continue;
                    var rest=hairToBody.MultiplyPoint3x4(probe);
                    float gap=Clearance(rest,garments,bookGarment);
                    if(gap<-.055f||gap>.055f)continue;
                    float dx=Math.Clamp((Clearance(rest+x,garments,bookGarment)-Clearance(rest-x,garments,bookGarment))/(2*sample),-3,3);
                    float dz=Math.Clamp((Clearance(rest+z,garments,bookGarment)-Clearance(rest-z,garments,bookGarment))/(2*sample),-3,3);
                    if(planes.Length<profile.Probes.Length)planes=new ContactPlane[profile.Probes.Length];
                    planes[count++]=new(gap,new Vector3(dx,dz,dx*(probe.z-.025f)-dz*probe.x)*weight,
                        MathF.Abs(probe.x)<=.055f?0:Math.Sign(probe.x));
                }
                mesh=source;fit=hairToBody;root=height;outfit=garments;book=bookGarment;planeCount=count;
            }
            float left=1,right=1;
            var desired=new Vector3(motion.X,motion.Y,motion.Z);
            for(int i=0;i<planeCount;i++){
                var plane=planes[i];
                float current=plane.Gap;
                float change=Vector3.Dot(plane.Response,desired);
                float target=current+change;
                // Preserve the side of the authored surface while permitting
                // motion away from it. Contact never mutates the settled outfit.
                float limit=1;
                if(current>=0&&change<-.0001f&&target<.004f)
                    limit=Math.Clamp((current-.001f)/-change,0,1);
                else if(current<0&&change>.0001f&&target>-.003f)
                    limit=Math.Clamp((-.001f-current)/change,0,1);
                if(plane.Side<=0)left=Math.Min(left,limit);
                if(plane.Side>=0)right=Math.Min(right,limit);
                if(left==0&&right==0)break;
            }
            return(left,right);
        }
    }

    internal readonly record struct Pose(Vector4 Bend,Vector4 Flex){
        internal void Bind(MaterialPropertyBlock properties){
            properties.SetVector(BendId,Bend);
            properties.SetVector(FlexId,Flex);
        }
    }

    internal static void ClearHiddenHair(Pawn pawn)=>mapMotion.Remove(pawn);

    internal static Numerics.Vector3 Figure(FigureFrame f,Matrix4x4 attachedHead){
        var pawn=f.Pawn;
        var state=mapMotion.GetOrCreateValue(pawn);
        var map=pawn.MapHeld;
        int mapId=map?.uniqueID??-1;
        var style=pawn.story?.hairDef?.defName;
        int renderSession=AssetCompatibility.Session;
        bool movingPose=map!=null&&!f.Dead&&!f.Lying&&!f.Carried&&!f.Seated&&f.BodyShown&&!BabyBody58.IsBaby(pawn);
        double seconds=movingPose&&Find.TickManager!=null?BodyPartMotion.PreciseClock/60:0;
        if(state.MapId!=mapId||state.HairStyle!=style||state.RenderSession!=renderSession||state.ClockDomain!=BodyPartMotion.ClockDomain){
            state.RenderSession=renderSession;state.ClockDomain=BodyPartMotion.ClockDomain;
            state.Signal.Reset();state.MapId=mapId;state.HairStyle=style;
        }
        var root=attachedHead.MultiplyPoint3x4(new Vector3(0,.985f,0));
        float idle=movingPose?ElasticMotion52.Idle(pawn).Amount:0;
        return state.Signal.Sample(seconds,new Numerics.Vector2(root.x,root.z),f.Yaw,idle,movingPose);
    }

    // Every submesh and its ink use this exact packed pose. Fitted headwear
    // can lower the flexible region without changing the hair profile or pixels.
    internal static Pose Fit(Pawn pawn,Mesh mesh,Numerics.Vector3 motion,float pinHeight,
        Matrix4x4 hairToBody,GarmentEnvelope59[] garments,GarmentEnvelope59 bookGarment=null){
        const float defaultRoot=.985f;
        var profile=profiles.GetValue(mesh,prepareProfile);
        float root=Math.Min(defaultRoot,pinHeight);
        float left=1,right=1;
        if(motion.LengthSquared()>.000000001f&&(garments.Length>0||bookGarment!=null)){
            var state=(bookGarment==null?mapContacts:bookContacts).GetOrCreateValue(pawn);
            (left,right)=state.Limit(mesh,profile,root,hairToBody,garments,bookGarment,motion);
        }
        return new(new Vector4(motion.X,motion.Y,motion.Z,right),
            new Vector4(root,1/profile.Length,left,1));
    }

    static float FlexAt(float y,float root,float length){
        float t=Math.Clamp((root-y)/length,0,1);
        return t*t*(3-2*t);
    }
    static float Clearance(Vector3 point,GarmentEnvelope59[] garments,GarmentEnvelope59 bookGarment){
        float limit=bookGarment?.Radius(point)??0;
        for(int i=0;i<garments.Length;i++)limit=Math.Max(limit,garments[i].Radius(point));
        return MathF.Sqrt(point.x*point.x+point.z*point.z)-limit;
    }
}
