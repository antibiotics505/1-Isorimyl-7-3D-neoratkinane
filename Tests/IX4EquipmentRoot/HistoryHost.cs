class FleckDef {public FleckGraphic graphicData=new();}
class FleckGraphic {public FleckMaterial Graphic=new();}
class FleckMaterial {public Material MatSingle=new();}
static class Projectiles {public static int Flashes;public static Pawn LastFlasher;}
static partial class WeaponEquipment59 {
#if FX_MESH
    static int fxSweepFrame;
    static object combatTracers=new();
    public static void DisposeMap(Map map)=>ReleaseMapEffects(map);
#endif
    const bool CombatEffectsEnabled=true,CombatMotionEnabled=true;
#if FIGURE_PASS
    static bool OwnsCombatBody(Pawn pawn)=>InFigurePass(pawn);
#endif
    public static bool Fire(Pawn p,float size)=>!CombatFlashPrefix(p.Map,new(),size,new(){CasterPawn=p,EquipmentSource=p.equipment.Primary});
    public static void SetDraw(Pawn p,Matrix4x4 root,bool held=true,int attack=599,bool swinging=true){
        var frame=new FigureFrame{Pawn=p,Body=root};
        Resolve(frame,root);
#if PLACEMENT
        TryPlacedState(p,out var state);
#else
        var state=states.GetOrCreateValue(p);state.TakeoverFrame=Time.frameCount;
#endif
        // Change this actor's native posture, attack, and held item between draws.
        state.Pose.Held=held;state.Pose.AttackTick=attack;state.Pose.AttackProgress=swinging?.4f:-1;
        Api.Cards.Clear();Api.Ribbons.Clear();
        Submit(p);
        state.Pose.Held=true;state.Pose.AttackTick=599;
    }
}

#if FX_MESH
namespace UnityEngine {
    static class Object{
        public static void Destroy(global::Mesh mesh){
            if(mesh.Destroyed)throw new InvalidOperationException("mesh released twice");
            mesh.Destroyed=true;
        }
    }
}
#endif
