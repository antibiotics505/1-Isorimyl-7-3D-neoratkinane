using HarmonyLib;
using IsoRim;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

internal static class AssetCompatibility {
 static readonly Dictionary<(int,string,string,string),string> picked=new();
 static readonly HashSet<(string slot,string source,string replacement)> issues=new();
 static readonly HashSet<(string slot,string source,string replacement)> startup=new();
 static readonly Dictionary<(string slot,string id),string> faultDetails=new();
 static readonly Dictionary<(string slot,string id),string> bootFaults=new();
 static bool ingame,printed,dirty;
 internal static string HostVersion {
  get {
   try { return (AccessTools.Property(typeof(Api),"Version")?.GetValue(null)??AccessTools.Field(typeof(Api),"Version")?.GetValue(null))?.ToString(); }
   catch(Exception e){Fault("version asset","IsoRim",e);return null;}
  }
 }
 internal static void Fault(string slot,string id,Exception error){
  id??="?";
  lock(issues){
   var key=(slot,id);string detail=error.GetBaseException().Message;
   if(!ingame)bootFaults.TryAdd(key,detail);
   RecordFault(slot,id,detail);
  }
 }
 static void RecordFault(string slot,string id,string detail){
  if(faultDetails.TryAdd((slot,id),detail))dirty=true;
  Note(slot,id,null);
 }
 static int entered,lastFlush,session;
 internal static int Session=>System.Threading.Volatile.Read(ref session);
 internal static void ObserveCachedFault(string slot,string id,string detail,int observedSession,ref int reportedSession){
  if(System.Threading.Volatile.Read(ref reportedSession)==observedSession)return;
  lock(issues){
   if(!ingame||session!=observedSession||reportedSession==observedSession)return;
   RecordFault(slot,id,detail);
   System.Threading.Volatile.Write(ref reportedSession,observedSession);
  }
 }
 [ThreadStatic] static HashSet<(int,string,string,string)> checking;
 static Task<bool> writer;
 static string announcement;
 static string report;
 internal static void Note(string slot,string source,string replacement){
  lock(issues){
  var key=(slot,source??"?",replacement);
  if(!ingame)startup.Add(key);
  if(issues.Add(key))dirty=true;
  }
 }
 // Ordinal rendezvous hashing is stable across saves, catalog order and process seeds.
 static uint Hash(uint value,string text){unchecked{foreach(char x in text??""){value^=x;value*=16777619;}return (value^255)*16777619;}}
 internal static string Pick(int id,string slot,string source,string filter,IEnumerable<string> options,Func<string,bool> accepts){
  var key=(id,slot,source,filter);int epoch;
  lock(issues){if(picked.TryGetValue(key,out var known))return known;epoch=session;}
  checking??=new();
  if(!checking.Add(key))return null;
  string name=null;
  try{
   uint seed=Hash(Hash(unchecked(2166136261u^(uint)id),slot),source);
   // Catalogs belong to the slot. Only validate best-ranked entries until one works.
   foreach(var candidate in options.Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal)
     .OrderByDescending(x=>Hash(seed,x)).ThenBy(x=>x,StringComparer.Ordinal)){
    try{if(accepts(candidate)){name=candidate;break;}}
    catch(Exception e) when(e is not OutOfMemoryException){Fault(slot+" asset",candidate,e);}
   }
   lock(issues){
    if(epoch!=session)return name;
    if(picked.TryGetValue(key,out var known))return known;
    picked.Add(key,name);Note(slot,source,name);return name;
   }
  }finally{checking.Remove(key);}
 }
 static readonly Dictionary<string,string> packVersions=new(StringComparer.OrdinalIgnoreCase){
  ["peren.isorim17"]=null,["peren.isorimprojectz"]=null,["brrainz.harmony"]="3.0.4.0",
  ["solaris.ratkinracemod"]=null,["erdelf.humanoidalienraces"]=null,["nals.facialanimation"]=null,
  ["fxz.ratkin.facialanimation"]=null,["dtrndg.haranimate"]=null,["dtrndg.rkbodypartanimate"]=null,
  ["oark.ratkinfaction.geneexpand"]=null,["oark.ratkinfaction.oberoniaaurea"]=null
 };
 static readonly Dictionary<string,string> assemblyVersions=new(StringComparer.Ordinal){
  ["NewRatkin"]="1.0.0.0",["AlienRace"]="1.0.0.0",["FacialAnimation"]="1.0.0.0",["IsoRim"]="0.0.0.0",
  ["IsoRimProjectZ"]="0.0.0.0",["HARAnimate"]="1.0.0.0",["RKBodyPartAnimate"]="1.0.0.0",
  ["OberoniaAureaGene"]="1.0.0.0",["OberoniaAurea_Hyacinth"]="1.0.0.0",["OberoniaAureaYH"]="1.0.0.0"
 };
 static void CompareVersions(){
  var version=HostVersion;
  if(version!=null&&version!="82")Note("IsoRim","82",version);
  foreach(var pack in LoadedModManager.RunningModsListForReading){
   string id=pack.PackageIdPlayerFacing;
   if(!packVersions.TryGetValue(id,out var old))continue;
   string now=pack.ModMetaData?.ModVersion?.Trim();
   if(!string.IsNullOrEmpty(now)&&now!=old)Note("version",id+"/"+(old??"∅"),now);
   foreach(var asm in pack.assemblies.loadedAssemblies){
    var name=asm.GetName();
    if(assemblyVersions.TryGetValue(name.Name,out var expected)&&name.Version?.ToString()!=expected)
     Note("version",name.Name+"/"+expected,name.Version?.ToString());
   }
  }
 }
 internal static void Enter(){
  lock(issues){
  ingame=true;printed=false;picked.Clear();issues.Clear();issues.UnionWith(startup);faultDetails.Clear();foreach(var item in bootFaults)faultDetails[item.Key]=item.Value;dirty=true;
  entered=lastFlush=Time.frameCount;
  report=Path.Combine(GenFilePaths.SaveDataFolderPath,"Logs","Ratkin3D-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+".txt");
  System.Threading.Volatile.Write(ref session,unchecked(session+1));writer=null;announcement=null;
  }
  CompareVersions();
 }
 internal static void Flush(){
  if(!ingame)return;
  if(writer!=null){
   if(!writer.IsCompleted)return;
   bool success=writer.Result;writer=null;
   if(!printed){
    string tail=success?"Ratkin3D_Late".Translate(Path.GetFileName(report)):"Ratkin3D_ReportWriteFailed".Translate();
    Log.Message(announcement+" | "+tail);printed=true;
   }
   if(!success){lock(issues){dirty=true;}lastFlush=Time.frameCount+540;}
  }
  if(Time.frameCount-entered<120||Time.frameCount-lastFlush<60)return;
  (string slot,string source,string replacement)[] snapshot;
  Dictionary<(string slot,string id),string> details;
  lock(issues){
   if(!dirty)return;
   snapshot=issues.ToArray();details=new(faultDetails);dirty=false;
  }
  lastFlush=Time.frameCount;
  bool Failure(string slot)=>slot.EndsWith(" asset",StringComparison.Ordinal)||slot is "face mesh" or "face texture" or "weapon draw";
  var entries=snapshot.OrderBy(x=>x.slot,StringComparer.Ordinal).ThenBy(x=>x.source,StringComparer.Ordinal).ThenBy(x=>x.replacement,StringComparer.Ordinal).ToArray();
  var mapped=entries.Where(x=>!Failure(x.slot)).ToArray();
  string Format((string slot,string source,string replacement) x){
   string key=x.slot switch {"weapon"=>"SlotWeapon","apparel"=>"SlotApparel","brow"=>"SlotBrow","iris"=>"SlotIris","lid"=>"SlotLid","mouth"=>"SlotMouth","hair"=>"SlotHair","ears"=>"SlotEars","tail"=>"SlotTail","version" or "IsoRim"=>"SlotVersion","figure" or "mesh" or "weapon draw"=>"SlotLayer",_=>"SlotAsset"};
   return ("Ratkin3D_"+key).Translate()+" "+(x.slot=="IsoRim"?"IsoRim ":"")+x.source+" → "+(x.replacement??"∅");
  }
  var replaced=mapped.Where(x=>x.replacement!=null).Select(x=>(x.slot,x.source)).ToHashSet();
  bool Resolved((string slot,string source,string replacement) entry)=>entry.replacement==null&&replaced.Contains((entry.slot,entry.source));
  mapped=mapped.Where(entry=>!Resolved(entry)).ToArray();
  var count=mapped.Count(x=>x.replacement==null);
  string header="[Ratkin3D] "+"Ratkin3D_Compat".Translate()+" | "+"Ratkin3D_Unmatched".Translate(count);
  announcement=header+(mapped.Length==0?"":" | "+string.Join(", ",mapped.Take(14).Select(Format)));
  // Translation uses the active game language on its main thread. The writer
  // owns its snapshot and path, including when the player loads another game.
  var lines=new[]{header}.Concat(entries.Where(entry=>!Resolved(entry)).Select(x=>details.TryGetValue((x.slot,x.source),out var diagnostic)?Format(x)+" | "+diagnostic:Format(x))).ToArray();
  string path=report;
  writer=Task.Run(()=>{
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    File.WriteAllLines(path+".tmp",lines);File.Move(path+".tmp",path,true);return true;
   }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
  });
 }
}
public sealed class RatkinCompatibilitySession:GameComponent {
 public RatkinCompatibilitySession(Game game){}
 public override void FinalizeInit()=>AssetCompatibility.Enter();
 public override void GameComponentUpdate()=>AssetCompatibility.Flush();
}
