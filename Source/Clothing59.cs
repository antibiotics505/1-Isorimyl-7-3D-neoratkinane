using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Security.Cryptography;
using HarmonyLib;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Pilot registry: immutable meshes shared across pawns. Each worn Thing retains
// its own entry/tint; a layer is never a single replacement slot.
static partial class Clothing59 {
 public static readonly bool Enabled=(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinclothing59"));
 public static bool MissingFixture=default;
 public static bool ReviewPreviousBake=default;
 public static int Loads,CacheBuilds,Draws;
 public static readonly Dictionary<int,int> DrawByPawn=new();
 public static int OutlineReviewMode=default;
 public sealed class FitBasisDefinition {internal bool ImportedLegacy; public string id{get;set;} public GarmentSurface59.Definition[] surfaces{get;set;} public string texture{get;set;} public bool? breastMotion{get;set;} public bool? coveredTailRoot{get;set;} public Dictionary<string,string> fits{get;set;} public Dictionary<string,string> downedFits{get;set;} public Dictionary<string,string> sourceHashes{get;set;}}
 public sealed class Definition {public string baseModel{get;set;} public string type{get;set;} public string[] occupies{get;set;} public string equipmentMount{get;set;} public bool foldedHands{get;set;} public string headwearFit{get;set;} public GarmentSurface59.Definition[] surfaces{get;set;} public string defName{get;set;} public string anchor{get;set;}="body"; public string material{get;set;} public string texture{get;set;} public Dictionary<string,string> textures{get;set;} public Dictionary<string,string> fits{get;set;} public Dictionary<string,string> downedFits{get;set;} public Dictionary<string,string> wornBodies{get;set;} public bool breastMotion{get;set;} public bool? coveredTailRoot{get;set;} public FitBasisDefinition[] fitBases{get;set;}}
 sealed class FitBasis {public Material[] MaterialSlots;public GarmentSurface59.Definition[] SurfaceDefinitions;public string Id;public bool? CoveredTailRoot;public Material Surface;public Dictionary<string,Part> Fits=new();public Dictionary<string,GarmentEnvelope59> Envelopes=new();}
 sealed class Asset {public string FinalDefinition;public Part BaseModel;public string FitType;public string[] Occupies=Array.Empty<string>();public bool YieldingCloth;public HashSet<string> InvalidSurfaceShapes;public Dictionary<string,Asset> PriorFits;public EquipmentMount Mount;public bool FoldedHands;public Material[] MaterialSlots;public GarmentSurface59.Definition[] SurfaceDefinitions;public bool? CoveredTailRoot;public Dictionary<string,Part> Fits=new(),WornBodies=new();public FitBasis[] FitBases=Array.Empty<FitBasis>();public Dictionary<string,GarmentEnvelope59> Envelopes=new();public Dictionary<string,Material> Surfaces=new(),BeforeSurfaces=new();public Dictionary<string,string> BodyFiles=new();public Material Surface,Outline;}
 sealed class Item {public FinalSoftHair59 SoftHair;public Vector3[] MountPoints;public int AnimationFrame=-1;public HeldApparelPose AnimationPose;public VeilContact59.Motion VeilMotion;public Material[] MaterialSlots;public GarmentSurface59.Definition[] SurfaceDefinitions;public Apparel Apparel;public ThingDef Definition;public double FitLayer;public Part Part,DrawnPart,CoveredDrawPart,PreContactPart,CrownRegion,ClosedStandingDrawPart,ClosedOtherPoseDrawPart;public Asset Asset;public Material Surface;public string Variant="base",FitBasisId="base";public bool AutoFitSource;public bool? CoveredTailRoot;public MaterialPropertyBlock Block=new(),Ink=new();public Color Colour;public bool Tinted;}
 sealed class Outfit {
  public Action PrivateFitChanged;
  public StrapPreparation PreparingStrap;
  public bool Predicting;
  public long CombinationRevision,ProvisionalRevision;
  public string ProvisionalKey;
  public string LastFinalKey,LastFitRoute;public int LastBuildFrame,LastDrawFrame;public double LastBuildMs;public bool AdditionalHeadFit;
  public readonly Dictionary<Apparel,string> Replacements=new();
  public List<Apparel> Source,Shown=new();public Dictionary<Apparel,string> Omitted=new();public volatile NativeOutfit Native;
  public bool UseCartonForMissing,ShowOriginalOnFitRejection;public Apparel Box,FailedItem;public PrintArt Print;public CartonSway Sway;
  public readonly List<Item> RejectedOriginals=new();
  public Item[] DrawItems=Array.Empty<Item>();
  public bool WaitingForFit;public int RetryAfter,OccupancyRevision;public long SlotWearRevision;public bool Fault,SkippedHead;public BodyTypeDef NativeBody;public Part BaseBody;public ThingStyleDef Style;public string PrintPath,Ear;public Item[] MountedItems=Array.Empty<Item>();public WornMount[] StowedMounts=Array.Empty<WornMount>();public Asset WearingBodyAsset;public HandPlacement.Result Hands;public string Shape,Hair;public int AgeYears;public Gender Gender;public bool HasHeadgear,AutoFailure;public Item[] Items=Array.Empty<Item>();public GarmentEnvelope59[] Envelopes=Array.Empty<GarmentEnvelope59>();}
 static readonly Dictionary<string,Asset> assets=new();
 internal static bool HasNativeDyeAsset(ThingDef def)=>def!=null&&(assets.ContainsKey(def.defName)||unavailableRegistrations.Contains(def.defName));
 static readonly HashSet<string> unavailableRegistrations=new();
 static Asset ForShape(Asset asset,string shape)=>asset.PriorFits?.GetValueOrDefault(shape)??asset;
 // Motion metadata follows the standing part. Catalogs and live outfits own the mesh.
 static readonly ConditionalWeakTable<Part,object> breastParts=new();
 static readonly object breastMotionMarker=new();
 static readonly ConditionalWeakTable<Part,Part> downedParts=new();
 public static bool FollowsBreast(Part part)=>part!=null&&breastParts.TryGetValue(part,out _);
 static readonly ConditionalWeakTable<Pawn,Outfit> outfits=new();
 // Read a single authored shape. A malformed mesh must not discard its siblings.
 static Part ReadFit(string root,string file,string name,string anchor,string def,string shape){
  try{return new Part(Path.Combine(root,file),new MeshInfo{name=name,anchor=anchor});}
  catch(Exception e){AssetCompatibility.Fault("apparel asset",def+"/"+shape+"/"+file,e);return null;}
 }
 static Dictionary<string,HashSet<string>> DeclaredShapes(Definition[] registry){
  var paths=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
  void Index(Dictionary<string,string> files){
   if(files==null)return;
   foreach(var (shape,file) in files){
    if(string.IsNullOrWhiteSpace(file))continue;
    if(!paths.TryGetValue(file,out var shapes))paths[file]=shapes=new(StringComparer.Ordinal);
    shapes.Add(shape);
   }
  }
  foreach(var def in registry){
   if(def==null)continue;
   Index(def.fits);Index(def.downedFits);Index(def.wornBodies);
   foreach(var variant in def.fitBases??Array.Empty<FitBasisDefinition>())
    if(variant!=null){Index(variant.fits);Index(variant.downedFits);}
  }
  return paths;
 }
 public static void Init(Harmony h){
  if(!Enabled)return;
  LoadApparelSlots();
  // Asset-only addons use the same documented files in their own mod folder.
  // Active mod order determines overrides; the last valid entry wins.
  foreach(var pack in LoadedModManager.RunningModsListForReading){
  string root=Path.Combine(pack.RootDir,"ClothingAssets59"),file=Path.Combine(root,"registry.json");
  if(!File.Exists(file))continue;
  var registered=new HashSet<string>();
  Definition[] registry;
  try{
   using var document=JsonDocument.Parse(File.ReadAllText(file));
   var validRows=new List<Definition>();int row=0;
   foreach(var element in document.RootElement.EnumerateArray()){
    row++;
    try{
     var entry=element.Deserialize<Definition>();
     if(string.IsNullOrWhiteSpace(entry?.defName)||entry.fits==null&&string.IsNullOrWhiteSpace(entry.baseModel))throw new InvalidDataException("Invalid apparel record");
     entry.fits??=new();
     ImportLegacyFitBases(element,entry,(at,message)=>AssetCompatibility.Note("legacy apparel basis",pack.PackageId+"/"+entry.defName+"/"+at,message));
     validRows.Add(entry);
    }catch(Exception e){
     if(element.ValueKind==JsonValueKind.Object&&element.TryGetProperty("defName",out var id)&&id.ValueKind==JsonValueKind.String)
      unavailableRegistrations.Add(id.GetString());
     AssetCompatibility.Fault("apparel asset",pack.PackageId+"/registry/"+row,e);
    }
   }
   registry=validRows.ToArray();
  }
  catch(Exception e){AssetCompatibility.Note("apparel asset",pack.PackageId+"/registry.json/"+e.GetType().Name,null);continue;}
  var shapesByPath=DeclaredShapes(registry);
  var digests=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  bool Verified(string name,string expected){
   if(!digests.TryGetValue(name,out var digest)){
    try{digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,name))));}
    catch(Exception e){AssetCompatibility.Fault("apparel asset",pack.PackageId+"/"+name,e);}
    digests[name]=digest;
   }
   return digest!=null&&string.Equals(digest,expected,StringComparison.OrdinalIgnoreCase);
  }
  foreach(var d in registry){try{
   // An identified registration which fails before publication is distinct from an absent asset.
   unavailableRegistrations.Add(d.defName);
   if(d.anchor is not ("body" or "head")){AssetCompatibility.Note("apparel asset",d.defName+"/anchor",null);continue;}
   if(d.material is not (null or "cloth" or "metal" or "lined-cloth" or "winter-cloth" or "ribbon-cloth")){AssetCompatibility.Note("apparel asset",d.defName+"/material",null);continue;}
   var texture=ContentFinder<Texture2D>.Get(d.texture,false);if(texture==null||texture==BaseContent.BadTex)continue;var a=new Asset{FinalDefinition=FinalRuleDigest(JsonSerializer.Serialize(d)),CoveredTailRoot=d.coveredTailRoot,FoldedHands=d.foldedHands};
   if(LoadBaseModel(root,d,a)==false)continue;
   foreach(var (shape,fileName) in d.fits)
    if(ReadFit(root,fileName,"Clothing59_"+d.defName+"_"+shape,d.anchor,d.defName,shape) is {} part)a.Fits.Add(shape,part);
   if(d.equipmentMount!=null){
    if(Path.GetFileName(d.equipmentMount)!=d.equipmentMount||!File.Exists(Path.Combine(root,d.equipmentMount))){
     AssetCompatibility.Note("apparel asset",d.defName+"/"+d.equipmentMount,null);continue;
    }
    a.Mount=new EquipmentMount(Path.Combine(root,d.equipmentMount));
   }
   if(d.downedFits!=null){
    foreach(var (shape,fileName) in d.downedFits){
     if(!a.Fits.TryGetValue(shape,out var standing))continue;
     if(ReadFit(root,fileName,standing.mesh.name+"_Downed",d.anchor,d.defName,shape) is {} downed)downedParts.Add(standing,downed);
     else a.Fits.Remove(shape);
    }
   }
   if(d.wornBodies!=null)foreach(var (shape,fileName) in d.wornBodies){
    var body=ReadFit(root,fileName,"Body53_worn_"+d.defName+"_"+shape,"body",d.defName,shape);
    if(body==null){a.Fits.Remove(shape);continue;}
    a.WornBodies.Add(shape,body);a.BodyFiles.Add(shape,Path.Combine(root,fileName));
   }
   a.Surface=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackSolid").Shader){name=d.defName+" native cloth colour"};a.Surface.mainTexture=texture;a.Surface.SetFloat("_HasTexture",1);a.Surface.SetFloat("_Opacity",1);a.Surface.SetFloat("_RecolorKind",4);a.Surface.SetVector("_UvST",new Vector4(0,0,1,1));
   if(d.defName=="RK_WorkerWear")a.Surface.SetFloat("_RecolorKind",5);
   if(d.defName=="RK_WinterRobe")a.Surface.SetFloat("_RecolorKind",4.25f); // cloth sheen without Worker-specific reverse lining
   if(d.defName is "RK_Plate" or "RK_ResearchGlasses")a.Surface.SetFloat("_RecolorKind",6);
   if(d.material!=null)a.Surface.SetFloat("_RecolorKind",d.material switch {"metal"=>6,"lined-cloth"=>5,"winter-cloth"=>4.25f,"ribbon-cloth"=>4.3f,_=>4});
   foreach(var fit in a.Fits.ToArray()){
    Texture2D perShape=texture;
    if(d.textures!=null&&d.textures.TryGetValue(fit.Key,out var texturePath))perShape=ContentFinder<Texture2D>.Get(texturePath,false);
    if(perShape==null||perShape==BaseContent.BadTex||d.surfaces!=null&&fit.Value.mesh.subMeshCount!=d.surfaces.Length){
     (a.InvalidSurfaceShapes??=new()).Add(fit.Key);
     a.Fits.Remove(fit.Key);AssetCompatibility.Note("apparel asset",d.defName+"/"+fit.Key,null);continue;
    }
    a.Envelopes.Add(fit.Key,d.anchor=="head"||a.Mount!=null?null:TailEnvelope(fit.Value,d.coveredTailRoot??(d.defName is "RK_Cardigan" or "RK_Apparel_ChildrenCardigan"?true:(bool?)null),d.surfaces,d.defName=="RK_Plate"));
    a.Surfaces.Add(fit.Key,new Material(a.Surface){mainTexture=perShape});
   }
   if(d.breastMotion)foreach(var part in a.Fits.Values)breastParts.TryAdd(part,breastMotionMarker);
   // Optional bases have the same fit contract regardless of the outfit names.
   var bases=new List<FitBasis>();
   var basisIds=new HashSet<string>(StringComparer.Ordinal){"base"};
   foreach(var v in d.fitBases??Array.Empty<FitBasisDefinition>()){
    if(v==null||string.IsNullOrWhiteSpace(v.id)||!basisIds.Add(v.id)||v.fits==null||v.sourceHashes==null){
     AssetCompatibility.Note("apparel asset",d.defName+"/fitBases",null);continue;
    }
    if(d.anchor!="body"||a.Mount!=null)continue;
    var basis=new FitBasis{SurfaceDefinitions=v.surfaces,Id=v.id,CoveredTailRoot=v.coveredTailRoot??d.coveredTailRoot};
    foreach(var (shape,fileName) in v.fits){
     if(!v.sourceHashes.ContainsKey(fileName)||v.sourceHashes.Any(h=>(!shapesByPath.TryGetValue(h.Key,out var owners)||owners.Contains(shape))&&!Verified(h.Key,h.Value))){
      if(v.ImportedLegacy)AssetCompatibility.Note("legacy apparel basis",pack.PackageId+"/"+d.defName+"/"+v.id+"/"+shape,"Restore this basis's declared mesh and pose bytes, or update their verified hashes after author review.");
      continue;
     }
     var part=ReadFit(root,fileName,"Clothing59_"+d.defName+"_"+shape+"_"+v.id,d.anchor,d.defName,shape);
     if(part==null||part.mesh.subMeshCount!=(v.surfaces?.Length??d.surfaces?.Length??1))continue;
     if(v.downedFits!=null&&v.downedFits.TryGetValue(shape,out string posed)){
      if(!v.sourceHashes.ContainsKey(posed)||ReadFit(root,posed,part.mesh.name+"_Downed",d.anchor,d.defName,shape) is not {} downed)continue;
      downedParts.Add(part,downed);
     }
     basis.Fits.Add(shape,part);
     basis.Envelopes.Add(shape,TailEnvelope(part,basis.CoveredTailRoot,v.surfaces??d.surfaces,d.defName=="RK_Plate"));
     if(v.breastMotion??d.breastMotion)breastParts.TryAdd(part,breastMotionMarker);
    }
    if(basis.Fits.Count==0)continue;
    if(v.texture!=null){
     var image=ContentFinder<Texture2D>.Get(v.texture,false);
     if(image==null||image==BaseContent.BadTex)continue;
     basis.Surface=new Material(a.Surface){mainTexture=image};
    }
    if(v.surfaces!=null){
     basis.MaterialSlots=GarmentSurface59.Load(v.surfaces,basis.Fits.Values.Select(p=>p.mesh.subMeshCount).ToArray());
     if(basis.MaterialSlots==null)continue;
    }
    bases.Add(basis);
   }
   a.FitBases=bases.OrderBy(basis=>basis.Id,StringComparer.Ordinal).ToArray();
   a.MaterialSlots=GarmentSurface59.Load(d.surfaces,a.Fits.Values.Concat(a.BaseModel==null?Enumerable.Empty<Part>():new[]{a.BaseModel}).Select(p=>p.mesh.subMeshCount).ToArray());a.SurfaceDefinitions=d.surfaces;

   a.YieldingCloth=d.anchor=="body"&&a.Mount==null&&
    (d.surfaces is {Length:>0}?d.surfaces.All(surface=>OpaqueCloth(surface.material)&&surface.opacity==1):OpaqueCloth(d.material));
   if(a.FitType=="rigid")a.YieldingCloth=false;
   if(d.surfaces!=null&&a.MaterialSlots==null)continue;
   GarmentSurface59.RegisterBaseContacts(root,d.fits,a.Fits,d.surfaces);

   if(d.defName=="RK_WorkerWear"&&GenCommandLine.CommandLineArgPassed("ratkinworkerreview59"))foreach(var fit in a.Fits){
    var label=fit.Key=="FatChest"?"fat":fit.Key=="HulkChest"?"hulk":"thin";var previous=ContentFinder<Texture2D>.Get("Clothing59/review-v27-"+label,false);
    if(previous!=null){var material=new Material(a.Surfaces[fit.Key]);material.mainTexture=previous;a.BeforeSurfaces.Add(fit.Key,material);}
   }
   a.Outline=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinCharacterSilhouette").Shader){name=d.defName+" outline"};
   a.Outline.SetFloat("_DepthPush",.03f);
   if(assets.TryGetValue(d.defName,out var previousAsset)){
    foreach(var shape in d.fits.Keys.Where(shape=>!a.Fits.ContainsKey(shape))){
     var prior=ForShape(previousAsset,shape);
     if(!prior.Fits.ContainsKey(shape))continue;
     // Head profiles/mount sockets have one shared registration per Def.
     // Do not mix a previous mesh with a new profile for another topology.
     if(d.headwearFit!=null||previousAsset.Mount!=null||a.Mount!=null||HeadwearRuntime59.Has(d.defName))
      throw new InvalidDataException("Incomplete override of a shared head or mount profile");
     (a.PriorFits??=new())[shape]=prior;
    }
   }
   HeadwearRuntime59.Register(root,d.defName,d.headwearFit);
   assets[d.defName]=a;unavailableRegistrations.Remove(d.defName);Loads++;
   AutomaticClothingFit59.Remove(d.defName);registered.Add(d.defName);
   Log.Message("[Clothing59 asset] "+d.defName+" from "+pack.PackageId);
   }catch(Exception err){AssetCompatibility.Fault("apparel asset",d?.defName,err);}
  }
  AutomaticClothingFit59.Init(root,pack.PackageId,registered);
  foreach(string name in registered){
   var a=assets[name];var fits=new Dictionary<string,Part>(a.Fits);
   if(a.BaseModel!=null)fits.TryAdd("Thin",a.BaseModel);
   foreach(string shape in new[]{"Thin","HulkChest","FatChest","Child"})
    if(!fits.ContainsKey(shape)&&AutomaticClothingFit59.UnwornSource(name,shape) is { } source)fits.Add(shape,source);
   LooseApparel59.Register(name,fits.Values.FirstOrDefault()?.anchor??"body",fits,a.Surfaces,a.Surface,a.Outline,a.MaterialSlots,a.SurfaceDefinitions);
  }
  }
  // Ownership is resolved independently for each visible garment.
  LoadCarton();PatchWornExtras(h);
  InstallEquipmentMounts(h);
  LooseApparel59.Init(h);
  ClothingWearPreparation59.Init(h);
  ApparelVisibility59.Init(h);
  ClothingWarmMenu59.Bind(new WarmCatalog(),new PanelFitKernel59());
  PrewarmRuntimeCaches();
 }
 static void PrewarmRuntimeCaches(){
  PrewarmPartDigests(HandPoses.BaseBody);
  PrewarmPartDigests(BodyVariants53.ReferenceBody("Thin"));
  foreach(var shape in BodyVariants53.ClothingShapes)PrewarmPartDigests(BodyVariants53.ReferenceBody(shape));
  foreach(var kv in assets){
   var defName=kv.Key;
   var asset=kv.Value;
   PrewarmMaterialOpacity(asset.Surface);
   if(asset.MaterialSlots!=null)foreach(var m in asset.MaterialSlots)PrewarmMaterialOpacity(m);
   foreach(var m in asset.Surfaces.Values)PrewarmMaterialOpacity(m);
   PrewarmPartDigests(asset.BaseModel);
   foreach(var part in asset.Fits.Values){
    PrewarmPartDigests(part);
    asset.Mount?.StowedVertices(part);
   }
   foreach(var body in asset.WornBodies.Values)PrewarmPartDigests(body);
   foreach(var shape in BodyVariants53.ClothingShapes)
    PrewarmPartDigests(AutomaticClothingFit59.UnwornSource(defName,shape));
   foreach(var basis in asset.FitBases){
    PrewarmMaterialOpacity(basis.Surface);
    if(basis.MaterialSlots!=null)foreach(var m in basis.MaterialSlots)PrewarmMaterialOpacity(m);
    foreach(var part in basis.Fits.Values)PrewarmPartDigests(part);
   }
  }
  WeaponEquipment59.WarmMountRuntime();
 }
 static void PrewarmMaterialOpacity(Material m){
  if(m==null)return;
  if(m.mainTexture is Texture2D tex)finalCoverTextures.GetValue(tex,t=>new OpaqueTexture(t));
  materialOpacityCache.GetValue(m,static mat=>new MaterialOpacity(mat));
 }
 internal static bool Scoped(Pawn p)=>Enabled&&PlaybackMod.Enabled&&p!=null&&PlaybackMod.InScope(p)&&BodyProfile53.IsRace(p.def);
 public static bool Fallback(Pawn p)=>Scoped(p)&&p.apparel!=null&&UnityData.IsInMainThread&&Get(p).Native!=null;
 // The renderer uses the load-time base part when a supported profile has no override.
 static Part CurrentOutfitBody(Pawn p)=>BodyVariants53.ForPawn(p)??HandPoses.BaseBody;
 static Outfit Get(Pawn p){
  var state=outfits.GetOrCreateValue(p);
  if(RefreshOutfit(p,state,ApparelVisibility59.Get(p))){
   CacheBuilds++;
   ClothingWarmMenu59.RecordWorn(ClothingCache.OutfitKey.Of(state.Shape,p.apparel.WornApparel.Select(a=>a.def.defName)));
  }
  return state;
 }
 static bool RefreshOutfit(Pawn p,Outfit state,ApparelVisibility59.Selection selection){
  string shape=BodyProfile53.Read(p).Shape;
  var baseBody=CurrentOutfitBody(p);
  if(state.WaitingForFit&&Time.frameCount>=state.RetryAfter||state.Source!=selection.Visible||shape!=state.Shape||state.Hair!=p.story?.hairDef?.defName||
      state.AgeYears!=(p.ageTracker?.AgeBiologicalYears??0)||state.Gender!=p.gender||
     state.NativeBody!=p.story?.bodyType||state.OccupancyRevision!=EquipmentMountSlots59.OccupancyRevision||state.SlotWearRevision!=SharedApparel.WearRevision(p)||!ReferenceEquals(state.BaseBody,baseBody)||state.Fault!=MissingFixture||state.UseCartonForMissing!=UseCartonForMissing||
     state.ShowOriginalOnFitRejection!=ShowOriginalOnFitRejection||
     state.Style!=state.Box?.StyleDef||state.PrintPath!=state.Box?.WornGraphicPath||
     (state.HasHeadgear||state.SkippedHead)&&EarSourceVisibility.Variant(p) is { } ear&&state.Ear!=ear){
   state.CombinationRevision++;
   state.ProvisionalKey=null;
   ResolveAppearance(p,selection,shape,baseBody,state);state.BaseBody=baseBody;state.OccupancyRevision=EquipmentMountSlots59.OccupancyRevision;state.SlotWearRevision=SharedApparel.WearRevision(p);
   return true;
  }
  return false;
 }
 // Prepare immutable fit results only; do not mutate the pawn's worn list or its
 // displayed Outfit. Native jobs still own equipment, cancellation and timing.
 static List<Apparel> SlotSurvivors(List<Apparel> inventory,IReadOnlyDictionary<Apparel,string> rejected)=>
  rejected.Count==0?inventory:inventory.Where(item=>!rejected.ContainsKey(item)).ToList();
 static void HintContactInventory(List<Apparel> survivors){
  if(!survivors.Any(a=>assets.ContainsKey(a.def.defName)))return;
  // The hint uses names across shapes. Actual geometry, mask and ordered supports still select the result.
  ClothingFitCache59.Store.HintContacts(ClothingCache.OutfitKey.Canonical("",survivors.Select(a=>a.def.defName)));
 }
 internal static void HintLoadedOutfit(Pawn pawn){
  if(!Enabled||!PlaybackMod.Enabled||pawn?.apparel==null||!BodyProfile53.IsRace(pawn.def))return;
  var worn=pawn.apparel.WornApparel;
  if(worn.Count==0)return;
  var survivors=SlotSurvivors(worn,SharedApparel.ResolveSlots(pawn,worn));
  HintFinalInventory(ApparelVisibility59.Resolve(survivors).Visible);
  HintContactInventory(survivors);
 }
 public static void PrepareChange(Pawn p,Apparel target,bool wear)=>PrepareChange(p,target,wear,null,false);
 internal static void PrepareChange(Pawn p,Apparel target,bool wear,StrapPreparation preparation,bool finalOnly){
  if(!Scoped(p)||p.apparel==null)return;
  var worn=new List<Apparel>(p.apparel.WornApparel);string shape=BodyProfile53.Read(p).Shape;
  var baseBody=CurrentOutfitBody(p);
  // Freeze the native transition's inventories now. Delay ticks only submit
  // the plan. The owner advances one assembly continuation at a time.
  var transitions=new List<List<Apparel>>();
  if(wear){
   for(int i=worn.Count-1;i>=0;i--)if(!ApparelUtility.CanWearTogether(target.def,worn[i].def,p.RaceProps.body)){
    worn.RemoveAt(i);
    if(!finalOnly)transitions.Add(new List<Apparel>(worn));
   }
   worn.Add(target);
  }else worn.Remove(target);
  List<Apparel> predictedSurvivors=null,predictedVisible=null;
  if(preparation==null)transitions.Add(worn);
  else{
   transitions.Insert(0,worn);
   predictedSurvivors=SlotSurvivors(worn,SharedApparel.ResolveSlots(p,worn));
   predictedVisible=ApparelVisibility59.Resolve(predictedSurvivors).Visible;
   HintFinalInventory(predictedVisible,shape,baseBody,p.story?.hairDef?.defName);
   HintContactInventory(predictedSurvivors);
  }
  if(preparation!=null){preparation.Start(Run().GetEnumerator());return;}
  foreach(var step in Run()){}

  IEnumerable<ClothingCache.FitInput> Run(){
   foreach(var inventory in transitions){
    bool predicted=ReferenceEquals(worn,inventory)&&predictedSurvivors!=null;
    var survivors=predicted?predictedSurvivors:SlotSurvivors(inventory,SharedApparel.ResolveSlots(p,inventory));
    if(preparation!=null&&!predicted&&!ReferenceEquals(inventory,survivors))HintContactInventory(survivors);
    var visible=predicted?predictedVisible:ApparelVisibility59.Resolve(survivors).Visible;
    if(!visible.All(a=>MissingReason(p,a,shape)==null))continue;
    var state=new Outfit{PreparingStrap=preparation,Predicting=true};
    foreach(var request in Assemble(p,visible,survivors,shape,baseBody,state,null))yield return request;
    // Preserve the final native Wear installation through the end of its delay.
    if(preparation!=null&&pendingFinals.TryGetValue(p,out var ready)&&ReferenceEquals(ready.Owner,preparation)&&ready.Stage.Complete)yield break;
   }
  }
 }
 static bool OpaqueCloth(string material)=>material is null or "cloth" or "lined-cloth" or "winter-cloth" or "rough-cloth" or "ribbon-cloth";
 static readonly ConditionalWeakTable<Part,Dictionary<string,GarmentEnvelope59>> tailEnvelopeCache=new();
 static GarmentEnvelope59 TailEnvelope(Part part,bool? covered,GarmentSurface59.Definition[] surfaces,bool rearBarrier=false){
  var opaque=covered.HasValue||rearBarrier?null:
   surfaces?.Select(s=>s.opacity==1&&(OpaqueCloth(s.material)||s.material=="metal")).ToArray();
  string key=(covered==null?"n":covered.Value?"1":"0")+(rearBarrier?"b":"-")+(opaque==null?"*":string.Concat(opaque.Select(x=>x?'1':'0')));
  var map=tailEnvelopeCache.GetOrCreateValue(part);
  lock(map){if(map.TryGetValue(key,out var cached))return cached;}
  var built=GarmentEnvelope59.FromClothing(part,covered,rearBarrier,opaque);
  lock(map){map[key]=built;}
  return built;
 }
 static readonly ConditionalWeakTable<Texture2D,OpaqueTexture> finalCoverTextures=new();
 sealed class OpaqueTexture {
  public readonly bool Value;
  public OpaqueTexture(Texture2D texture){
   if(!texture.isReadable)return;
   try{
    var fmt=texture.format;
    if(fmt is TextureFormat.RGB24 or TextureFormat.DXT1 or TextureFormat.DXT1Crunched or TextureFormat.RGB565 or TextureFormat.R8 or TextureFormat.RG16 or TextureFormat.BC4 or TextureFormat.BC5 or TextureFormat.BC6H){
     Value=true;
     return;
    }
    if(fmt is TextureFormat.RGBA32 or TextureFormat.BGRA32 or TextureFormat.ARGB32){
     var raw=texture.GetRawTextureData<byte>();
     int offset=fmt==TextureFormat.ARGB32?0:3;
     for(int i=offset;i<raw.Length;i+=4)if(raw[i]!=255)return;
     Value=true;
     return;
    }
    for(int level=0;level<texture.mipmapCount;level++){
     var pixels=texture.GetPixels32(level);
     for(int i=0;i<pixels.Length;i++)if(pixels[i].a!=255)return;
    }
    Value=true;
   }catch(UnityException){ }
  }
 }
 sealed class MaterialOpacity {
  public readonly bool Plain,WithMasks;
  public MaterialOpacity(Material material){
   Plain=ComputeOpaqueCoverMaterial(material,false);
   WithMasks=ComputeOpaqueCoverMaterial(material,true);
  }
 }
 static readonly ConditionalWeakTable<Material,MaterialOpacity> materialOpacityCache=new();
 static bool ComputeOpaqueCoverMaterial(Material material,bool recognizeMaterialMasks){
  var solid=DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackSolid").Shader;
  if(material==null||material.shader!=solid||material.GetFloat("_Opacity")!=1||
     material.GetFloat("_ClipTexture")!=0)return false;
  // PlaybackSolid uses atlas alpha as a material mask for metal surfaces.
  if(recognizeMaterialMasks){
   float kind=material.GetFloat("_RecolorKind");
   // The shader restores opaque alpha for metal and ribbon material masks.
   if(kind>5.5f||Mathf.Abs(kind-4.3f)<.01f)return true;
  }
  return material.GetFloat("_HasTexture")<=.5f?material.color.a==1:
   material.mainTexture is Texture2D texture&&finalCoverTextures.GetValue(texture,t=>new OpaqueTexture(t)).Value;
 }
 static bool IsOpaqueCoverMaterial(Material material,bool recognizeMaterialMasks){
  if(material==null)return false;
  if(!UnityData.IsInMainThread)return materialOpacityCache.TryGetValue(material,out var offCached)&&(recognizeMaterialMasks?offCached.WithMasks:offCached.Plain);
  var cached=materialOpacityCache.GetValue(material,static m=>new MaterialOpacity(m));
  return recognizeMaterialMasks?cached.WithMasks:cached.Plain;
 }
 static bool FullyOpaqueCover(Item item,bool recognizeMaterialMasks=false)=>
  item.MaterialSlots==null?IsOpaqueCoverMaterial(item.Surface,recognizeMaterialMasks):
  item.MaterialSlots.All(material=>IsOpaqueCoverMaterial(material,recognizeMaterialMasks));
 static bool StableFullBodyPart(Item item){
  var part=item.Part;
  return part?.anchor=="body"&&item.Asset.Mount==null&&
   (item.PreContactPart==null||ReferenceEquals(item.PreContactPart,part))&&
   (!downedParts.TryGetValue(part,out var downed)||ReferenceEquals(downed,part))&&
   !BreastMotion54.UsesBodyMotion(part)&&FigureElasticPose52.Mode(part.Name)==0;
 }
 static void CloseHiddenDrawRegions(bool child,Item[] items){
  float yScale=child?ChildBody57.ElasticSpace.m11:1f;
  var ordered=items.Where(StableFullBodyPart).OrderByDescending(item=>item.FitLayer).ToArray();
  foreach(var below in ordered){
   var originalStanding=below.CoveredDrawPart??below.Part;
   var standing=originalStanding;
   var otherPose=below.Part;
   foreach(var cover in ordered){
    if(!CanContactInLayerOrder(below,cover))continue;
    // A cover with any existing omission cannot certify a closed envelope.
    if(cover.CoveredDrawPart!=null||cover.ClosedStandingDrawPart!=null||cover.ClosedOtherPoseDrawPart!=null)continue;
    standing=CapeCollarCoverage59.HideFullyCoveredDraw(standing,cover.Part,yScale,()=>FullyOpaqueCover(cover));
    otherPose=ReferenceEquals(originalStanding,below.Part)&&ReferenceEquals(otherPose,below.Part)?standing:
     CapeCollarCoverage59.HideFullyCoveredDraw(otherPose,cover.Part,yScale,()=>FullyOpaqueCover(cover));
   }
   if(!ReferenceEquals(standing,originalStanding))below.ClosedStandingDrawPart=standing;
   if(!ReferenceEquals(otherPose,below.Part))below.ClosedOtherPoseDrawPart=otherPose;
  }
 }
 // A shoulder attachment rests on completed armor. A suit that also covers
 // the shoulders participates as clothing over all of its occupied regions.
 static bool IsWornAttachment(Item item)=>IsWornAttachment(item.Definition);
 static bool IsWornAttachment(Apparel apparel)=>IsWornAttachment(apparel.def);
 static bool IsWornAttachment(ThingDef definition){
  var groups=definition.apparel.bodyPartGroups;
  return groups.Count==1&&groups[0]==DefDatabase<BodyPartGroupDef>.GetNamedSilentFail("Shoulders");
 }
 static bool IsRigidFit(Item item)=>item.Asset.FitType=="rigid"||
  item.SurfaceDefinitions is {Length:>0}&&item.SurfaceDefinitions.All(s=>s.material=="metal"&&s.opacity==1);
 static bool CanContactInLayerOrder(Item below,Item outer){
  return below.Asset.Mount==null&&below.FitLayer<outer.FitLayer&&
   below.Part.CachedBounds.Intersects(outer.Part.CachedBounds);
 }
 static void Build(Pawn p,List<Apparel> worn,IReadOnlyList<Apparel> inventory,string shape,Part baseBody,Outfit state){
   // Actual draw assembly runs to completion. Preparation has its own iterator.
   long start=System.Diagnostics.Stopwatch.GetTimestamp();
   state.LastFinalKey=null;state.LastFitRoute="live";state.AdditionalHeadFit=false;
   state.LastBuildFrame=Time.frameCount;
   try{foreach(var request in Assemble(p,worn,inventory,shape,baseBody,state,null,forceSync:false)){}}
   finally{state.LastBuildMs=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
 }
 static IEnumerable<ClothingCache.FitInput> Assemble(Pawn p,List<Apparel> worn,IReadOnlyList<Apparel> inventory,
    string shape,Part baseBody,Outfit state,WarmLayers menu,bool forceSync=false,bool workerAssemble=false,
    FitSelection prebuiltSelection=null,bool workerBaby=false,bool workerChild=false,bool workerInBed=false,string[] workerInventoryDefs=null,ThingDef[] workerDefinitions=null,CancellationToken workerToken=default){
   var preparing=state.PreparingStrap;
   if(!workerAssemble)foreach(var old in state.Items)old.VeilMotion?.Release();
   bool baby=workerAssemble?workerBaby:(menu!=null?BodyProfile53.Enabled&&shape=="Baby":BabyBody58.IsBaby(p));
   bool child=workerAssemble?workerChild:(menu!=null?BodyProfile53.Enabled&&shape=="Child":ChildBody57.IsChild(p));
   var definitions=workerAssemble?workerDefinitions:(menu?.Definitions??worn.Select(a=>a.def).ToArray());
   bool ordinary=!workerAssemble&&UnityData.IsInMainThread&&state.Box==null&&state.Replacements.Count==0;
   // Hair-dependent hats share a record only with the very same selected source mesh.
   bool needsHair=ordinary&&definitions.Any(d=>HeadwearRuntime59.NeedsHairForFinal(d.defName));
   var fitHair=needsHair?(menu!=null?menu.HairStyle:HeadwearRuntime59.SelectedFinalHair(p)):null;
   string finalKey=ordinary&&(!needsHair||fitHair!=null)?
    HeadwearRuntime59.BindHairKey(FinalFitKey(shape,baseBody,definitions,baby,child),fitHair):null;
   state.LastFinalKey=finalKey;
   var styles=menu==null&&!workerAssemble?worn.Select(a=>state.Replacements.GetValueOrDefault(a,a.def.defName)).ToArray():null;
   var replaced=menu==null&&!workerAssemble&&state.Replacements.Count!=0?worn.Select(state.Replacements.ContainsKey).ToArray():null;
   FitSelection selection=null;
   Item[] items=null;
   GarmentEnvelope59[] envelopes=null;
   state.AutoFailure=false;state.FailedItem=null;state.WaitingForFit=false;state.RetryAfter=int.MaxValue;
   bool Replaced(Item item)=>item.Apparel!=null&&state.Replacements.ContainsKey(item.Apparel);
   void Bind(FitSelection selected){
    selection=selected;items=new Item[selected.Rows.Length];envelopes=new GarmentEnvelope59[items.Length];
    state.WearingBodyAsset=selected.BodyAsset;
    foreach(var row in selected.Rows)SetStartingPart(row);
   }
   if(finalKey!=null&&!forceSync){
    if(menu!=null){
     menu.StageFinal(finalKey,null);
     yield return null;
     if(menu.FinishFinalRead() is {} saved&&saved.CanBind(menu.Selection,shape,baseBody)){
      foreach(var work in menu.VerifyDrawReady(saved,shape,baseBody,finalKey))yield return work;
      yield break;
     }
    }else{
     if(TryGetCompletedOutfit(finalKey,definitions.Length,out var cachedCompleted)){
      if(state.Predicting){
       if(p!=null)preparedKeysByPawn[p]=(finalKey,cachedCompleted.Generation);
       yield break;
      }
      var sel=new FitSelection(shape,styles,definitions,replaced,baseBody,state.Box==null);
      bool wasPrepared=p!=null&&preparedKeysByPawn.TryGetValue(p,out var prep)&&prep.Key==finalKey&&prep.Generation==cachedCompleted.Generation;
      if(wasPrepared)preparedKeysByPawn.Remove(p);
      Interlocked.Increment(ref SharedOutfitHits);
      BindCompletedOutfit(p,state,sel,worn,cachedCompleted,shape,wasPrepared?"wear-ready":"resident");
      yield break;
     }
     var fastSel=new FitSelection(shape,styles,definitions,replaced,baseBody,state.Box==null);
     bool pureDetached=CanUsePureDetachedWorker(fastSel,shape,baby,child);
     if(state.Predicting){
      EnqueueAsyncOutfit(p,state,fastSel,worn,inventory,shape,baseBody,baby,child,finalKey,predictedOnly:true,predictedPreparation:preparing);
      yield break;
     }
     if(state.PrivateFitChanged==null&&NeedsAsyncWork(fastSel,shape,baby,child,pureDetached)){
      BindOriginalProvisional(p,state,fastSel,worn,shape,baseBody,baby,finalKey);
      EnqueueAsyncOutfit(p,state,fastSel,worn,inventory,shape,baseBody,baby,child,finalKey,predictedOnly:false);
      yield break;
     }
    }
   }
   Bind(prebuiltSelection??menu?.Select(baseBody,bindFinal:false)??new FitSelection(shape,styles,definitions,replaced,baseBody,state.Box==null));
   void SetStartingPart(FitRow row){
    int i=row.Index;var a=row.Asset;var variant=row.Choice;
    items[i]=new Item{MaterialSlots=variant?.MaterialSlots??a.MaterialSlots,SurfaceDefinitions=variant?.SurfaceDefinitions??a.SurfaceDefinitions,Apparel=worn?[i],Definition=worn?[i].def??definitions[i],Asset=a,FitLayer=row.Layer,Part=row.Part,FitBasisId=row.VariantId,AutoFitSource=row.UsesFitBasisForProfile(shape),CoveredTailRoot=row.Covered,Surface=variant?.Surface??a.Surfaces.GetValueOrDefault(shape,a.Surface)};
    envelopes[i]=variant==null?a.Envelopes.GetValueOrDefault(shape):variant.Envelopes.GetValueOrDefault(shape);
   }
   var body=selection.Body;var lower=new List<Part>();
   var clothingSupports=(UnityData.IsInMainThread||workerAssemble)&&state.Box==null?new List<int>():null;
   Dictionary<(int Lower,int Cover),Part> drapePlacements=null;
   // Contact changes for the free rim must remain within the attachment's
   // potential support chain. Reuse the actual layer order and authored bounds.
   var attachmentSupports=new bool[items.Length];
   if(clothingSupports!=null){
    foreach(var row in selection.Ordered){
     var attachment=items[row.Index];
     var rim=attachment.Part??attachment.Asset.BaseModel;
     if(rim?.anchor!="body"||attachment.Asset.Mount!=null||!IsWornAttachment(attachment)||
        Replaced(attachment))continue;
     foreach(var lowerRow in selection.Ordered){
      var support=items[lowerRow.Index];
      var supportPart=support.Part??support.Asset.BaseModel;
      if(support.FitLayer>=attachment.FitLayer||support.Asset.Mount!=null||supportPart?.anchor!="body"||
         Replaced(support)||!supportPart.CachedBounds.Intersects(rim.CachedBounds))continue;
      attachmentSupports[lowerRow.Index]=true;
     }
    }
   }
   // Detached prewarm cannot rank bases that depend on sequential fit results.
    var invNames=workerAssemble?workerInventoryDefs:(menu!=null?null:inventory.Select(a=>a.def.defName).ToArray());
    bool track=!selection.SelectFromSolvedLower&&body!=null&&
    (ReferenceEquals(baseBody,BodyVariants53.ReferenceBody(shape))||selection.Rows.Any(r=>r.Asset.WornBodies.GetValueOrDefault(shape)==body))&&
    (menu!=null||state.Box==null&&state.Replacements.Count==0&&!(workerAssemble?workerInBed:BedRest.InBed(p))&&
     ApparelVisibility59.VisibleIds(invNames).SequenceEqual(selection.Rows.Select(r=>r.Name)));
   var fitOutfit=menu?.Key??ClothingCache.OutfitKey.Canonical(shape,invNames);
   foreach(var pendingRow in selection.Ordered){
    if(preparing!=null)yield return null;
    if(workerAssemble)SolvePacer59.PaceWorker(workerToken);
    var row=pendingRow;
    int i=row.Index;
    if(selection.SelectFromSolvedLower&&row.Asset.FitBases.Length>0&&!Replaced(items[i])){
     // A default mesh has no shape-specific entry in the catalog. Its real
     // supported form is available only after fitting the lower garment.
     var supports=selection.Ordered.TakeWhile(prior=>prior.Layer<row.Layer)
      .Where(prior=>!Replaced(items[prior.Index])&&prior.Supports(items[prior.Index].Part))
      .Select(prior=>items[prior.Index].Part).ToArray();
     var initial=row.Part??row.SolverSource(shape)??(row.Generic?FitBaseModel(row.Asset,body):null);
     if(SelectFitBasis(row.Asset,shape,initial,supports) is { } chosen){
      row=selection.Rows[i]=row with {Choice=chosen,Part=chosen.Fits[shape]};
      SetStartingPart(row);
     }
    }
    var item=items[i];string def=row.Name;
    var solverSupports=selection.Ordered.TakeWhile(prior=>prior.Layer<row.Layer)
     .Where(prior=>!Replaced(items[prior.Index])&&prior.Supports(items[prior.Index].Part))
     .Select(prior=>items[prior.Index].Part).ToArray();
    bool automatic=row.Automatic(shape,solverSupports.Length);
    var regions=!automatic?SeparateCrown(item.Definition,item.Part??row.Asset.BaseModel):null;
    if(regions?.Crown!=null){
     item.CrownRegion=regions.Crown;
     if(!row.Generic)item.Part=regions.Body;
    }
    if(row.Generic&&!automatic){
     item.Part=FitBaseModel(row.Asset,body,regions?.Body);
     if(item.Part!=null)envelopes[i]=TailEnvelope(item.Part,item.CoveredTailRoot,item.SurfaceDefinitions);
    }
    if(automatic){
     // A selected design variant can be the immutable automatic-fit source.
     // Its explicit tail-exit semantics survive fitting as well.
     bool followsBreast=item.AutoFitSource?FollowsBreast(item.Part):AutomaticClothingFit59.Constraints(def).breastMotion;
     var selectedSource=item.AutoFitSource?item.Part:null;
     Func<ClothingCache.FitReceipt> receipt=track?()=>selection.Receipt(fitOutfit,row):null;
     AutomaticClothingFit59.Result fit;
     if(menu==null&&preparing==null){
      fit=AutomaticClothingFit59.Fit(def,shape,body,solverSupports,selectedSource,item.CoveredTailRoot,fitOutfit,item.FitBasisId,
       workerAssemble?null:(state.PrivateFitChanged??(()=>{if(outfits.TryGetValue(p,out var displayed))displayed.Source=null;})),receipt);
     }else{
      var source=selectedSource??AutomaticClothingFit59.UnwornSource(def,shape);
      bool covered=item.CoveredTailRoot??AutomaticClothingFit59.Constraints(def).coveredTailRoot;
      if(AutomaticClothingFit59.TryCreatePanelInput(def,shape,body,solverSupports,source,covered,fitOutfit,item.FitBasisId,out var input)){
       input=input with {Receipt=receipt?.Invoke()};
       if(preparing==null||!AutomaticClothingFit59.TryInstalledPanel(input.Key,out fit)){
        yield return input;
        fit=AutomaticClothingFit59.InstallPanelFit(input,def,source,menu?.Previous??preparing.Previous);
       }
      }else{
       fit=AutomaticClothingFit59.Fit(def,shape,body,solverSupports,selectedSource,item.CoveredTailRoot,fitOutfit,item.FitBasisId,null,receipt);
       if(fit.Pass)menu?.VerifySheet(def,fit,source,receipt?.Invoke());
      }
      if(!fit.Pass){menu?.RejectAssembly();yield break;}
     }
     if(fit.Pending){
      state.WaitingForFit=true;
      if(fit.Retry&&!workerAssemble){
       state.RetryAfter=Time.frameCount+30;
      }
      break;
     }
      if(!fit.Pass){
       var original=state.ShowOriginalOnFitRejection&&FiniteAppearanceRejection(fit)?row.SolverSource(shape):null;
       if(DrawableOriginal(item,original)){
        // Submit the loaded source after rebuilding the retained outfit. It
        // must not become a supporting layer, a tail envelope, or a fitted mesh.
        item.Part=original;
        item.Variant=RejectedOriginalVariant;
        state.RejectedOriginals.Add(item);
       }
       state.AutoFailure=true;state.FailedItem=item.Apparel;break;
      }
     item.Part=fit.Part;item.Variant="automatic";envelopes[i]=fit.Envelope;
     item.CoveredTailRoot??=AutomaticClothingFit59.Constraints(def).coveredTailRoot;
     if(fit.Downed!=null)downedParts.AddOrUpdate(item.Part,fit.Downed);
     if(followsBreast)breastParts.TryAdd(item.Part,breastMotionMarker);
    }
    if(clothingSupports!=null&&row.Supports(item.Part)&&!Replaced(item)&&!IsRigidFit(item)){
     var flexible=item.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
     if(flexible?.Any(canMove=>canMove)??(item.Asset.YieldingCloth||item.Asset.FitType=="cloth")){
      var source=item.Part;
      Part placed;
      if(preparing!=null){
       if(!CapeCollarCoverage59.TryReadyBodySurface(source,body,flexible,out placed)){
        preparing.StageBody(source,body,flexible);
        yield return null;
        placed=preparing.InstallBody();
       }
      }else if(workerAssemble){
       placed=CapeCollarCoverage59.ResolveBodyForWorker(source,body,flexible,workerToken);
      }else{
       placed=CapeCollarCoverage59.FitWornBodySurface(source,body,flexible,lastChance:menu==null);
       if(menu!=null&&CapeCollarCoverage59.BodySurfaceEligible(source,body,flexible)){
        menu.StageBody(source,body,flexible,placed);
        yield return null;
        menu.FinishBody();
       }
      }
      if(!ReferenceEquals(source,placed)){
       item.Part=placed;
       envelopes[i]=TailEnvelope(placed,item.CoveredTailRoot,item.SurfaceDefinitions);
       if(downedParts.TryGetValue(source,out var downed))downedParts.AddOrUpdate(placed,downed);
       if(FollowsBreast(source))breastParts.TryAdd(placed,breastMotionMarker);
      }
     }
    }
    item.PreContactPart=item.Part;
    if(clothingSupports!=null&&item.Part?.anchor=="body"&&item.Asset.Mount==null&&
      !Replaced(item)){
     // A worn attachment over armor has a completed rigid support. Its
     // placement does not run the full outer-garment solver against softer
     // pieces under that support, which would distort the strap first.
     bool mountedOverArmor=IsWornAttachment(item)&&clothingSupports.Any(index=>
      IsRigidFit(items[index])&&CanContactInLayerOrder(items[index],item)&&
      !Replaced(items[index]));
     foreach(int supportIndex in clothingSupports){
      if(preparing!=null)yield return null;
      var inner=items[supportIndex];
      if(mountedOverArmor&&!IsRigidFit(inner))continue;
      var innerSlots=inner.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
      bool mixed=innerSlots?.Any(canMove=>!canMove)??false;
      bool softInner=inner.Asset.FitType!="rigid"&&(innerSlots?.Any(canMove=>canMove)??inner.Asset.YieldingCloth);
      if(!CanContactInLayerOrder(inner,item)||Replaced(inner))continue;
      var innerSource=inner.Part;
      int index=lower.IndexOf(innerSource);
      if(index<0)continue;
      var outerSource=item.Part;
      bool rigidOuter=IsRigidFit(item),rigidInner=IsRigidFit(inner);
      if(!softInner||rigidOuter){
       var softCover=item.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
       if(!rigidOuter&&!(softCover?.Any(canMove=>canMove)??item.Asset.YieldingCloth))continue;
       bool attachmentOnArmor=rigidInner&&IsWornAttachment(item);
       var covering=attachmentOnArmor?outerSource:CapeCollarCoverage59.PlaceShoulders(outerSource,innerSource,baseBody,
        sizeOverRigidSupport:rigidInner&&!rigidOuter);
       // This is assembly, before the inner slot yields or any draw geometry
       // is cropped. Cloth may settle over rigid support while keeping its hem.
       if(!rigidOuter){
         if(!attachmentOnArmor&&(rigidInner||item.Variant=="base"))
          covering=CapeCollarCoverage59.FitCoveringLayer(covering,innerSource,softCover,rigidSupport:rigidInner);
         if(attachmentOnArmor){
          // These are the placed attachment and the solved support of this exact assembly.
          if(menu!=null&&(softCover==null||softCover.Length==covering.Topology.Length)){
           menu.Stage(covering,innerSource,softCover);
           yield return null;
           covering=menu.InstallContact();
          }else if(preparing!=null){
           var placed=covering;
           if(CapeCollarCoverage59.TryGetStrap(placed,innerSource,softCover,out var known))covering=known;
           else{
            preparing.Stage(placed,innerSource,softCover);
            yield return null;
            covering=preparing.InstallContact();
           }
          }else covering=CapeCollarCoverage59.FitExternalStrap(covering,innerSource,softCover);
         }
        }
       if(ReferenceEquals(covering,outerSource))continue;
       if(attachmentOnArmor&&menu!=null){
        menu.StageLining(outerSource,covering);
        yield return null;
        covering=menu.InstallContact();
       }else if(attachmentOnArmor&&preparing!=null){
        if(CapeCollarCoverage59.TryGetLining(outerSource,covering,out var knownLining))covering=knownLining;
        else{
         preparing.StageLining(outerSource,covering);
         yield return null;
         covering=preparing.InstallContact();
        }
       }else covering=attachmentOnArmor?CapeCollarCoverage59.ReadStrapLining(outerSource,covering):
        CapeCollarCoverage59.KeepLiningInside(outerSource,covering);
       item.Part=covering;
       downedParts.AddOrUpdate(covering,downedParts.TryGetValue(outerSource,out var downedOuter)?downedOuter:outerSource);
       if(item.Variant=="base")item.Variant="shared-outer-contact";
       envelopes[i]=TailEnvelope(covering,item.CoveredTailRoot,item.SurfaceDefinitions);
       if(FollowsBreast(outerSource))breastParts.TryAdd(covering,breastMotionMarker);
       continue;
      }
      if(inner.Variant=="automatic"||downedParts.TryGetValue(inner.Part,out _))continue;

      // Keep an already solved cover as the starting surface for residual contact.
      if(item.Variant!="base"||inner.Variant is not ("base" or "shared-body-contact" or "shared-outer-contact")){
       var corrected=CapeCollarCoverage59.SettleCoveredPair(innerSource,outerSource,body,baseBody,mixed?innerSlots:null);
       if(!ReferenceEquals(corrected,innerSource)){
        lower[index]=corrected;inner.Part=corrected;
        envelopes[supportIndex]=TailEnvelope(corrected,inner.CoveredTailRoot,inner.SurfaceDefinitions);
        if(FollowsBreast(innerSource))breastParts.TryAdd(corrected,breastMotionMarker);
       }
       // Correct only measured residual contact on flexible cloth faces.
       var selectedFlexible=item.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
       if(item.Asset.FitType!="rigid"&&(selectedFlexible?.Any(canMove=>canMove)??item.Asset.YieldingCloth)){
        var coveredOuter=CapeCollarCoverage59.FitResidualCover(outerSource,outerSource,corrected,selectedFlexible);
        if(!ReferenceEquals(outerSource,coveredOuter)){
         item.Part=coveredOuter;
         envelopes[i]=TailEnvelope(coveredOuter,item.CoveredTailRoot,item.SurfaceDefinitions);
         if(FollowsBreast(outerSource))breastParts.TryAdd(coveredOuter,breastMotionMarker);
        }
       }
       continue;
      }
      var initial=innerSource;
      if(!IsWornAttachment(item)&&FullyOpaqueCover(item,recognizeMaterialMasks:true))
       initial=CapeCollarCoverage59.FitLowerLip(innerSource,outerSource,baseBody,innerSource,mixed?innerSlots:null,placementOnly:true);
      if(!ReferenceEquals(initial,innerSource))(drapePlacements??=new())[(supportIndex,i)]=initial;
      var fitted=CapeCollarCoverage59.FitCoveredUnderlayer(initial,outerSource,body,baseBody,mixed?innerSlots:null);
      if(!ReferenceEquals(innerSource,fitted)){
       lower[index]=fitted;
       inner.Part=fitted;
       inner.Variant="shared-body-contact";
       envelopes[supportIndex]=TailEnvelope(fitted,inner.CoveredTailRoot,inner.SurfaceDefinitions);
       if(FollowsBreast(innerSource))breastParts.TryAdd(fitted,breastMotionMarker);
      }
      var flexible=item.SurfaceDefinitions?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
      if(!(flexible?.Any(canMove=>canMove)??item.Asset.YieldingCloth))continue;
      // Keep the attachment shell for measured residual contact before the free-edge pass.
      var outerFit=IsWornAttachment(item)||attachmentSupports[i]?
       outerSource:CapeCollarCoverage59.FitCoveringLayer(outerSource,fitted,flexible);
      var settled=CapeCollarCoverage59.SettleCoveredPair(fitted,outerFit,body,baseBody,mixed?innerSlots:null,initial);
      if(!ReferenceEquals(settled,fitted)){
       lower[index]=settled;
       inner.Part=settled;
       inner.Variant="shared-body-contact";
       envelopes[supportIndex]=TailEnvelope(settled,inner.CoveredTailRoot,inner.SurfaceDefinitions);
       if(FollowsBreast(innerSource))breastParts.TryAdd(settled,breastMotionMarker);
      }
      outerFit=CapeCollarCoverage59.FitResidualCover(outerFit,outerSource,settled,flexible);
      var lipFit=CapeCollarCoverage59.FitLowerLip(settled,outerFit,baseBody,initial,mixed?innerSlots:null,
       sizeAlreadyPlaced:!ReferenceEquals(initial,innerSource));
      // Solve contact using both settled surfaces. Ordering corrections at
      // commit cannot invalidate a previous contact stage or its cache.
      outerFit=CapeCollarCoverage59.ProtectCommittedSheetOrder(outerSource,outerFit);
      lipFit=CapeCollarCoverage59.ProtectCommittedSheetOrder(initial,lipFit,outerFit);
      lipFit=CapeCollarCoverage59.KeepProjectedClothOrder(initial,lipFit,outerFit,baseBody,mixed?innerSlots:null,flexible);
      if(!ReferenceEquals(lipFit,settled)){
       lower[index]=lipFit;
       inner.Part=lipFit;
       inner.Variant="shared-body-contact";
       envelopes[supportIndex]=TailEnvelope(lipFit,inner.CoveredTailRoot,inner.SurfaceDefinitions);
       if(FollowsBreast(innerSource))breastParts.TryAdd(lipFit,breastMotionMarker);
      }
      if(ReferenceEquals(outerSource,outerFit))continue;
      item.Part=outerFit;
      item.Variant="shared-outer-contact";
      envelopes[i]=TailEnvelope(outerFit,item.CoveredTailRoot,item.SurfaceDefinitions);
      if(FollowsBreast(outerSource))breastParts.TryAdd(outerFit,breastMotionMarker);
     }
    }
    if(row.Supports(item.Part)){lower.Add(item.Part);if(item.Part?.anchor=="body")clothingSupports?.Add(i);}
   }
   if(preparing!=null)yield break;
   if(menu!=null&&finalKey==null){
    if(needsHair)menu.RequireLiveHead();else menu.RejectAssembly();
    yield break;
   }
   foreach(var row in selection.Rows)if(row.Generic&&items[row.Index].Part!=null&&items[row.Index].Variant!="automatic")
    items[row.Index].Variant="automatic-base-"+items[row.Index].Variant;
   if(!state.WaitingForFit&&!state.AutoFailure&&!workerAssemble)foreach(var item in items)if(item.Part?.anchor=="head"){
    var style=item.Apparel==null?item.Definition.defName:state.Replacements.GetValueOrDefault(item.Apparel,item.Definition.defName);
    Part standing,downed;
    bool fitted=fitHair!=null&&HeadwearRuntime59.NeedsHairForFinal(style)?
     HeadwearRuntime59.TryFitForFinal(fitHair,shape,style,item.Part,body,lower.ToArray(),out standing,out downed,out item.SoftHair):
     HeadwearRuntime59.TryFit(p,style,item.Part,body,lower.ToArray(),out standing,out downed);
    if(!fitted){state.AutoFailure=true;state.FailedItem=item.Apparel;break;}
    if(HeadwearRuntime59.HasBodyDrape(style,shape))
     item.VeilMotion=new(standing,body,lower,items.Where(i=>IsWornAttachment(i)&&i.Part!=null)
      .Select(i=>i.Part).ToArray());
    item.Part=standing;if(downed!=null)downedParts.AddOrUpdate(standing,downed);
   }
   if(clothingSupports!=null&&!state.WaitingForFit&&!state.AutoFailure){
    var beforeReconciliation=items.Select(piece=>piece.Part).ToArray();
    var committedCovers=new List<Part>[items.Length];
    foreach(var upperRow in selection.Ordered.Reverse()){
     var cover=items[upperRow.Index];
     if(cover.Part?.anchor!="body"||cover.Asset.Mount!=null||Replaced(cover)||
       !FullyOpaqueCover(cover,recognizeMaterialMasks:true))continue;
     foreach(int belowIndex in clothingSupports){
      var below=items[belowIndex];var current=below.Part;
      if(!CanContactInLayerOrder(below,cover)||Replaced(below))continue;
      Part fit=current;
      var surfaces=below.SurfaceDefinitions;
      var panels=AutomaticClothingFit59.PanelGroups(below.Definition.defName,shape,current);
      bool rigid=IsRigidFit(below);
      if(rigid&&IsWornAttachment(cover))continue;
      if(panels!=null||rigid){
       // Keep the installed silhouette when cloth encloses a rigid panel.
       // After outer fitting, correct only the remaining enclosed contacts.
       fit=IsRigidFit(cover)?CapeCollarCoverage59.FitPanelsUnderCloth(current,cover.Part,body,panels):
        CapeCollarCoverage59.FitCoveredPanelResidual(current,cover.Part,baseBody);
      }else{
       var soft=surfaces?.Select(surface=>OpaqueCloth(surface.material)&&surface.opacity==1).ToArray();
       if(!(soft?.Any(x=>x)??below.Asset.YieldingCloth))continue;
       // Use the actual initial drape of this layer pair. Resetting its
       // reference to the earlier unsized cloth can reopen the fitted hem.
       var reference=drapePlacements?.GetValueOrDefault((belowIndex,upperRow.Index))??below.PreContactPart;
       fit=CapeCollarCoverage59.SettleCoveredPair(current,cover.Part,body,baseBody,soft,reference);
        if(IsRigidFit(cover)&&FullyOpaqueCover(cover,recognizeMaterialMasks:true))
         fit=CapeCollarCoverage59.ResolveRigidFootprints(fit,cover.Part,baseBody,soft);
      }
      if(panels==null&&!rigid){
       var earlier=committedCovers[belowIndex];
       if(earlier!=null&&!ReferenceEquals(fit,current))
        fit=CapeCollarCoverage59.PreserveCommittedCoverage(current,fit,earlier);
       if(FullyOpaqueCover(cover))
        (committedCovers[belowIndex]??=new()).Add(cover.Part);
      }
      if(ReferenceEquals(fit,current))continue;
      int index=lower.IndexOf(current);if(index>=0)lower[index]=fit;
      below.Part=fit;envelopes[belowIndex]=TailEnvelope(fit,below.CoveredTailRoot,below.SurfaceDefinitions);
      if(downedParts.TryGetValue(current,out var downed))downedParts.AddOrUpdate(fit,downed);
      if(FollowsBreast(current))breastParts.TryAdd(fit,breastMotionMarker);
     }
    }
    foreach(var upperRow in selection.Ordered){
     int upperIndex=upperRow.Index;
     var upper=items[upperIndex];
     if(!clothingSupports.Contains(upperIndex)||(!IsWornAttachment(upper)&&!attachmentSupports[upperIndex])||
        upper.Asset.Mount!=null||IsRigidFit(upper)||Replaced(upper))continue;
     var flexible=upper.SurfaceDefinitions?.Select(s=>s.opacity==1&&OpaqueCloth(s.material)).ToArray();
     if(!(flexible?.Any(x=>x)??(upper.Asset.YieldingCloth||upper.Asset.FitType=="cloth")))continue;
     var supporters=clothingSupports.Where(index=>CanContactInLayerOrder(items[index],upper)&&
       !Replaced(items[index])).ToArray();
     if(!supporters.Any(index=>!ReferenceEquals(beforeReconciliation[index],items[index].Part)))continue;
     var committed=upper.Part;
     var supports=supporters.Select(index=>items[index].Part).ToArray();
     var placed=IsWornAttachment(upper)?CapeCollarCoverage59.FitAttachmentSupport(committed,supports,flexible):committed;
     var refreshed=CapeCollarCoverage59.SettleOuter(placed,committed,supports,flexible,exactResidual:true);
     if(ReferenceEquals(refreshed,committed))continue;
     int slot=lower.IndexOf(committed);
     if(slot>=0)lower[slot]=refreshed;
     upper.Part=refreshed;envelopes[upperIndex]=TailEnvelope(refreshed,upper.CoveredTailRoot,upper.SurfaceDefinitions);
     if(downedParts.TryGetValue(committed,out var downed))downedParts.AddOrUpdate(refreshed,downed);
     if(FollowsBreast(committed))breastParts.TryAdd(refreshed,breastMotionMarker);
    }
   }
   if(clothingSupports!=null&&!state.WaitingForFit&&!state.AutoFailure)FitCrownContacts(state,items,body,baseBody,lower,envelopes);
   // Hands, contact and visible skin all use the same selected body proxy.
   state.Hands=null;
   if(!state.WaitingForFit&&!state.AutoFailure&&!baby){
    var handSize=baseBody.CachedBounds.size;float handRadius=HandPoses.RadiusFor(baseBody); // Clothing proxies never size the hands.
    if(state.Box!=null)lower.Add(CartonShell(shape));
    state.Hands=HandPlacement.Build(body,lower,items.Any(i=>i.Asset.FoldedHands),handRadius,handSize);
   }
   if(clothingSupports!=null&&!state.WaitingForFit&&!state.AutoFailure){
    foreach(var below in items){
     if(below.Part?.anchor!="body"||below.Asset.Mount!=null||Replaced(below))continue;
     // Clipping is a visual fallback after deformation. An opaque rigid
     // material is eligible only where the same existing footprint proof
     // establishes cover. Its installed part and panel pose are retained.
     var solid=below.SurfaceDefinitions?.Select(s=>(OpaqueCloth(s.material)||s.material=="metal")&&s.opacity==1).ToArray();
     if(!(solid?.Any(x=>x)??(below.Asset.YieldingCloth||below.Asset.FitType=="rigid")))continue;
     var visible=below.Part;
     foreach(var cover in items){
      if(ReferenceEquals(cover,below)||cover.Part?.anchor!="body"||cover.Asset.Mount!=null||
         Replaced(cover)||!CanContactInLayerOrder(below,cover)||
          IsRigidFit(below)&&IsWornAttachment(cover))continue;
      var opaque=cover.SurfaceDefinitions?.Select(s=>s.opacity==1&&
       (OpaqueCloth(s.material)||s.material=="metal")).ToArray();
      if(!(opaque?.Any(x=>x)??cover.Asset.YieldingCloth))continue;
      visible=CapeCollarCoverage59.CropCoveredDraw(visible,cover.Part,solid,opaque);
     }
     // Standing adult crown geometry shares this body frame. Other postures
     // and child head transforms cannot reuse its face-coverage proof.
     if(!baby&&!child)
      visible=CropUnderCrown(visible,below,items,state,solid);
     if(!ReferenceEquals(visible,below.Part))below.CoveredDrawPart=visible;
    }
    if(state.Box==null&&state.Replacements.Count==0&&!baby)CloseHiddenDrawRegions(child,items);
   }
   if(menu!=null){
    if(!state.AutoFailure&&!state.WaitingForFit&&FinalGeometry.Capture(selection,shape,baseBody,items,envelopes,state.Hands) is {} graph){
     // Verified sidecars survive a pause independently. The complete outfit is the last commit.
     foreach(var work in menu.VerifyDrawReady(graph,shape,baseBody,finalKey))yield return work;
     if(menu.DrawReady){
      menu.StageFinal(finalKey,graph);
      yield return null;
      menu.FinishFinalWrite();
     }
    }else menu.RejectAssembly();
    yield break;
   }
   if(workerAssemble){
    state.Items=items;
    state.Envelopes=envelopes;
    yield break;
   }
   BindFinalWearer(p,state,items,envelopes,shape);
   if(finalKey!=null&&ordinary&&!state.AutoFailure&&!state.WaitingForFit&&!state.Predicting&&state.PrivateFitChanged==null){
    RememberCompletedOutfit(CaptureCompletedOutfit(finalKey,ClothingFitCache59.Store.ContactGeneration,
     shape,state.WearingBodyAsset,items,envelopes,state.Hands,"resident"));
   }
 }
 static void BindFinalWearer(Pawn p,Outfit state,Item[] items,GarmentEnvelope59[] envelopes,string shape){
   state.MountedItems=items.Where(item=>item.Asset.Mount!=null&&item.Part!=null).OrderBy(item=>item.Apparel.thingIDNumber).ToArray();
   state.StowedMounts=state.MountedItems
    .Select(item=>new WornMount(item.Apparel,item.Asset.Mount.StowedPose,
     item.MountPoints??item.Asset.Mount.StowedVertices(item.Part))).ToArray();
   state.Items=items;state.HasHeadgear=items.Any(i=>i.Part?.anchor=="head");state.Envelopes=envelopes.Where(e=>e!=null).ToArray();state.Shape=shape;state.Hair=p.story?.hairDef?.defName;
    state.AgeYears=p.ageTracker?.AgeBiologicalYears??0;state.Gender=p.gender;
 }
 public static bool CanDraw(Pawn p){if(!Scoped(p)||p.apparel==null)return true;var outfit=Get(p);return outfit.WaitingForFit||outfit.Items.All(i=>i.Part!=null);}
  const string RejectedOriginalVariant="fit-rejected-original";
  static bool ShowOriginalOnFitRejection=>PlaybackMod.Preferences?.ShowOriginalOnFitRejection==true;
  static bool FiniteAppearanceRejection(AutomaticClothingFit59.Result fit)=>
   float.IsFinite(fit.MaxMove)&&float.IsFinite(fit.MaxStretch)&&fit.Reason is
   ("cloth shape budget exceeded" or "cloth turnover" or "cloth intersection remains" or
    "rigid movement budget exceeded" or "final orientation introduces contact" or "local foldover" or "shape budget exceeded");
  static bool DrawableOriginal(Item item,Part source){
   if(source?.mesh==null||item.Asset.Outline==null||source.basis==null||source.normals==null||source.basis.Length==0||
      source.basis.Length!=source.mesh.vertexCount||source.normals.Length!=source.basis.Length||
      !source.basis.All(Finite)||!source.normals.All(Finite))return false;
   var uv=source.mesh.uv;
   if(uv==null||uv.Length!=source.basis.Length||!uv.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)))return false;
   var faces=source.Topology;
   if(faces==null||faces.Length==0||faces.Length!=source.mesh.subMeshCount||
      faces.Length!=(item.MaterialSlots?.Length??1)||source.materialIds?.Length!=faces.Length||
      (item.SurfaceDefinitions!=null&&(item.SurfaceDefinitions.Length!=faces.Length||item.SurfaceDefinitions.Any(d=>d==null)))||
      (item.MaterialSlots==null?item.Surface==null:item.MaterialSlots.Any(m=>m==null)))return false;
   bool hasArea=false;
   foreach(var face in faces){
    if(face==null||face.Length%3!=0||face.Any(i=>(uint)i>=(uint)source.basis.Length))return false;
    for(int i=0;i<face.Length;i+=3){
     var cross=Vector3.Cross(source.basis[face[i+1]]-source.basis[face[i]],source.basis[face[i+2]]-source.basis[face[i]]);
     if(!Finite(cross))return false;
     hasArea|=cross.sqrMagnitude>1e-14f;
    }
   }
   return hasArea;
   static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
  }
 // Called after CanDraw has validated the complete outfit.
 public static bool HeadgearAdapted(Pawn p)=>Enabled&&p.apparel!=null&&Get(p).HasHeadgear;
 internal static Part WornHeadwearPart(Pawn pawn,Apparel item,bool legacyRigid,out ulong opaqueRigidSlots){
  opaqueRigidSlots=0;
  foreach(var draw in Get(pawn).Items){
   if(!ReferenceEquals(draw.Apparel,item)||draw.Part==null)continue;
   var shell=HeadShell(draw,item.def,legacyRigid,out opaqueRigidSlots,out bool candidate);
   if(candidate)return shell;
  }
  return null;
 }
 static Part HeadShell(Item draw,ThingDef def,bool legacyRigid,out ulong opaqueRigidSlots,out bool candidate,Part lastDrawn=null){
  opaqueRigidSlots=0;
  // A body-bound hood can occupy the crown. Use its fitted contact mesh in
  // the head solver without submitting or transforming the garment twice.
  bool spansHead=draw.Part.anchor=="body"&&def.apparel.layers.Contains(ApparelLayerDefOf.Overhead)&&
   def.apparel.bodyPartGroups.Any(group=>group==BodyPartGroupDefOf.UpperHead||group==BodyPartGroupDefOf.FullHead);
  candidate=draw.Part.anchor=="head"||spansHead;
  if(!candidate)return null;
  var part=draw.CrownRegion??lastDrawn??draw.DrawnPart??draw.Part;
  if(part.Topology.Length>64)return null;
  bool fullRigid=IsRigidFit(draw);
  for(int slot=0;slot<part.Topology.Length;slot++){
   var declared=draw.SurfaceDefinitions;
   string material=declared!=null&&slot<declared.Length?declared[slot].material:null;
   bool clothSurface=material!=null&&OpaqueCloth(material);
   bool genericCloth=draw.Asset.BaseModel!=null&&clothSurface&&(spansHead||draw.Part.anchor=="head");
   if(!genericCloth&&(clothSurface||!(fullRigid||material=="metal"||legacyRigid&&material==null)))continue;
   var drawn=draw.MaterialSlots!=null&&slot<draw.MaterialSlots.Length?draw.MaterialSlots[slot]:draw.Surface;
   if(part.Topology[slot].Length!=0&&IsOpaqueCoverMaterial(drawn,true))opaqueRigidSlots|=1UL<<slot;
  }
  return opaqueRigidSlots!=0?part:null;
 }
 // These callers already checked scope and apparel. Use the same outfit for
 // the native-card decision and its 3D data within this call.
 static Outfit GetForFigure(Pawn p){
  var outfit=Get(p);
  return UnityData.IsInMainThread&&outfit.Native!=null?null:outfit;
 }
 internal static GarmentEnvelope59[] FigureEnvelopes(Pawn p)=>
  Scoped(p)&&p.apparel!=null&&GetForFigure(p) is {} outfit?outfit.Envelopes:Array.Empty<GarmentEnvelope59>();
 public static GarmentEnvelope59[] TailEnvelopes(Pawn p)=>FigureEnvelopes(p);
 public static HandPlacement.Result HandPlacementFor(Pawn p)=>Enabled&&p.apparel!=null?Get(p).Hands:null;
 public static bool PreviousBakeReady(Pawn p){var o=Get(p);return o.Items.Length>0&&o.Items.All(i=>i.Asset.BeforeSurfaces.ContainsKey(o.Shape));}
 // A shared, precomputed wearing proxy. No skin deformation or ray casting is
 // performed per frame; removing the garment immediately returns the original.
 public static Part BodyFor(Pawn pawn,Part original){
  if(!Scoped(pawn)||pawn.apparel==null||!original.mesh.name.StartsWith("Body53_")||GetForFigure(pawn) is not {} outfit)return original;
  var body=ResolvedBody(outfit,original,out var assetFile);
  if(assetFile!=null&&body.module==null){
   body.module=original.module;
   NeckPose53.RegisterClothing(body,assetFile);
  }
  return body;
 }
 static Part ResolvedBody(Outfit outfit,Part original,out string assetFile){
  assetFile=null;
  if(outfit.Box!=null){
   if(!compressed.TryGetValue(outfit.Shape,out var pressed))return original;
   if(pressed.module==null)assetFile=Path.Combine(PlaybackMod.Pack.RootDir,"ClothingAssets59/Carton/carton-body-"+outfit.Shape+".bin");
   return pressed;
  }
  if(outfit.WearingBodyAsset?.WornBodies.TryGetValue(outfit.Shape,out var body)==true){
   if(body.module==null)assetFile=outfit.WearingBodyAsset.BodyFiles[outfit.Shape];
   return body;
  }
  return original;
 }
 static Part DrawPosePart(Item item,bool lyingOrCrawling,bool tucked,bool authoredDownedBody){
  var selected=lyingOrCrawling?item.PreContactPart??item.Part:item.Part;
  if(!tucked)return selected;
  if(downedParts.TryGetValue(selected,out var downed))return downed;
  // With common body motion, retain the solved overlap. If another garment
  // has authored ground geometry, preserve the source combination instead.
  return selected.anchor=="body"&&!authoredDownedBody?item.Part:selected;
 }
 // Choose the final post-fit surface only after pose and external mesh overrides are known.
 static Part FinalCoverage(Item item,Part pose,bool noMeshOverride,bool bodyShown,bool down,bool carried){
  if(!bodyShown||!ReferenceEquals(pose,item.Part))return null;
  var covered=noMeshOverride&&!down?item.CoveredDrawPart:null;
  if((item.ClosedStandingDrawPart!=null||item.ClosedOtherPoseDrawPart!=null)&&!carried&&!ReviewPreviousBake&&(OutlineReviewMode==0||OutlineReviewMode==1)&&
     PlaybackMod.OutlineScale<=1f&&PlaybackMod.HairOutlineMaxWidth<=.016f){
   var closed=down?item.ClosedOtherPoseDrawPart:item.ClosedStandingDrawPart;
   if(closed!=null)return closed;
  }
  return covered;
 }
 static Mesh FinalGarmentMesh(Item item,Part pose,Mesh meshOverride,bool shown,bool down,bool carried,out Part covered){
  covered=FinalCoverage(item,pose,meshOverride==null,shown,down,carried);
  if(covered!=null){covered.EnsureMesh();return covered.mesh;}
  if(meshOverride!=null)return meshOverride;
  pose.EnsureMesh();
  return pose.mesh;
 }
 static bool DrawOutlineSlot(Item item,int sub)=>PlaybackMod.ShowCharacterOutline&&OutlineReviewMode!=1&&
  (item.SurfaceDefinitions==null||item.SurfaceDefinitions[sub].outline);
 static Material SlotMaterial(Item item,int sub,Material fallback)=>item.MaterialSlots==null?fallback:item.MaterialSlots[sub];
 public static void Draw(FigureFrame f,Matrix4x4 root){
  if(!Enabled||f.Pawn.apparel==null||Fallback(f.Pawn))return;
  var outfit=Get(f.Pawn);
  outfit.LastDrawFrame=Time.frameCount;
  if(outfit.ProvisionalKey!=null)EnsureProvisionalQueued(f.Pawn,outfit);
  if(outfit.Box!=null)DrawCarton(f,root,outfit);
  bool tucked=PlaybackMod.GroundHeadAllowed(f)&&f.Lying&&!f.Crawling&&f.Pawn.Downed;
  bool authoredDownedBody=tucked&&Array.Exists(outfit.Items,item=>{
   var source=item.PreContactPart??item.Part;
   return source?.anchor=="body"&&downedParts.TryGetValue(source,out var downed)&&!ReferenceEquals(source,downed);
  });
  foreach(var item in outfit.DrawItems){
   if(item.Part==null)continue;var colour=item.Apparel.DrawColor;
   if(item.Variant!=RejectedOriginalVariant)LooseApparel59.Remember(f,item.Apparel,outfit.Shape,item.PreContactPart??item.Part);
   var part=DrawPosePart(item,f.Lying||f.Crawling,tucked,authoredDownedBody);
   item.DrawnPart=part;
   bool head=part.anchor=="head";
   // HeadgearShown describes the native hat model; EyeCover has its own face visibility.
   if(head?f.HeadHidden||(item.Apparel.def.apparel.layers.Contains(ApparelLayerDefOf.Overhead)?!f.HeadgearShown:f.FaceHidden):!BedRest.BodyUnderCover(f))continue;
   if(!head&&!f.BodyShown&&item.Asset.Mount!=null)continue;
   var drawMesh=!head&&!f.BodyShown?BedRest.CollarMesh(f.Pawn,part):null;
   if(!head&&!f.BodyShown&&drawMesh==null)continue;
   var matrix=root;
   if(head){
    var headPose=PlaybackMod.HeadPose(f);matrix*=headPose*HeadwearRuntime59.Placement(f.Pawn,part);
    if(item.VeilMotion!=null)part=item.VeilMotion.Draw(headPose,PlaybackMod.LastHeadPitch);
   }
   var mount=item.Asset.Mount;bool equipmentHeld=false;
   if(mount!=null){
    if(!mount.Pose(f,item,root,out matrix,out equipmentHeld,out _))continue;
   }
   drawMesh=FinalGarmentMesh(item,part,drawMesh,f.BodyShown,f.Lying||f.Crawling,f.Carried,out var masked);
   bool drawMasked=masked!=null;
   if(drawMasked)item.DrawnPart=masked;
   if(item.CrownRegion!=null&&f.BodyShown&&!f.HeadHidden){
    part=AssembleRegions(masked??part,item.CrownRegion,PlaybackMod.HeadPose(f));
    item.DrawnPart=part;drawMesh=part.mesh;drawMasked=true;
   }
   if(!item.Tinted||item.Colour!=colour){item.Colour=colour;item.Tinted=true;item.Block.SetVector("_HairTone",new Vector4(colour.r,colour.g,colour.b,1));item.Ink.SetColor("_Color",OutlineColour(colour));}
   float width=Mathf.Clamp(2f*Find.CameraDriver.RootSize/Math.Max(1,Screen.height)*PlaybackMod.HairOutlinePixels,.0023f,PlaybackMod.HairOutlineMaxWidth)*PlaybackMod.OutlineScale;
   var outline=item.Asset.Outline;outline.SetFloat("_Width",width);
   // Reviewed near/far on Nun, Frill and Plate: retreat scales with hull width.
   outline.SetFloat("_DepthPush",OutlineReviewMode==7?.10f:OutlineReviewMode==8?.18f:Mathf.Clamp(width*12f,.03f,.18f));
   if(OutlineReviewMode==2)item.Ink.SetColor("_Color",Color.magenta);
   var surface=ReviewPreviousBake&&item.Asset.BeforeSurfaces.TryGetValue(outfit.Shape,out var previous)?previous:item.Surface;
   if(OutlineReviewMode==4){item.Block.SetFloat("_HasTexture",0);item.Block.SetFloat("_RecolorKind",0);item.Block.SetFloat("_Unlit",1);item.Block.SetColor("_Color",new Color(.6f,.6f,.6f,1));}
   if(OutlineReviewMode==5)item.Block.SetFloat("_Unlit",1);
   for(int sub=0;sub<(item.MaterialSlots?.Length??1);sub++){
    if(mount!=null&&!mount.ShowsSlot(equipmentHeld,sub))continue;
    if(drawMasked&&drawMesh.GetIndexCount(sub)==0)continue;
    if(DrawOutlineSlot(item,sub)){
     if(mount!=null)DrawMountedPart(drawMesh,matrix,outline,sub,item.Ink);
     else ElasticMotion52.Draw(drawMesh,matrix,BreastMotion54.MaterialFor(part,outline,true),0,null,sub,BreastMotion54.Properties(part,item.Ink));
    }
    var selected=SlotMaterial(item,sub,surface);
    if(OutlineReviewMode==6&&item.SurfaceDefinitions?[sub].material=="nylon-cloth")selected=GarmentSurface59.OpaqueReview;
    if(OutlineReviewMode==9)item.Block.SetTexture("_ArtControl",selected.GetFloat("_RecolorKind")==6.1f?Texture2D.grayTexture:selected.GetTexture("_ArtControl")??Texture2D.whiteTexture);
    if(OutlineReviewMode==10){float kind=selected.GetFloat("_RecolorKind");item.Block.SetFloat("_RecolorKind",kind==6.1f?6:kind);}
    if(OutlineReviewMode==13){float kind=selected.GetFloat("_RecolorKind");item.Block.SetFloat("_RecolorKind",kind==4.35f?4:kind);} // Same-atlas old cloth control, preserving other slots.
    if(OutlineReviewMode==12&&item.Apparel.def.defName=="RK_Backpack")item.Block.SetFloat("_RecolorKind",4);
    if(mount!=null)DrawMountedPart(drawMesh,matrix,selected,sub,item.Block);
    else ElasticMotion52.Draw(drawMesh,matrix,GarmentSurface59.ContactFor(part,sub,BreastMotion54.MaterialFor(part,selected,false)),0,null,sub,BreastMotion54.Properties(part,item.Block));
    Draws++;DrawByPawn[f.Pawn.thingIDNumber]=DrawByPawn.GetValueOrDefault(f.Pawn.thingIDNumber)+1;
   }
   if(equipmentHeld)mount.DrawEmblem(f.Pawn,matrix);
  }
 }
 // Same darkened base-colour rule as the accepted hair outline; garment tint
 // belongs to the actual apparel Thing, not the pawn's hair/favourite colour.
 public static Color OutlineColour(Color c)=>new(.02f+c.r*.22f,.015f+c.g*.22f,.015f+c.b*.22f,1);
 public static string SelectedVariant(Pawn p,string def){
  var state=Get(p);var drawn=state.DrawItems.FirstOrDefault(i=>i.Apparel.def.defName==def);
  if(drawn!=null)return drawn.Variant;
  if(state.Box?.def.defName==def)return "carton-print";
  if(state.Omitted.Keys.Any(a=>a.def.defName==def))return "omitted";
  return p.apparel.WornApparel.Any(a=>a.def.defName==def)?"hidden":"absent";
 }
 // Review-only transitions must discard cached texture, tint and outline overrides.
 public static void ResetReviewProperties(Pawn p){foreach(var item in Get(p).DrawItems){item.Block.Clear();item.Ink.Clear();item.Tinted=false;}}
 public static Part ReviewPart(Pawn p,string def)=>Get(p).DrawItems.FirstOrDefault(i=>i.Apparel.def.defName==def)?.Part;
 internal static object VeilEvidence(Pawn p){
  var s=Get(p).Items.FirstOrDefault(i=>i.VeilMotion!=null)?.VeilMotion;
  return s==null?null:new{s.Updates,s.ContactBuilds,s.Neutral,corrected=s.Neutral?0:s.Corrected,maxCorrection=s.Neutral?0:s.MaxCorrection,s.PeakDisplacement,s.Lift,headPitch=PlaybackMod.LastHeadPitch,active=VeilContact59.ActiveCount,sharedFits=VeilContact59.FitCount,upload=VeilContact59.UploadPath};
 }
 public static Part ReviewDrawnPart(Pawn p,string def){
  var item=Get(p).DrawItems.FirstOrDefault(i=>i.Apparel.def.defName==def);return item?.VeilMotion?.Shown??item?.DrawnPart;
 }
 public static object ReviewSurfaces(Pawn p,string def){var item=Get(p).Items.FirstOrDefault(i=>i.Apparel.def.defName==def);if(item==null)return Array.Empty<object>();return (item.MaterialSlots??new[]{item.Surface}).Select((m,i)=>new{slot=i,material=m.name,shader=m.shader.name,texture=m.mainTexture?.name,kind=m.GetFloat("_RecolorKind"),control=m.GetTexture("_ArtControl")?.name,mainSampling=m.mainTexture is Texture2D t?new{t.width,t.height,t.mipmapCount,filter=t.filterMode.ToString(),t.anisoLevel,gpuFormat=t.GpuTexture?.GetType().GetProperty("Format").GetValue(t.GpuTexture)?.ToString()}:null,controlSampling=m.GetTexture("_ArtControl") is Texture2D c?new{c.width,c.height,c.mipmapCount,filter=c.filterMode.ToString(),c.anisoLevel,gpuFormat=c.GpuTexture?.GetType().GetProperty("Format").GetValue(c.GpuTexture)?.ToString()}:null}).ToArray();}
 // Read the previous real Build without refreshing the outfit or starting any work.
 internal static object ReviewFinalBuild(Pawn pawn)=>pawn==null||!outfits.TryGetValue(pawn,out var state)?null:
  new{pawn=pawn.thingIDNumber,frame=state.LastBuildFrame,key=state.LastFinalKey,route=state.LastFitRoute,
   buildMs=state.LastBuildMs,additionalHeadFit=state.AdditionalHeadFit};
 public static object Snapshot(Pawn p)=>new{fallback=Fallback(p),compatibility=CompatibilitySnapshot(p),shape=BodyProfile53.Read(p).Shape,worn=p.apparel.WornApparel.Select(a=>new{id=a.thingIDNumber,def=a.def.defName,variant=SelectedVariant(p,a.def.defName),fitBasis=Get(p).Items.FirstOrDefault(item=>item.Apparel==a)?.FitBasisId,colour=new[]{a.DrawColor.r,a.DrawColor.g,a.DrawColor.b},outline=new[]{OutlineColour(a.DrawColor).r,OutlineColour(a.DrawColor).g,OutlineColour(a.DrawColor).b}}).ToArray(),pawnDraws=DrawByPawn.GetValueOrDefault(p.thingIDNumber),assetLoads=Loads,outfitBuilds=CacheBuilds,totalDraws=Draws};
}
