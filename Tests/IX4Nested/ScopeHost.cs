using System.Reflection;

class Api {}
static class AccessTools {
    internal static MethodInfo DeclaredMethod(Type owner,string name,Type[] args)=>
        owner.GetMethod(name,BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly,null,args,null);
}
enum Priority { First }
class HarmonyMethod(Type owner,string name) {
    internal MethodInfo Method=>owner.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);
    public Priority priority;
}
class Harmony {
    public void Patch(MethodInfo target,HarmonyMethod prefix,HarmonyMethod finalizer){
        if(target.DeclaringType!=typeof(IsoRim.People)||target.Name!="Draw")throw new InvalidOperationException();
        IsoRim.People.Begin=prefix.Method;
        IsoRim.People.End=finalizer.Method;
    }
}
namespace IsoRim {
    static class People {
        internal static MethodInfo Begin,End;
        public static bool Draw(Pawn pawn,Vector3 position,bool other)=>true;
        // The absent native assembly is represented only by its enclosing call.
        // The body hook, ownership decisions and capture hooks are selected source.
        internal static void InDraw(Pawn pawn,Action body){
            object[] arguments={pawn,null};
            Begin?.Invoke(null,arguments);
            Exception fault=null;
            try{body();}catch(Exception e){fault=e;throw;}finally{
                if(End!=null)End.Invoke(null,End.GetParameters().Length==2?new[]{arguments[1],fault}:new[]{arguments[1]});
            }
        }
    }
}
