using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Optional material slots in the mesh's submesh order. Existing single-surface
// garments keep their previous selection, variant texture and rendering path.
static class GarmentSurface59 {
 public static Material OpaqueReview;
 public sealed class ContactDefinition {
  public string texture{get;set;}
  public string shader{get;set;}
 }
 public sealed class Definition {public Dictionary<string,ContactDefinition> contactByMesh{get;set;} public string material{get;set;} public string texture{get;set;} public string control{get;set;} public bool outline{get;set;}=true;public float opacity{get;set;}=1;public float selfLight{get;set;}public float metalEnvironmentLift{get;set;}}
 sealed record ContactBinding(Texture2D Field,ShaderDef Shader);
 static readonly Dictionary<(Part,int),ContactBinding> contactFields=new();
 static readonly Dictionary<(Material,ContactBinding),Material> contactMaterials=new();
 internal static void RegisterBaseContacts(string root,Dictionary<string,string> files,Dictionary<string,Part> parts,Definition[] slots){
  if(slots==null||!slots.Any(slot=>slot.contactByMesh?.Count>0))return;
  foreach(var fitted in parts){
   if(!files.TryGetValue(fitted.Key,out var file))continue;
   using var stream=File.OpenRead(Path.Combine(root,file));
   var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
   for(int slot=0;slot<slots.Length;slot++){
    var entry=slots[slot];
    if(entry.material!="rough-cloth"||entry.contactByMesh==null||!entry.contactByMesh.TryGetValue(hash,out var spec))continue;
    if(spec==null||string.IsNullOrWhiteSpace(spec.texture)||string.IsNullOrWhiteSpace(spec.shader)){
     AssetCompatibility.Note("apparel contact field",fitted.Value.mesh.name,null);
     continue;
    }
    var texture=ContentFinder<Texture2D>.Get(spec.texture,false);
    var shader=DefDatabase<ShaderDef>.GetNamedSilentFail(spec.shader);
    if(texture==null||texture.width!=256||texture.height!=256||shader==null){
     AssetCompatibility.Note("apparel contact field",fitted.Value.mesh.name,null);
     continue;
    }
    texture.filterMode=FilterMode.Bilinear;
    contactFields[(fitted.Value,slot)]=new ContactBinding(texture,shader);
   }
  }
 }
 internal static Material ContactFor(Part part,int slot,Material source){
  var selected=ContactBindingFor(part,slot,source);
  if(!ReferenceEquals(selected,source))BreastMotion54.ApplyMotionLighting(selected);
  return selected;
 }
 internal static Material ContactBindingFor(Part part,int slot,Material source){
  if(contactFields.Count==0||!contactFields.TryGetValue((part,slot),out var field)||source.shader.name!="RatkinBodyMotion54")return source;
  if(!contactMaterials.TryGetValue((source,field),out var alternate)){
   alternate=new Material(field.Shader.Shader){name=source.name+" fitted accessory contact"};
   alternate.CopyPropertiesFromMaterial(source);
   alternate.SetTexture("_HeadwearContactField",field.Field);
   contactMaterials.Add((source,field),alternate);
  }
  return alternate;
 }
 public static Material[] Load(Definition[] definitions,int[] submeshCounts){
  if(definitions==null)return null;
  if(submeshCounts.Any(n=>n!=definitions.Length)){Log.Warning("[Clothing59] Material slot count mismatch");return null;}
  OpaqueReview??=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackSolid").Shader){color=Color.magenta};OpaqueReview.SetFloat("_Unlit",1);
  var result=new Material[definitions.Length];
  for(int i=0;i<definitions.Length;i++){
   var d=definitions[i];
   if(d.material is not ("cloth" or "ribbon-cloth" or "winter-cloth" or "rough-cloth" or "metal" or "nylon-cloth" or "woven-nylon" or "grain-leather" or "liquid")){Log.Warning("[Clothing59] Unknown slot material "+d.material);return null;}
   if(!(d.selfLight>=0&&d.selfLight<=1)){Log.Warning("[Clothing59] Invalid self-light fraction");return null;}
   if(!(d.metalEnvironmentLift>=0&&d.metalEnvironmentLift<=1)||d.metalEnvironmentLift!=0&&(d.material!="metal"||d.control==null)){Log.Warning("[Clothing59] Invalid metal environment lift");return null;}
   if(!(d.opacity>0&&d.opacity<=1)||(d.opacity<1&&d.material is not ("metal" or "liquid"))){Log.Warning("[Clothing59] Invalid slot opacity");return null;}
   if(d.material is ("rough-cloth" or "woven-nylon" or "grain-leather" or "liquid") && d.control==null){Log.Warning("[Clothing59] Missing required clothing material control");return null;}
   var texture=ContentFinder<Texture2D>.Get(d.texture,false);var control=d.control==null?null:ContentFinder<Texture2D>.Get(d.control,false);
   if(texture==null||d.control!=null&&control==null)return null;
   var m=new Material(DefDatabase<ShaderDef>.GetNamed(d.material is ("nylon-cloth" or "woven-nylon" or "liquid")||d.opacity<1?"RatkinPlaybackAlpha":"RatkinPlaybackSolid").Shader){name="Clothing59 "+d.material,mainTexture=texture};
   m.SetFloat("_HasTexture",1);m.SetFloat("_Opacity",d.opacity);m.SetFloat("_Unlit",d.selfLight);m.SetFloat("_MetalEnvironmentLift59",d.metalEnvironmentLift);m.SetVector("_UvST",new Vector4(0,0,1,1));
   m.SetFloat("_RecolorKind",d.material switch{"metal"=>control==null?6:6.1f,"ribbon-cloth"=>4.3f,"winter-cloth"=>4.25f,"rough-cloth"=>4.35f,"nylon-cloth"=>4.4f,"woven-nylon"=>4.48f,"grain-leather"=>4.12f,"liquid"=>4.16f,_=>4});
   if(control!=null)m.SetTexture("_ArtControl",control);result[i]=m;
  }
  return result;
 }
}
