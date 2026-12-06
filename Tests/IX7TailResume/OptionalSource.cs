[Flags] enum PawnRenderFlags { Clothes=1,Headgear=2 }
struct PawnDrawParms {
    public static PawnDrawParms Default=>default;
    public Pawn pawn;public bool dead;public object bed;public Rot4 facing;public int posture;public PawnRenderFlags flags;
}
namespace RatkinFacePlaybackTest {
    static partial class BodyPartMotion {
        internal static readonly List<int> CalledTicks=new();
        internal static void SetEvaluator(int start,int stride,bool neutral=false){
            Available=true;interval=()=>stride;enabled=eligible=_=>true;distance=()=>20;
            evaluate=(pawn,parms,label,tick)=>{
                CalledTicks.Add(tick);
                return new(Vector3.zero,neutral?0:(float)((long)tick-start),Vector2.one);
            };
            CalledTicks.Clear();
        }
    }
}
