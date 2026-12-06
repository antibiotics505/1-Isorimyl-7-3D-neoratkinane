using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 // Legacy pairing rules were selection inputs. Only portable, hash-pinned
 // geometry and its material/pose metadata belong in the current catalog.
 internal static void ImportLegacyFitBases(JsonElement row,Definition definition,Action<string,string> report){
  bool hasSingle=row.TryGetProperty("layerFit",out var single);
  bool hasMany=row.TryGetProperty("layerFits",out var many);
  if(!hasSingle&&!hasMany)return;

  var bases=new List<FitBasisDefinition>(definition.fitBases??Array.Empty<FitBasisDefinition>());
  var ids=new HashSet<string>(bases.Where(basis=>basis!=null).Select(basis=>basis.id),StringComparer.Ordinal);
  if(hasMany&&many.ValueKind!=JsonValueKind.Null){
   if(many.ValueKind!=JsonValueKind.Array)report("layerFits","Expected an array. Move each verified author mesh to fitBases.");
   else{
    int index=0;
    foreach(var value in many.EnumerateArray())Import(value,$"layerFits[{index++}]");
   }
  }
  if(hasSingle&&single.ValueKind!=JsonValueKind.Null)Import(single,"layerFit");
  definition.fitBases=bases.ToArray();

  void Import(JsonElement value,string location){
   if(value.ValueKind!=JsonValueKind.Object){
    report(location,"Expected an object for this legacy basis. Move the author mesh to a verified fitBases entry.");
    return;
   }
   if(value.TryGetProperty("id",out var oldId)&&oldId.ValueKind==JsonValueKind.String)
    location+="/"+oldId.GetString();
   const string guidance="Review the mesh as an unrestricted starting shape before declaring a verified fitBases entry.";
   if(definition.anchor!="body"||!string.IsNullOrWhiteSpace(definition.equipmentMount)){
    report(location,"This legacy mesh uses a head or mounted slot with no portable fitBases mapping. Keep the authored base or supply a native asset for that slot.");
    return;
   }
   if(value.TryGetProperty("wearer",out var wearer)&&wearer.ValueKind!=JsonValueKind.Null||
      value.TryGetProperty("autoFitOnly",out var automatic)&&automatic.ValueKind is not (JsonValueKind.False or JsonValueKind.Null)){
    report(location,"Wearer-specific geometry or a mandatory automatic-fit source needs author review. "+guidance);
    return;
   }

   FitBasisDefinition basis;
   try{basis=value.Deserialize<FitBasisDefinition>();}
   catch(JsonException){
    report(location,"Invalid mesh or material metadata. "+guidance);
    return;
   }
   if(basis?.fits==null||basis.sourceHashes==null){
    report(location,"No shape meshes or verification hashes. "+guidance);
    return;
   }
   var fits=new Dictionary<string,string>(StringComparer.Ordinal);
   var poses=new Dictionary<string,string>(StringComparer.Ordinal);
   var hashes=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(var (shape,file) in basis.fits.OrderBy(pair=>pair.Key,StringComparer.Ordinal)){
    if(string.IsNullOrWhiteSpace(shape)||!Check(file,out var hash)){
     report(location+"/"+shape,"Missing SHA-256 or invalid standing asset path. Restore the declared asset and its hash.");
     continue;
    }
    fits.Add(shape,file);hashes[file]=hash;
    if(basis.downedFits==null||!basis.downedFits.TryGetValue(shape,out var posed))continue;
    if(!Check(posed,out var poseHash)){
     report(location+"/"+shape+"/downedFits","Missing SHA-256 or invalid downed asset path. The verified standing mesh remains available.");
     continue;
    }
    poses.Add(shape,posed);hashes[posed]=poseHash;
   }
   if(fits.Count==0){
    report(location,"No verified-shape entries could be migrated. "+guidance);
    return;
   }
   // Derive identity from the reusable data, independent of old IDs, priorities
   // and item-name predicates. Duplicated old pairing rows become one basis.
   basis.fits=fits;basis.downedFits=poses.Count==0?null:poses;basis.sourceHashes=hashes;
   basis.id=null;
   var payload=JsonSerializer.SerializeToUtf8Bytes(basis);
   basis.id="legacy-mesh-"+Convert.ToHexString(SHA256.HashData(payload))[..24].ToLowerInvariant();
   basis.ImportedLegacy=true;
   if(ids.Add(basis.id))bases.Add(basis);
   report(location,$"Imported as {basis.id}. Remove obsolete outfit selectors and support-reference hashes when saving as fitBases.");

   bool Check(string path,out string hash){
    hash=null;
    if(string.IsNullOrWhiteSpace(path)||Path.IsPathRooted(path)||path.Contains(':')||
       path.Replace('\\','/').Split('/').Any(segment=>segment is "" or "." or ".."))return false;
    return basis.sourceHashes.TryGetValue(path,out hash)&&hash?.Length==64&&hash.All(Uri.IsHexDigit);
   }
  }
 }
}
