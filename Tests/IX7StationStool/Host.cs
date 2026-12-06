namespace Fixture;

// Host-facing job data used by the production SelectToil and standing draw path.
class Blueprint_Install : Thing {}
class JobDriver_TakeToBed : JobDriver {}
class Bill_Medical {}
class Recipe { public float workAmount; public object workSkill; }
class PlantProperties { public bool IsTree; }
static class SkillDefOf { public static readonly object Cooking=new(); }
enum ToilCompleteMode { Instant, Delay, Never, FinishedBusy }
class Toil {
    public string debugName;
    public ToilCompleteMode defaultCompleteMode;
    public bool handlingFacing;
    public Action tickIntervalAction;
}
partial class Pawn { public IntVec3 InteractionCell; }
partial class Job { public object bill; public Recipe RecipeDef; }
partial class JobDriver { public Toil Current; }
partial class Path { public Target Destination=new(); }
partial class Def { public PlantProperties plant; }

static partial class DailyHands {
    static Model footstool;
    static Model part(string id)=>id=="stool"?new Model{maxX=1,maxY=1,maxZ=1}:throw new NotSupportedException(id);
}
static class Carried {
    internal const float Height=.07f;
    internal static readonly Vector3 Offset=new(.09f,0,.03f);
    internal static float LiftOf(Pawn p, ref Vector3 pos){pos+=Offset;return Height;}
}
partial struct Vector3 {
    public static Vector3 MoveTowards(Vector3 from,Vector3 to,float step)=>from+ClampMagnitude(to-from,step);
}
