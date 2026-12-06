using HarmonyLib;
using Verse;
using System.Runtime.CompilerServices;
namespace RatkinFacePlaybackTest;

// Natural hand and eye meshes require the corresponding anatomy. Artificial variants are not fitted.
internal static class UnsupportedParts
{
    sealed class Mask { internal int Bits; }
    static readonly ConditionalWeakTable<HediffSet,Mask> values=new();
    internal static void Install(Harmony h)=>h.Patch(AccessTools.Method(typeof(HediffSet),"DirtyCache"),postfix:new HarmonyMethod(typeof(UnsupportedParts),nameof(Changed)));
    static void Changed(HediffSet __instance)=>values.Remove(__instance);
    internal static int For(Pawn pawn)=>pawn?.def?.defName=="Ratkin" && pawn.health?.hediffSet is { } set ? values.GetValue(set,Read).Bits:0;
    static Mask Read(HediffSet set)
    {
        var result=new Mask();
        foreach(var hediff in set.hediffs){
            if(hediff is not (Hediff_AddedPart or Hediff_MissingPart) || hediff.Part is not {} part)continue;
            var name=part.untranslatedCustomLabel??part.customLabel;
            result.Bits|=(part.def.defName,name) switch{
                ("Shoulder","left shoulder") or ("Arm","left arm") or ("Hand","left hand")=>1,
                ("Shoulder","right shoulder") or ("Arm","right arm") or ("Hand","right hand")=>2,
                ("Eye","left eye")=>4,("Eye","right eye")=>8,_=>0};
        }
        return result;
    }
    internal static bool HideEye(int bits,string mesh)=>bits!=0 && mesh switch{
        "Eye_Sclera_L" or "Iris_Module_L"=>(bits&4)!=0,
        "Eye_Sclera_R" or "Iris_Module_R"=>(bits&8)!=0,
        _=>false};
}
