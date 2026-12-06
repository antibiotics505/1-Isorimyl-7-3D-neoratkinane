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
        IsoRim.People.Begin=prefix.Method.CreateDelegate<IsoRim.People.BeginDraw>();
        if(finalizer.Method.GetParameters().Length==2)
            IsoRim.People.End=finalizer.Method.CreateDelegate<Action<bool,Exception>>();
        else {
            var end=finalizer.Method.CreateDelegate<Action<bool>>();
            IsoRim.People.End=(state,fault)=>end(state);
        }
    }
}
namespace IsoRim {
    static class People {
        public delegate void BeginDraw(Pawn pawn,out bool state);
        internal static BeginDraw Begin;
        internal static Action<bool,Exception> End;
        public static bool Draw(Pawn pawn,Vector3 position,bool other)=>true;
        // The absent native assembly is represented only by its enclosing call.
        // The body hook, ownership decisions and capture hooks are selected source.
        internal static void InDraw(Pawn pawn,Action body){
            bool state=false;
            Begin?.Invoke(pawn,out state);
            Exception fault=null;
            try{body();}catch(Exception e){fault=e;throw;}finally{End?.Invoke(state,fault);}
        }
    }
}
