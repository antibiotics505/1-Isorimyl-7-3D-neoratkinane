using System.Security.Cryptography;
using System.Text.Json;
using IsoRim;
using UnityEngine;
using Verse;
using N=System.Numerics.Vector3;
namespace RatkinFacePlaybackTest;

// Cached head/hair and visible-outfit contact fit; no per-frame cloth solver.
// Bare source meshes remain immutable; removing/hiding the hat selects them.
static partial class HeadwearRuntime59 {
 sealed class Drape {public string meshSHA256{get;set;}public float capHeight{get;set;}public float[][] positions{get;set;}public int[] edges{get;set;}public int[] triangles{get;set;}public int[] renderMap{get;set;}}
 sealed class Asset {public string RuleDigest;public HeadwearFit59 Fit;public Drape Drape;public N[] Rest;public Vector3? PinOffset;public Dictionary<string,Matrix4x4[]> Ears=new();}
 static readonly Dictionary<string,Asset> assets=new();
 static readonly Dictionary<(Asset,Mesh),Mesh> hairs=new();
 static readonly Dictionary<Mesh,float[]> bandOffsets=new();
 static readonly Dictionary<(Asset,Mesh,Part),Part> hats=new();
 static readonly Dictionary<(Asset,Part),Part> pins=new();
 sealed record Wearing(Part Standing,Part Downed,bool Pass);
 static readonly Dictionary<string,Wearing> outfits=new();
 internal static string FinalRule(string def)=>assets.GetValueOrDefault(def)?.RuleDigest??"";
 public static bool Has(string def)=>assets.ContainsKey(def);
 internal static bool NeedsHairForFinal(string def)=>assets.TryGetValue(def,out var asset)&&!asset.Fit.rigidHelmet&&!asset.PinOffset.HasValue;
 internal static bool HasBodyDrape(string def,string shape)=>
  assets.TryGetValue(def,out var asset)&&asset.Drape!=null&&!asset.Fit.rigidHelmet&&AutomaticClothingFit59.Has(def,shape);
 static Pawn activePawn;static Asset active;static Part activeShell, activeHead; static ulong activeShellSlots;
 public static int HairBuilds,GarmentBuilds;
 static readonly Dictionary<(Asset,Material,string),Material> hairContactMaterials=new();
 static bool ValidContactBounds(float[] lo,float[] hi){
  return lo?.Length==3&&hi?.Length==3&&Enumerable.Range(0,3).All(i=>float.IsFinite(lo[i])&&float.IsFinite(hi[i])&&hi[i]>lo[i]);
 }
 internal static Material HairContactMaterial(Pawn pawn,Material source){
  var asset=active;
  if(activePawn!=pawn||asset==null)return source;
  var fit=asset.Fit;
  var texturePath=fit.hairContactField;
  var lo=fit.hairContactMin;
  var hi=fit.hairContactMax;
  string variantKey=null;
  var hair=pawn.story?.hairDef?.defName;
  if(hair!=null&&fit.hairContactByStyle!=null&&fit.hairContactByStyle.TryGetValue(hair,out var variant)&&
     StringComparer.OrdinalIgnoreCase.Equals(variant.meshSha256,HairAssetCatalog.MeshHash(hair))){
   texturePath=variant.texture;
   lo=variant.min;
   hi=variant.max;
   variantKey=hair;
  }
  if(texturePath==null)return source;
  var cacheKey=(asset,source,variantKey);
  if(hairContactMaterials.TryGetValue(cacheKey,out var cached))return cached;
  var texture=ContentFinder<Texture2D>.Get(texturePath,false);
  var def=DefDatabase<ShaderDef>.GetNamedSilentFail("RatkinHeadwearContactHair");
  if(texture==null||texture.width!=256||texture.height!=256||def==null){
   hairContactMaterials.Add(cacheKey,source);
   return source;
  }
  var alternate=new Material(def.Shader){name=source.name+" headwear contact"};
  alternate.CopyPropertiesFromMaterial(source);
  texture.filterMode=FilterMode.Bilinear;
  alternate.SetTexture("_HeadwearContactField",texture);
  alternate.SetVector("_HeadwearContactMin",new Vector4(lo[0],lo[1],lo[2],0));
  alternate.SetVector("_HeadwearContactMax",new Vector4(hi[0],hi[1],hi[2],0));
  hairContactMaterials.Add(cacheKey,alternate);
  return alternate;
 }
 public static void Register(string root,string def,string file){
  if(file==null){assets.Remove(def);return;}
  var fit=JsonSerializer.Deserialize<HeadwearFit59>(File.ReadAllText(Path.Combine(root,file)));
  if(fit.defName!=def||fit.heightCount<2||fit.angleCount<3||fit.low>=fit.high||fit.radii?.Length!=fit.heightCount*fit.angleCount||fit.coverage?.Length!=fit.radii.Length||fit.earPoses==null||!float.IsFinite(fit.crownRadius)||fit.crownRadius<0)throw new Exception("Invalid headwear profile "+def);
  if(fit.hairRim!=null&&(!fit.rigidHelmet||fit.hairRim.Length<2||fit.hairRim.Any(v=>v.Length!=2||!float.IsFinite(v[0])||!float.IsFinite(v[1])||v[1]<=0)))throw new Exception("Invalid helmet hair opening "+def);
  if(fit.hairContactField!=null&&!ValidContactBounds(fit.hairContactMin,fit.hairContactMax))
   throw new InvalidDataException("Invalid headwear contact bounds "+def);
  if(fit.hairContactByStyle!=null&&fit.hairContactByStyle.Any(pair=>
     string.IsNullOrWhiteSpace(pair.Key)||pair.Value==null||string.IsNullOrWhiteSpace(pair.Value.texture)||
     pair.Value.meshSha256?.Length!=64||!ValidContactBounds(pair.Value.min,pair.Value.max)))
   throw new InvalidDataException("Invalid fitted headwear contact field "+def);
  string sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,fit.meshFile))));
  var drape=fit.drapeFile==null?null:JsonSerializer.Deserialize<Drape>(File.ReadAllText(Path.Combine(root,fit.drapeFile)));
  if(!sha.Equals(fit.meshSHA256,StringComparison.OrdinalIgnoreCase)||drape!=null&&(!sha.Equals(drape.meshSHA256,StringComparison.OrdinalIgnoreCase)||drape.positions.Any(v=>v.Length!=3||v.Any(x=>!float.IsFinite(x)))||drape.renderMap.Any(i=>i<0||i>=drape.positions.Length)||drape.triangles.Length%3!=0||drape.edges.Length%2!=0))throw new Exception("Stale headwear mesh/drape "+def);
  var a=new Asset{RuleDigest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {fit,drape}))),Fit=fit,Drape=drape,Rest=drape?.positions.Select(v=>new N(v[0],v[1],v[2])).ToArray()};
  if(fit.scalpPin!=null){
   if(fit.adaptBand||fit.rigidHelmet||fit.hairRim!=null||fit.crownRadius>0||
      fit.maxHiddenMove!=0||drape!=null||fit.earPoses.Count!=0)
    throw new InvalidDataException("A scalp pin cannot also use hair, ear or clothing fit: "+def);
   var offset=fit.scalpPin.Translation();
   a.PinOffset=new Vector3(offset.X,offset.Y,offset.Z);
  }
  foreach(var pair in fit.earPoses){
   if(pair.Value.Length!=2||pair.Value.Any(m=>m.Length!=16||m.Any(v=>!float.IsFinite(v))))throw new Exception("Invalid headwear ear pose "+def);
   var poses=new Matrix4x4[2];for(int s=0;s<2;s++)for(int i=0;i<16;i++)poses[s][i/4,i%4]=pair.Value[s][i];a.Ears.Add(pair.Key,poses);
  }
  assets[def]=a;
 }
 public static bool SupportsItem(Pawn p,RimWorld.Apparel item)=>SupportsStyle(p,item.def.defName);
 public static bool SupportsStyle(Pawn p,string def)=>!assets.TryGetValue(def,out var a)||
  ((a.Fit.rigidHelmet&&a.Fit.hairRim==null)||HairAssetCatalog.Selected(p)!=null)&&EarAssetCatalog.Requested&&(a.Ears.Count==0||a.Ears.ContainsKey(EarSourceVisibility.ExpectedVariant(p)));
 public static bool Supported(Pawn p,List<RimWorld.Apparel> worn)=>worn.All(a=>SupportsItem(p,a));
 internal static bool CanSelectShell(ThingDef def)=>def.apparel.layers.Contains(RimWorld.ApparelLayerDefOf.Overhead)||
  def.apparel.bodyPartGroups.Any(group=>group==RimWorld.BodyPartGroupDefOf.UpperHead||group==RimWorld.BodyPartGroupDefOf.FullHead);
 internal static bool LegacyRigid(string def)=>assets.TryGetValue(def,out var a)&&a.Fit.rigidHelmet;
 // Classification for all live heads/hair, including a visible non-bald wearer. The role of the
 // selected shell in HeadSurface/Hair is independent of its part being in a complete garment record.
 internal static bool MayNeedHairDrawFit(string def,Part shell){
  assets.TryGetValue(def,out var profile);
  if(shell!=null)return profile?.Fit.rigidHelmet!=true||profile.Fit.hairRim!=null;
  return profile!=null&&!profile.Fit.rigidHelmet&&!profile.PinOffset.HasValue&&profile.Fit.crownRadius<=0;
 }
 public static void Begin(FigureFrame f){
  activePawn=f.Pawn;activeSoftHair=null;active=null;activeShell=null;activeHead=null;activeShellSlots=0;activePlacement=Matrix4x4.identity;
  if(f.HeadHidden){FinalShellHair59.RetireDrawRead(f.Pawn);return;}
  foreach(var item in Clothing59.RenderedApparel(f.Pawn)
   .Where(item=>CanSelectShell(item.def))
   .OrderByDescending(item=>item.def.apparel.layers.Max(layer=>layer.drawOrder)).ThenBy(item=>item.thingIDNumber)){
   assets.TryGetValue(Clothing59.RenderedStyle(f.Pawn,item),out var profile);
   var shell=Clothing59.WornHeadwearPart(f.Pawn,item,profile?.Fit.rigidHelmet==true,out ulong slots);
   if(!f.HeadgearShown&&(shell?.anchor!="body"||!f.BodyShown||!BedRest.BodyUnderCover(f)))continue;
   if(shell==null&&profile==null)continue;
   // A shell and its settings come from one equipped item. Face accessories
   // cannot supply a shell merely because their frames use opaque metal.
   activeSoftHair=Clothing59.SoftHairFor(f.Pawn,item);active=profile;activeShell=shell;activeShellSlots=slots;
   break;
  }
  FinalShellHair59.RetireDrawRead(f.Pawn,KeepHair?activeShell:null);
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,Dictionary<(Part Head,ulong Slots),Matrix4x4>> placements=new();
 static Matrix4x4 activePlacement=Matrix4x4.identity;
 internal static Matrix4x4 PlacementMatrix(RigidHeadwearPlacement59.Fit fit)=>
  Matrix4x4.Translate(new Vector3(fit.Offset.X,fit.Offset.Y,fit.Offset.Z))*Matrix4x4.Scale(new Vector3(fit.Scale,fit.Scale,fit.Scale));
 internal static void InstallFinalPlacement(Part shell,ulong mask,Part head,RigidHeadwearPlacement59.Fit fit)=>
  placements.GetOrCreateValue(shell).TryAdd((head,mask),PlacementMatrix(fit));
 internal static void HeadSurface(Pawn pawn,Part head){
  if(activePawn!=pawn)return;
  FinalShellHair59.ObserveHead(pawn,head);
  if(activeShell==null)return;
  activeHead=head;
  if(activeShell.anchor!="head")return;
  var variants=placements.GetOrCreateValue(activeShell);
  var key=(head,activeShellSlots);
  if(!variants.TryGetValue(key,out activePlacement)){
   var fit=RigidHeadwearPlacement59.Resolve(HeadPoints(activeShell),ShellFaces(activeShell,activeShellSlots),
    HeadPoints(head),head.Topology.SelectMany(indices=>indices).ToArray());
   activePlacement=PlacementMatrix(fit);
   variants.Add(key,activePlacement);
  }
 }
 internal static Matrix4x4 Placement(Pawn pawn,Part part)=>activePawn==pawn&&
   ReferenceEquals(part,activeShell)?activePlacement:Matrix4x4.identity;
 static N[] HeadPoints(Part part)=>part.basis.Select(v=>new N(v.x,v.y,v.z)).ToArray();
 static int[] ShellFaces(Part part,ulong slots)=>part.Topology.Where((_,i)=>(slots&(1UL<<i))!=0).SelectMany(t=>t).ToArray();
 public static bool KeepHair=>active?.Fit.rigidHelmet==true?active.Fit.hairRim!=null:active!=null||activeShell!=null;
 public static bool CoversSlot(string slot)=>active?.Fit.rigidHelmet==true&&((slot=="hair"&&!KeepHair)||active.Fit.opaqueFace&&(slot is "head" or "sclera" or "lids" or "iris" or "brows" or "mouth" or "effects"));
 public static Matrix4x4 EarPose(Pawn pawn,int side,Matrix4x4 original,string variant=null)=>activePawn==pawn&&active!=null&&(variant??EarSourceVisibility.Variant(pawn)) is {} style&&active.Ears.TryGetValue(style,out var poses)?poses[side]:original;
 internal static float HairPinHeight(Pawn pawn){
  if(activePawn!=pawn||!KeepHair||active==null||active.PinOffset.HasValue)return float.PositiveInfinity;
  if(active.Drape!=null)return active.Drape.capHeight-.018f;
  var fit=active.Fit;
  if(fit.hairRim!=null)return fit.hairRim.Min(row=>row[0])*.46f-.013f;
  if(fit.adaptBand)return fit.bandHeight*.46f-.025f;
  return float.PositiveInfinity;
 }
 static Mesh FitHair(Asset a,Mesh source,bool cache=true){
  if(a.PinOffset.HasValue||a.Fit.crownRadius>0)return source;
  if(cache&&hairs.TryGetValue((a,source),out var previous))return previous;
  var vertices=source.vertices;
  var buried=a.Fit.hairRim==null?null:new bool[vertices.Length];
  var points=a.Fit.adaptBand?vertices.Select(v=>new N(v.x,v.y,v.z)).ToArray():null;
  var core=points==null?null:a.Fit.BandCore(points,source.GetIndices(0));var bandIds=core?.ToHashSet();
  var offsets=core==null?null:a.Fit.BandOffsets(points,core);
  for(int i=0;i<vertices.Length;i++){if(bandIds!=null&&!bandIds.Contains(i))continue;var v=vertices[i];var p=new N(v.x,v.y,v.z);var q=buried==null?a.Fit.Fit(p,offsets):a.Fit.HelmetHair(p,out buried[i]);vertices[i]=new(q.X,q.Y,q.Z);}
  var mesh=new Mesh{name=source.name+" wearing "+a.Fit.defName,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  mesh.vertices=vertices;mesh.normals=source.normals;mesh.uv=source.uv;mesh.tangents=source.tangents;mesh.subMeshCount=source.subMeshCount;
  var indices=new List<int>();for(int i=0;i<source.subMeshCount;i++){source.GetTriangles(indices,i);
   if(buried!=null){int write=0;for(int k=0;k<indices.Count;k+=3){int x=indices[k],y=indices[k+1],z=indices[k+2];if(buried[x]&&buried[y]&&buried[z])continue;indices[write++]=x;indices[write++]=y;indices[write++]=z;}indices.RemoveRange(write,indices.Count-write);}
   mesh.SetTriangles(indices.ToArray(),i);}
  mesh.RecalculateBounds();if(offsets!=null)bandOffsets.Add(mesh,offsets);if(cache)hairs.Add((a,source),mesh);HairBuilds++;return mesh;
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Part,Dictionary<(Mesh,Matrix4x4,Part,ulong),Mesh>> shellHair=new();

 public static Mesh Hair(Pawn pawn,Mesh source){
  if(activePawn!=pawn)return source;
  var shell=activeShell;var head=activeHead;
  if(!KeepHair||shell==null||head==null){
   FinalShellHair59.RetireDrawRead(pawn);
   if(KeepHair&&shell==null&&active?.Fit.rigidHelmet!=true)
    return activeSoftHair?.ForSource(source)??(active==null?source:FitHair(active,source));
   return source;
  }
  var binding=EarAssetCatalog.Requested?EarAssetCatalog.HairMatrix(pawn,Matrix4x4.identity):Matrix4x4.identity;
  var slotsOfShell=activeShellSlots;var key=(source,binding,head,slotsOfShell);
  var variants=shellHair.GetOrCreateValue(shell);
  if(variants.TryGetValue(key,out var cached)){FinalShellHair59.RetireDrawRead(pawn);return cached;}
  var read=FinalShellHair59.ReadForDraw(pawn,shell,slotsOfShell,source,head,binding,activePlacement,
   out var saved,out var original,out var address,out var route);
  if(read==FinalShellHair59.DrawRead.Pending)return source;
  if(read==FinalShellHair59.DrawRead.Ready){
   Mesh installed=null;
   try{installed=saved.Install(source,original);}
   catch(Exception error) when(error is not OutOfMemoryException){} // Install destroys its partial mesh. Use the live fit below.
   if(installed!=null){
    if(!ReferenceEquals(installed,source))HairBuilds++;
    FinalShellHair59.Mark(pawn,route,address,slotsOfShell,shell,head,source,installed);
    return variants[key]=installed;
   }
  }
  var mounted=shell.basis.Select(activePlacement.MultiplyPoint3x4).ToArray();
  var slots=Enumerable.Range(0,source.subMeshCount).Select(source.GetIndices).ToArray();
  Vector3[] Project(Vector3[] committed,int[] triangles){
   var cover=new Part(shell,mounted,shell.normals,shell.mesh.name+"_SolidContact",shell.mesh.uv,shell.mesh.uv2,
    shell.Topology.Select((slot,i)=>(slotsOfShell&(1UL<<i))!=0?slot:Array.Empty<int>()).ToArray());
   try{return CapeCollarCoverage59.ResolveProjectedCoverContacts(committed,triangles,cover,head);}
   finally{UnityEngine.Object.Destroy(cover.mesh);}
  }
  var fit=ShellHairGeometry59.Solve(mounted,ShellFaces(shell,slotsOfShell),head.basis,head.Topology.SelectMany(t=>t).ToArray(),
   source.vertices,slots,binding,Project);
  var mesh=fit.Install(source);if(!ReferenceEquals(mesh,source))HairBuilds++;
  FinalShellHair59.Mark(pawn,"native-solve",address,slotsOfShell,shell,head,source,mesh);
  return variants[key]=mesh;
 }
 static Part FitHat(Asset a,Mesh hair,Part source,bool cache=true){
   if(cache&&hats.TryGetValue((a,hair,source),out var old))return old;
   if(a.Fit.crownRadius>0){
    float lift=a.Fit.CrownLift(hair.vertices.Select(v=>new N(v.x,v.y,v.z)).ToArray());
    var vertices=source.basis.Select(v=>v+new Vector3(0,lift,0)).ToArray();
    var part=new Part(source,vertices,source.normals,source.mesh.name+"_"+hair.name+"_Crown");
    if(cache)hats.Add((a,hair,source),part);GarmentBuilds++;return part;
   }
   if(a.Fit.adaptBand){
    var vertices=source.basis.Select(v=>a.Fit.BandPoint(new N(v.x,v.y,v.z),bandOffsets[hair])).Select(v=>new Vector3(v.X,v.Y,v.Z)).ToArray();
    // Part reverses FPL1 winding for rendering; restore outward normals after fitting.
    // Numerics normalization retains the small bow faces that Mesh.RecalculateNormals zeros.
    var summed=new N[vertices.Length];
    for(int slot=0;slot<source.mesh.subMeshCount;slot++){
     var triangles=source.mesh.GetIndices(slot);
     for(int i=0;i<triangles.Length;i+=3){
      int x=triangles[i],y=triangles[i+1],z=triangles[i+2];var va=vertices[x];var vb=vertices[y];var vc=vertices[z];
      var n=N.Cross(new N(vc.x-va.x,vc.y-va.y,vc.z-va.z),new N(vb.x-va.x,vb.y-va.y,vb.z-va.z));
      summed[x]+=n;summed[y]+=n;summed[z]+=n;
     }
    }
    var bandNormals=(Vector3[])source.normals.Clone();
    for(int i=0;i<bandNormals.Length;i++)if(summed[i].LengthSquared()>1e-20f){var n=N.Normalize(summed[i]);bandNormals[i]=new(n.X,n.Y,n.Z);}
    var part=new Part(source,vertices,bandNormals,source.mesh.name+"_"+hair.name+"_Band");if(cache)hats.Add((a,hair,source),part);GarmentBuilds++;return part;
   }
   if(a.Drape==null)return source;
   var hairIndices=Enumerable.Range(0,hair.subMeshCount).Select(i=>hair.GetIndices(i)).ToArray();
   var points=hair.vertices.Select(v=>new N(v.x,v.y,v.z)).ToArray();
   var fitted=HeadwearDrape59.Fit(a.Rest,a.Drape.edges,new HeadwearDepth59(points,hairIndices.SelectMany(t=>t).ToArray()),a.Drape.capHeight);
   var concealed=HeadwearDrape59.FitHiddenRearHair(points,new HeadwearDepth59(fitted,a.Drape.triangles),a.Drape.capHeight);
   if(a.Fit.defName=="RK_SistersVeil"&&hair.name=="RK_twin2 wearing RK_SistersVeil")VeilCurlPlacement59.Apply(concealed);
   hair.vertices=concealed.Select(v=>new Vector3(v.X,v.Y,v.Z)).ToArray();
   hair.subMeshCount=hairIndices.Length;for(int i=0;i<hairIndices.Length;i++)hair.SetTriangles(hairIndices[i],i);
   hair.RecalculateBounds();
   var normals=new N[fitted.Length];var t=a.Drape.triangles;for(int i=0;i<t.Length;i+=3){var n=N.Cross(fitted[t[i+1]]-fitted[t[i]],fitted[t[i+2]]-fitted[t[i]]);normals[t[i]]+=n;normals[t[i+1]]+=n;normals[t[i+2]]+=n;}
   var output=new Vector3[source.basis.Length];var outputNormals=(Vector3[])source.normals.Clone();
   for(int i=0;i<output.Length;i++){int node=a.Drape.renderMap[i];var q=fitted[node];output[i]=new(q.X,q.Y,q.Z);if(a.Rest[node].Y<a.Drape.capHeight&&normals[node].LengthSquared()>1e-12f){var n=N.Normalize(normals[node]);outputNormals[i]=new(n.X,n.Y,n.Z);}}
   var result=new Part(source,output,outputNormals,source.mesh.name+"_"+hair.name+"_HairDrape");if(cache)hats.Add((a,hair,source),result);GarmentBuilds++;return result;
 }
 public static bool TryFit(Pawn pawn,string def,Part source,Part body,Part[] visible,out Part standing,out Part downed){
  standing=source;downed=null;if(!assets.TryGetValue(def,out var a)||a.Fit.rigidHelmet)return true;
  if(a.PinOffset is Vector3 offset){
   if(!pins.TryGetValue((a,source),out standing)){
    standing=new Part(source,source.basis.Select(v=>v+offset).ToArray(),source.normals,source.mesh.name+"_ScalpPin");
    pins.Add((a,source),standing);GarmentBuilds++;
   }
   return true;
  }
  var style=SelectedFinalHair(pawn);
  return TryFitForFinal(style,BodyProfile53.Read(pawn).Shape,def,source,body,visible,out standing,out downed,out _);
 }
 internal static bool TryFitForFinal(FinalHairStyle59 style,string shape,string def,Part source,Part body,Part[] visible,out Part standing,out Part downed,out FinalSoftHair59 fittedHair){
  standing=source;downed=null;fittedHair=null;
  if(style==null||!assets.TryGetValue(def,out var a)||a.Fit.rigidHelmet||a.PinOffset.HasValue)return false;
  var byStyle=softFits.GetOrCreateValue(source);
  if(!byStyle.TryGetValue((a,style.Source),out var result)){
   // The drape may move its hair vertices after FitHair. Give each source hat its own
   // fitted hair so another shape cannot mutate a result already bound to a wearer.
   bool drapes=a.Drape!=null&&!a.Fit.adaptBand&&a.Fit.crownRadius<=0;
   var hair=FitHair(a,style.Source,cache:!drapes);
   var garment=FitHat(a,hair,source,cache:!drapes);
   result=(garment,FinalSoftHair59.Live(style,hair));byStyle.Add((a,style.Source),result);
  }
  var hat=result.Hat;standing=hat;fittedHair=result.Hair;
  if(!AutomaticClothingFit59.Has(def,shape))return true;
  string key=hat.mesh.GetInstanceID()+":"+body.mesh.GetInstanceID()+":"+string.Join(",",visible.Select(p=>p.mesh.GetInstanceID()));
  if(!outfits.TryGetValue(key,out var state)){
   var up=AutomaticClothingFit59.Fit(def,shape,body,visible,hat,false);
   // User deferred Veil downed deformation: preserve its fitted standing
   // shape and let the existing head matrix carry it rigidly in either posture.
   if(HasBodyDrape(def,shape)){
    state=new Wearing(up.Part,up.Part,up.Pass);
    Log.Message("[Headwear59 body] "+def+"/"+style.Id+" standing="+up.Pass+" downed=standing-shape reasons="+up.Reason);
   }else{
   var neck=new Vector3(0,1.744f*.46f,.014f);
   var inverse=(Matrix4x4.Translate(neck)*Matrix4x4.Rotate(Quaternion.AngleAxis(PlaybackMod.DownedHeadTuck,Vector3.right))*Matrix4x4.Translate(-neck)).inverse;
   Part Local(Part part)=>new Part(part,part.basis.Select(v=>inverse.MultiplyPoint3x4(v)).ToArray(),part.normals.Select(v=>inverse.MultiplyVector(v)).ToArray(),part.mesh.name+"_HeadwearDownedSupport");
   var down=AutomaticClothingFit59.Fit(def,shape,Local(body),visible.Select(Local).ToArray(),hat,false);
   state=new Wearing(up.Part,down.Part,up.Pass&&down.Pass);
   Log.Message("[Headwear59 body] "+def+"/"+style.Id+" standing="+up.Pass+" downed="+down.Pass+" reasons="+up.Reason+"/"+down.Reason);
   }
   outfits.Add(key,state);
  }
  if(!state.Pass)return false;standing=state.Standing;downed=state.Downed;return true;
 }
}
