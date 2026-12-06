public class ThingDef {public string defName="fixture";}
public enum FigureMode {Human, Card}
static partial class PawnFigureOwnership {
    static bool installed=true;
    static Action refresh=()=>{};
    public static bool DefaultPolicy=true;
    static FigureMode nativeMode(ThingDef race){
        BeginRacePolicy(race);
        if(DefaultPolicy)AcceptDefault(race);
        return FigureMode.Card;
    }
    public static void Dispatch(FigureFrame f)=>Draw(f);
}
// Register production Harmony entry points against stand-in host signatures.
// Deliver prefix/finalizer state around the figure hook exactly as recorded.
static class AccessTools {
    public static MethodInfo Method(Type type,string name,Type[] args)=>type?.GetMethod(name,args);
}
static class Log { public static void Warning(string s)=>throw new InvalidOperationException(s); }
class HarmonyMethod(Type type,string name) {
    public MethodInfo Method=>type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
}
class Harmony {
    public Harmony(string id){}
    public static MethodInfo Begin,End,Blanket;
    public void Patch(MethodInfo method,HarmonyMethod prefix=null,HarmonyMethod finalizer=null) {
        if(method.DeclaringType==typeof(IsoRim.SleeperBlanket))Blanket=prefix.Method;
        if(method.DeclaringType==typeof(IsoRim.People)){Begin=prefix?.Method;End=finalizer?.Method;}
    }
}
namespace IsoRim {
    static class SleeperBlanket {
        public static void Draw(Pawn p,Building_Bed b,Vector3 v,float yaw,float size,float lift){}
        public static Vector3 Origin(Pawn p,Building_Bed b,Vector3 v){
            object[] args={p,b,v,0f,1f};
            Harmony.Blanket.Invoke(null,args);
            return (Vector3)args[2];
        }
    }
    static class People {
        public static bool Draw(Pawn p,Vector3 v,bool b)=>true;
        public static void Pass(FigureFrame f,Action beforeHook=null,Action afterHook=null){
            object[] args={f.Pawn,null};
            Harmony.Begin?.Invoke(null,args);
            try{
                beforeHook?.Invoke();
                PawnFigureOwnership.Dispatch(f);
                afterHook?.Invoke();
            }finally{Harmony.End?.Invoke(null,args);}
        }
    }
}
