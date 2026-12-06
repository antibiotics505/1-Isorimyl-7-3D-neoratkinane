"""Build and exercise the source's cast recorder and stance resolver at a fixed simulation tick."""
from pathlib import Path
import os, subprocess, sys, tempfile
source = (Path(sys.argv[1])/'Source/WeaponStances59.cs').read_text(encoding="utf-8")
def method(first, last):
    return source[source.index(first):source.index(last)]
record = method(' sealed class AbilityShot {',' static void InitAbilityShots')
handlers = method(' static void AbilityShotPostfix',' static Motion LoadMotion')
with_actor = 'ResolveWeaponVerb(Pawn ' in handlers
program = """
using System.Runtime.CompilerServices;
class Equipment { public Thing Primary; }
class Pawn { public Equipment equipment = new(); }
class Thing { public T TryGetComp<T>() where T:class=>null; }
class CompEquippableAbility { public object AbilityForReading; }
class Verb { public Thing EquipmentSource; }
class Verb_CastAbility:Verb { public Pawn CasterPawn; public object ability=new(); public LocalTargetInfo CurrentTarget; }
record struct LocalTargetInfo(int Id){ public static LocalTargetInfo Invalid=>new(-1); }
class Stance_Busy { public LocalTargetInfo focusTarg=LocalTargetInfo.Invalid; public Verb verb; }
class Stance_Cooldown:Stance_Busy {}
class MotionData { public int attackDurationTicks=18; }
class Motion { public MotionData Data =new(); }
class Asset {public Motion Motion=new(); }
class TickManager {public int TicksGame;}
class Find {public static TickManager TickManager=new();}
class WeaponEquipment59 {
    static bool CombatMotionEnabled=true;
    static Asset model=new(); static Asset CombatAsset(Pawn p,Thing t)=>model; static bool InScope(Pawn p)=>false;
    static Dictionary<string,Asset> assets=new();static void CombatShot(Pawn p,Thing t){}
RECORD
HANDLERS
    static int Main(){
        var a=new Pawn();var b=new Pawn();var item=new Thing();var other=new Thing();
        var cast=new Verb_CastAbility{EquipmentSource=item,CasterPawn=a,CurrentTarget=new(42)};
        var cooldown=new Stance_Cooldown();var invalid=LocalTargetInfo.Invalid;
        int fail=0;
        void Check(string name,Pawn owner,Thing held,Stance_Busy stance,int tick,Verb verb,LocalTargetInfo target,int recorded){
            Find.TickManager.TicksGame=tick;owner.equipment.Primary=held;
            var observed=ResolveWeaponVerb(ARGSheld,model,stance,out var got,out var shotTick);
            bool pass=ReferenceEquals(observed,verb)&&got==target&&shotTick==recorded;
            if(!pass)fail++;
            Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}: verb present={observed!=null}, target={got.Id}, recordedTick={shotTick}");
        }
        a.equipment.Primary=item;Find.TickManager.TicksGame=100;AbilityShotPostfix(cast,true);
        Check("same caster cooldown, exact tick",a,item,cooldown,100,cast,new(42),100);
        a.equipment.Primary=null;b.equipment.Primary=item;
        Check("new owner, same tick, empty cooldown",b,item,cooldown,100,null,invalid,-1);
        var native=new Verb{EquipmentSource=item};var nativeStance=new Stance_Cooldown{verb=native,focusTarg=new(31)};
        Check("new owner live verb",b,item,nativeStance,100,native,new(31),-1);
        Check("different item",a,other,cooldown,100,null,invalid,-1);
        Check("warmup is not a cooldown",a,item,new Stance_Busy(),100,null,invalid,-1);
        Check("end of bridge window",a,item,cooldown,118,cast,new(42),100);
        Check("expired window",a,item,cooldown,119,null,invalid,-1);
        Check("time before cast",a,item,cooldown,99,null,invalid,-1);
        b.equipment.Primary=item;Find.TickManager.TicksGame=101;
        var recast=new Verb_CastAbility{CasterPawn=b,EquipmentSource=item,CurrentTarget=new(88)};
        AbilityShotPostfix(recast,true);
        Check("new owner's own cast",b,item,cooldown,101,recast,new(88),101);
        Check("old owner after new cast",a,item,cooldown,101,null,invalid,-1);
        return fail>0?1:0;
    }
}
""".replace("RECORD",record).replace("HANDLERS",handlers).replace("ARGS","owner," if with_actor else "").replace("class Thing {","class Thing { public Def def=new();").replace("class Equipment {","class Def { public string defName=\"sample\"; }\nclass Equipment {")
with tempfile.TemporaryDirectory() as directory:
    root=Path(directory)
    (root/'Check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><WarningLevel>0</WarningLevel></PropertyGroup></Project>')
    (root/'Program.cs').write_text(program)
    env={**os.environ,'DOTNET_NOLOGO':'1','DOTNET_CLI_TELEMETRY_OPTOUT':'1'}
    sys.exit(subprocess.run([os.environ.get('DOTNET','dotnet'),'run','--project',str(root/'Check.csproj'),'-c','Release','-p:NuGetAudit=false'],env=env).returncode)
