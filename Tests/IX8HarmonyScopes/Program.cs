using HarmonyLib;
using IsoRim;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

enum PathKind { Normal, OriginalFault, LaterFinalizerFault }
sealed class CallbackFault(string where) : Exception(where) {}
static class Replay {
    static Action beforeLaterFault;
    static PathKind path;
    static int level,failures;
    static readonly List<string> visits=new();
    static void Trace(Exception __exception){
        if(level==2) visits.Add(__exception is null?"clean":"fault");
    }
    static void Later(Exception __exception){
        if(level==2&&path==PathKind.LaterFinalizerFault&&__exception is null){
            beforeLaterFault?.Invoke();
            throw new CallbackFault("later finalizer");
        }
    }
    static void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
    static void Figure(){
        var a=new Pawn();var b=new Pawn();bool innerNative=false,middleCorrect=false,outerCorrect=false;
        People.Original=p=>{
            if(level==0){
                WeaponEquipment59.Claim(p);
                level=1;
                try{People.Draw(b,default,false);}finally{level=0;}
                outerCorrect=WeaponEquipment59.UsesReplacement(a);
            }else if(level==1){
                WeaponEquipment59.Claim(p);
                level=2;
                try{People.Draw(a,default,false);}catch(CallbackFault){}finally{level=1;}
                middleCorrect=WeaponEquipment59.UsesReplacement(b);
            }else{
                // The inner A's body hook declines. Its native gear must still run.
                innerNative=!WeaponEquipment59.UsesReplacement(a);
                if(path==PathKind.OriginalFault)throw new CallbackFault("host body");
            }
        };
        People.Draw(a,default,false);
        Check(path+" inner declined figure retains native gear",innerNative);
        Check(path+" middle B recovers its own equipment after inner A",middleCorrect);
        Check(path+" outer A recovers its own equipment after middle B",outerCorrect);
        Check(path+" next independent figure has no prior gear claim",!WeaponEquipment59.UsesReplacement(a));
    }
    static void Publication(bool anotherDraw){
        var pawn=new Pawn();
        People.Original=p=>{
            WeaponEquipment59.Claim(p);
            if(!WeaponEquipment59.UsesReplacement(p))throw new Exception("No main receipt");
            if(level==2&&path==PathKind.OriginalFault)throw new CallbackFault("host body");
        };
        beforeLaterFault=anotherDraw?()=>{
            level=3;
            try{People.Draw(pawn,default,false);}finally{level=2;}
        }:null;
        level=2;
        try{People.Draw(pawn,default,false);}catch(CallbackFault){}finally{level=0;beforeLaterFault=null;}
        bool expected=path==PathKind.Normal||anotherDraw&&path==PathKind.LaterFinalizerFault;
        Check(path+(anotherDraw?" later valid draw keeps its own socket receipt":" an event sees a socket only from a completed draw"),
            WeaponEquipment59.HasSocket(pawn)==expected);
        Check(path+(anotherDraw?" later valid draw retains combat ownership":" previously replaced body keeps its optional motion authority"),
            WeaponEquipment59.CanOwnCombat(pawn));
    }
    static void Surface(){
        var root=new Mesh();var inner=new Mesh();var material=new Material();
        IsoGlow.Draws.Clear();
        DynamicModels.BeforeScene=(mesh,mat)=>{
            if(mesh==root){
                level=2;
                try{DynamicModels.SubmitOwn(inner,mat,default,new(),FigureMeshFlags.LightPass,0,0);}
                catch(CallbackFault){}finally{level=0;}
            }else if(path==PathKind.OriginalFault)throw new CallbackFault("host surface");
        };
        bool accepted=WeaponEquipment59.Submit(root,material);
        Check(path+" host submits the requested outer surface exactly once",IsoGlow.Draws.Count(mesh=>mesh==root)==1);
        Check(path+" outer equipment receipt acknowledges its actual scene submission",accepted);
        Check(path+" native surface count follows original execution",IsoGlow.Draws.Count(mesh=>mesh==inner)==(path==PathKind.OriginalFault?0:1));
    }
    static int Main(string[] args){
        bool figure=args.Single()=="figure";
        Console.WriteLine($"Harmony {typeof(Harmony).Assembly.GetName().Version}");
        WeaponEquipment59.Install(new Harmony("ratkin.ix8.production"));
        var target=figure?AccessTools.Method(typeof(People),nameof(People.Draw)):AccessTools.Method(typeof(DynamicModels),nameof(DynamicModels.SubmitOwn));
        new Harmony("ratkin.ix8.observe").Patch(target,finalizer:new HarmonyMethod(typeof(Replay),nameof(Trace)){priority=Priority.First});
        new Harmony("ratkin.ix8.optional").Patch(target,finalizer:new HarmonyMethod(typeof(Replay),nameof(Later)){priority=Priority.Last});
        foreach(var route in Enum.GetValues<PathKind>()){
            path=route;visits.Clear();
            if(figure)Figure();else Surface();
            Console.WriteLine(route+" callbacks "+string.Join(" -> ",visits));
            string[] expected=route switch{PathKind.Normal=>["clean"],PathKind.OriginalFault=>["fault"],_=>["clean","fault"]};
            Check(route+" follows real Harmony finalizer dispatch",visits.SequenceEqual(expected));
            if(figure){Publication(false);if(path==PathKind.LaterFinalizerFault)Publication(true);}
        }
        return failures==0?0:1;
    }
}
