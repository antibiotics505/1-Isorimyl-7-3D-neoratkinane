using System.Text.Json;
namespace RatkinFacePlaybackTest;

public sealed class ModulePart {
 public int meshId; public string name,file,anchor;
 public bool silhouette,hairOutline;
 public int sweatGroup=-1;
 // Resolved once at load time. No per-pawn lookup or file read in draw loop.
 public ModuleEntry Owner {get;internal set;}
}
public sealed class ModuleEntry {
 public string id,slot,rig,status,sourceHairDef;
 public bool defaultVisible;
 public string[] requires;
 public ModulePart[] parts;
}
public sealed class ModuleMaterial { public int id; public string name,role; }
public sealed class ModuleCatalog {
 public int version; public string rig,sourceSHA,coordinateSpace,framesFile; public float gameScale;
 public string headFitRevision,headMeshSHA256;
 public ModuleEntry[] modules; public ModuleMaterial[] materials;
 public ModulePart[] Parts {get;private set;}
 public string[] Roles {get;private set;}
 public static ModuleCatalog Load(string directory,Manifest manifest){
  var c=JsonSerializer.Deserialize<ModuleCatalog>(File.ReadAllText(Path.Combine(directory,"modules.json")),new JsonSerializerOptions{IncludeFields=true});
  if(c==null||c.version!=1||c.sourceSHA!=manifest.source_sha256||c.coordinateSpace!="legacy-assembled-feet-origin"||Math.Abs(c.gameScale-manifest.scale)>1e-6)
   throw new InvalidDataException("Module catalog does not match the loaded rig/cache");
  c.Parts=new ModulePart[manifest.meshes.Length];c.Roles=new string[manifest.materials.Length];
  var ids=new HashSet<string>();var slots=new HashSet<string>();
  foreach(var m in c.modules){
   if(!ids.Add(m.id)||!slots.Add(m.slot)||m.rig!=c.rig||m.parts.Length==0)throw new InvalidDataException("Duplicate/incompatible module "+m.id);
   foreach(var p in m.parts){
    if(p.meshId<0||p.meshId>=c.Parts.Length||c.Parts[p.meshId]!=null)throw new InvalidDataException("Duplicate/invalid part "+p.meshId);
    var expected=manifest.meshes[p.meshId];
    if(expected.id!=p.meshId||expected.name!=p.name||expected.anchor!=p.anchor)throw new InvalidDataException("Module part identity mismatch: "+p.name);
    // Catalog paths are package-local, not arbitrary external asset paths.
    if(string.IsNullOrEmpty(p.file)||Path.GetFileName(p.file)!=p.file||PlaybackMeshRecovery.For(p)==null&&!File.Exists(Path.Combine(directory,p.file)))throw new InvalidDataException("Invalid module file "+p.file);
    p.Owner=m;c.Parts[p.meshId]=p;
   }
  }
  foreach(var m in c.modules)foreach(string dependency in m.requires)if(!ids.Contains(dependency)||dependency==m.id)throw new InvalidDataException("Missing/self module dependency "+dependency);
  if(c.Parts.Any(p=>p==null))throw new InvalidDataException("Unregistered playback mesh");
  if(c.headFitRevision!=null){
   var head=c.Parts[11];string hash=PlaybackMeshRecovery.For(head)?.Sha256;
   if(hash==null){using var stream=File.OpenRead(Path.Combine(directory,head.file));hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));}
   if(!string.Equals(hash,c.headMeshSHA256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Head fit geometry does not match its position revision");
  }
  c.framesFile??="frames.zip";
  if(Path.GetFileName(c.framesFile)!=c.framesFile||!File.Exists(Path.Combine(directory,c.framesFile)))throw new InvalidDataException("Invalid frame cache file");
  foreach(var m in c.materials){
   if(m.id<0||m.id>=c.Roles.Length||c.Roles[m.id]!=null||manifest.materials[m.id].name!=m.name||!new[]{"fixed","skinBody","skinFace","brow","hair"}.Contains(m.role))throw new InvalidDataException("Invalid material binding "+m.name);
   c.Roles[m.id]=m.role;
  }
  if(c.Roles.Any(r=>r==null))throw new InvalidDataException("Unregistered material");
  return c;
 }
}
