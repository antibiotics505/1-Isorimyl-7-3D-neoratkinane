using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using RimWorld;
using Verse;
namespace RatkinFacePlaybackTest;

static class ApparelVisibility59 {
 public sealed class Selection {
  public bool Scoped,BedOnly;public Selection Bed;
  public Apparel[] Worn=Array.Empty<Apparel>();
  public List<Apparel> Visible=new();
  public ApparelVisualRules59.Decision[] Decisions=Array.Empty<ApparelVisualRules59.Decision>();
 }
 static readonly Dictionary<string,ApparelVisualRules59.Rule> rules=new(StringComparer.Ordinal);
 static ConditionalWeakTable<Pawn,Selection> selections=new();
 public static int Builds,NativeHiddenRequests;
 public static void Init(Harmony h){
  foreach(var pack in LoadedModManager.RunningModsListForReading){
   string path=Path.Combine(pack.RootDir,"ClothingAssets59","apparel-visual-rules.json");
   if(!File.Exists(path))continue;
   try{
    using var doc=JsonDocument.Parse(File.ReadAllText(path));
    var accepted=new HashSet<string>(StringComparer.Ordinal);
    int row=0;
    foreach(var value in doc.RootElement.EnumerateArray()){
     row++;
     try{
      var entry=value.Deserialize<ApparelVisualRules59.Rule>();ApparelVisualRules59.Validate(new[]{entry});
      if(!accepted.Add(entry.defName)){AssetCompatibility.Note("apparel asset",pack.PackageId+"/apparel-visual-rules/"+entry.defName,null);continue;}
      rules[entry.defName]=entry;
     }catch(Exception e){AssetCompatibility.Fault("apparel asset",pack.PackageId+"/apparel-visual-rules/"+row,e);}
    }
   }catch(Exception e){AssetCompatibility.Fault("apparel asset",pack.PackageId+"/apparel-visual-rules.json",e);}
  }
  h.Patch(AccessTools.Method(typeof(PawnRenderNode),nameof(PawnRenderNode.AppendRequests)),prefix:new HarmonyMethod(typeof(ApparelVisibility59),nameof(AppendRequests)));
 }
 static bool AppendRequests(PawnRenderNode __instance,PawnDrawParms parms){
  if(__instance.apparel==null||!Clothing59.Scoped(parms.pawn))return true;
  bool show=IsoRim.Api.Dev.View3DActive&&!parms.Portrait?Clothing59.AllowsNativeRequest(parms.pawn,__instance.apparel):VisibleNative(parms.pawn,__instance.apparel);
  if(!show)NativeHiddenRequests++;
  return show;
 }
 internal static bool VisibleNative(Pawn pawn,Apparel apparel){
  if(UnityData.IsInMainThread)return Get(pawn,false).Visible.Contains(apparel);
  var worn=pawn.apparel.WornApparel;
  if(!worn.Contains(apparel))return false;
  if(!rules.ContainsKey(apparel.def.defName))return true;
  return Resolve(worn).Visible.Contains(apparel);
 }
 internal static bool KeepsLayers(Selection selection,Apparel source,string candidate,Dictionary<Apparel,string> replacements){
  if(!rules.ContainsKey(source.def.defName)&&!rules.ContainsKey(candidate))return true;
  var styles=selection.Worn.Select(item=>item==source?candidate:replacements.GetValueOrDefault(item,item.def.defName)).ToArray();
  var compared=ApparelVisualRules59.Resolve(styles,rules);
  for(int i=0;i<compared.Length;i++)
   if((compared[i].hiddenBy==null)!=(selection.Decisions[i].hiddenBy==null))return false;
  return true;
 }
 internal static string[] VisibleIds(string[] ids)=>ApparelVisualRules59.Resolve(ids,rules).Where(d=>d.hiddenBy==null).Select(d=>ids[d.index]).ToArray();
 public static Selection Resolve(List<Apparel> worn)=>ResolveStyles(worn,null);
 internal static Selection ResolveStyles(List<Apparel> worn,Dictionary<Apparel,string> replacements){
  var decisions=ApparelVisualRules59.Resolve(worn.Select(a=>replacements?.GetValueOrDefault(a,a.def.defName)??a.def.defName).ToArray(),rules);
  return new Selection{Worn=worn.ToArray(),Visible=decisions.Where(d=>d.hiddenBy==null).Select(d=>worn[d.index]).ToList(),Decisions=decisions};
 }
 public static Selection Get(Pawn pawn,bool bedAppearance=true){
  var state=selections.GetOrCreateValue(pawn);var worn=pawn.apparel.WornApparel;bool scoped=Clothing59.Scoped(pawn);
  bool dirty=state.Scoped!=scoped||state.Worn.Length!=worn.Count;
  if(!dirty)for(int i=0;i<worn.Count;i++)if(!ReferenceEquals(state.Worn[i],worn[i])){dirty=true;break;}
  if(dirty){var next=scoped?Resolve(worn):new Selection{Worn=worn.ToArray(),Visible=new List<Apparel>(worn),Decisions=worn.Select((a,i)=>new ApparelVisualRules59.Decision(i,a.def.defName,null,"","")).ToArray()};state.Scoped=scoped;state.Bed=null;state.Worn=next.Worn;state.Visible=next.Visible;state.Decisions=next.Decisions;Builds++;}
  if(scoped&&bedAppearance&&BedRest.InBed(pawn)){
   // Start from inventory: an outer garment may have hidden the underlayer in
   // the standing outfit. Resolve the ordinary apparel rules on the new subset.
   if(state.Bed==null){
    var inner=new List<Apparel>();
    foreach(var article in state.Worn){
     var prop=article.def.apparel;
     if(prop.layers.Count==0||prop.LastLayer!=ApparelLayerDefOf.OnSkin||prop.bodyPartGroups.All(g=>g==BodyPartGroupDefOf.FullHead||g==BodyPartGroupDefOf.UpperHead||g==BodyPartGroupDefOf.Eyes||g.defName is "Mouth" or "Jaw" or "Teeth"))continue;
     inner.Add(article);
    }
    state.Bed=Resolve(inner);state.Bed.Scoped=true;state.Bed.BedOnly=true;
   }
   return state.Bed;
  }
  return state;
 }
 public static object Snapshot(Pawn pawn){
  var s=Get(pawn);
  return new{items=s.Decisions.Select(d=>new{id=s.Worn[d.index].thingIDNumber,def=d.defName,visible=d.hiddenBy==null,hiddenBy=d.hiddenBy is int i?s.Worn[i].def.defName:null,hiddenById=d.hiddenBy is int j?(int?)s.Worn[j].thingIDNumber:null,d.tag,d.reason}).ToArray(),builds=Builds,nativeHiddenRequests=NativeHiddenRequests};
 }
 // Only the isolated review uses a synthetic provider before its real 3D asset exists.
 internal static void ReviewRule(ApparelVisualRules59.Rule rule){rules[rule.defName]=rule;selections=new();}
}


