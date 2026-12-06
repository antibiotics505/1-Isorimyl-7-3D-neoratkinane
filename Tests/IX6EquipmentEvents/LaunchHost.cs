public readonly partial record struct Vector3 {public static Vector3 zero=>default;}
public readonly partial record struct Matrix4x4 {
    public static Matrix4x4 TRS(Vector3 offset,Quaternion rotation,Vector3 scale)=>new(scale.x);
}
public struct Quaternion { public static Quaternion FromToRotation(Vector3 from,Vector3 to)=>default; }
public partial class Pawn {
    public ThingDef def=new();public bool Spawned=true;public Age ageTracker=new();
    public sealed class Age {public int AgeBiologicalYears=30;}
}
static class BodyProfile53 {
    public static bool IsRace(ThingDef race)=>true;
    internal sealed class Profile {public string Shape="Thin";}
    public static Profile Read(Pawn p)=>new();
}
public partial class Projectile {public (int x,int z) Position;}
static partial class Mathf {
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static float Max(float a,float b)=>Math.Max(a,b);
}
static partial class Api {public static class Dev {public static bool View3DActive=true;} public static Vector3 DrawnStart(Projectile p)=>default;}
static class PlaybackMod {public const bool Enabled=true,Ready=true;public static bool InScope(Pawn p)=>true;}
static class Floors {
    public static bool On=>false;
    public static bool RowMatrix(int z,out Matrix4x4 pose){pose=default;return true;}
    public static Vector3 RowOffset(int z)=>default;
    public static Matrix4x4 DrawnMatrix(Matrix4x4 matrix)=>matrix;
}
class FlightPath {
    public Vector3 origin,lead;
    public Vector3 Point(float progress)=>Vector3.forward*progress;
}
static partial class Projectiles {
    public static FlightPath PathOf(Projectile p,out float flown){flown=.5f;return new();}
}
static partial class WeaponEquipment59 {
    public static bool Enabled=>true;
    sealed class Bounds {public Vector3 max=Vector3.right;}
    sealed class Mesh {public Bounds bounds=new();}
    sealed class MeshAsset {public Mesh mesh=new();}
    sealed partial class Surface {public MeshAsset Mesh=new();}
    sealed partial class FlightPart {
        public int Block,Ink,DrawFrame,Draws;public Bounds LastBounds;
        public Matrix4x4 LastDrawingMatrix;public Vector3 LastPoint,LastDirection;
    }
    public static int PostDraws;
    public static float SubmittedFlightScale;
    static void projectilePostDraw(Projectile p)=>PostDraws++;
    static void DrawPart(Surface part,Matrix4x4 matrix,int block,int ink)=>SubmittedFlightScale=matrix.Size;
    public static Pawn Unseen(){
        var p=Pawn(arrow:true);
        states.GetOrCreateValue(p).Frame=-100;return p;
    }
    public static Projectile NewShot(Pawn p)=>new(){Launcher=p,Weapon=p.equipment.Primary};
    public static void Fire(Projectile p)=>ProjectileLaunched(p);
    public static bool NativeDraw(Projectile p){bool result=true;return ProjectileDrawPrefix(p,ref result);}
    public static bool Loaded(Pawn p)=>states.GetOrCreateValue(p).Pose.Parts["flying"].Visible;
}
