using N=System.Numerics;
public struct Quaternion(N.Quaternion q) {
    internal N.Quaternion Value=q;
    public static Quaternion FromToRotation(Vector3 a,Vector3 b){
        var x=a.normalized.V;var y=b.normalized.V;float dot=N.Vector3.Dot(x,y);
        if(dot<-.99999f)return new(N.Quaternion.CreateFromAxisAngle(N.Vector3.UnitY,MathF.PI));
        return new(N.Quaternion.Normalize(new N.Quaternion(N.Vector3.Cross(x,y),1+dot)));
    }
    public static Quaternion LookRotation(Vector3 along,Vector3 face){
        var z=along.V;
        var x=N.Vector3.Normalize(N.Vector3.Cross(face.V,z));
        var y=N.Vector3.Cross(z,x);
        return new(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(x.X,x.Y,x.Z,0,y.X,y.Y,y.Z,0,z.X,z.Y,z.Z,0,0,0,0,1)));
    }
}
static class VectorMath {public static void Normalize(this ref Vector3 v)=>v=v.normalized;}
class Material {}
record struct Vector2(float X,float Y) {
    public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.X+b.X,a.Y+b.Y);
    public static Vector2 operator *(Vector2 a,float f)=>new(a.X*f,a.Y*f);
}
class Verb { public Pawn CasterPawn; public Thing EquipmentSource; public class Props {public bool IsMeleeAttack=true;} public Props verbProps=new(); }
class Mesh {
    public static int Created; public bool Destroyed;
    public Mesh(){Created++;}
    Vector3[] positions;Vector2[] texture;Color[] tints;
    // Uploads copy managed data. Queued draws retain references to the native mesh.
    public Vector3[] vertices {get=>positions.ToArray();set=>positions=value.ToArray();}
    public Vector2[] uv {get=>texture.ToArray();set=>texture=value.ToArray();}
    public Color[] colors {get=>tints.ToArray();set=>tints=value.ToArray();}
    public string name;public int[] triangles;
    public void MarkDynamic(){} public void RecalculateBounds(){}
}
class MaterialPropertyBlock {
    readonly Dictionary<int,float> floats=new();
    readonly Dictionary<int,Color> colours=new();
    public void SetFloat(int prop,float value)=>floats[prop]=value;
    public void SetColor(int prop,Color value)=>colours[prop]=value;
    public float GetFloat(int prop)=>floats.GetValueOrDefault(prop);
    public Color GetColor(int prop)=>colours.GetValueOrDefault(prop);
}
record struct Color(float r,float g,float b,float a){public static Color white=>new(1,1,1,1);}
static class Mathf {public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b); public static float Clamp01(float x)=>Math.Clamp(x,0,1);
    public const float PI=MathF.PI;public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
    public static float Sin(float x)=>MathF.Sin(x);public static float Cos(float x)=>MathF.Cos(x);public static float SmoothStep(float a,float b,float t)=>a+(b-a)*t*t*(3-2*t);}
enum FigureMeshFlags { None }
static class MeshPool {public static object plane10=new();}
static class View3D {public static Vector3 Forward=>new(0,0,1);}
static partial class WeaponEquipment59 {
#if !FX_HISTORY
#if FX_TICKS
    static readonly CombatFx fxState=new(){Flash=600,FlashMaterial=new()};
#else
    static readonly CombatFx fxState=new(){Flash=10,FlashMaterial=new()};
#endif
    static CombatFx FxFor(Pawn p,Thing t)=>fxState;
    static CombatFx NestedEffectHistory(Pawn p,Thing t)=>fxState;
    const bool CombatMotionEnabled=false;
#endif
#if FX_HISTORY
    public static float CombatClock=>BodyPartMotion.Clock;
#else
    public static float CombatClock=600;
#endif
    public static bool Swinging;
    const float CombatTrailLifetime=.09f,CombatTrailBrightness=.95f;
    static bool TrailSockets(Asset asset,out Socket root,out Socket tip){
        root=new("body",new(0,1,0),Vector3.forward);tip=new("body",new(0,1,2),Vector3.forward);
        return Swinging;
    }
    const int fxDistortion=3;
    static Material heatMaterial=new(),slashMaterial=new();
    const int fxColour=1,fxSecond=2;
    static Material flameMaterial=new();
    public static void InPass(Pawn p,System.Action draw){
#if FIGURE_PASS
        BeginEquipmentFigure(p,out var prev);
        try{draw();}finally{EndEquipmentFigure(prev);}
#else
        draw();
#endif
    }
}

#if !FX_HISTORY
static class BodyPartMotion {public static double PreciseClock=>WeaponEquipment59.CombatClock;}
#endif
