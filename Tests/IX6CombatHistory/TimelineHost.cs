class LocalTargetInfo{}
class Verb_CastAbility:Verb{public Pawn CasterPawn;public LocalTargetInfo CurrentTarget=new();}
static partial class WeaponEquipment59 {
 static readonly Dictionary<string,Asset> assets=new();
 static bool InScope(Pawn pawn)=>VisualScope(pawn);
 public static void Cast(Pawn pawn,bool success=true)=>AbilityShotPostfix(
  new(){CasterPawn=pawn,EquipmentSource=pawn.equipment.Primary},success);
}
