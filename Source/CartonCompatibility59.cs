using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

// An addon may identify a decorative torso pin or a full cape whose Def uses
// an unusual body group. Normal shirts, dresses, coats and armour need no entry.
public sealed class CartonCoverage59 : DefModExtension { public bool large; }

static partial class Clothing59 {
 static bool HeadCover(Apparel a)=>a.def.apparel.renderSkipFlags.NotNullAndContains(RenderSkipFlagDefOf.Head)||a.def.apparel.layers.Any(l=>l==ApparelLayerDefOf.Overhead||l==ApparelLayerDefOf.EyeCover)
  ||a.def.apparel.bodyPartGroups.Any(g=>g==BodyPartGroupDefOf.FullHead||g==BodyPartGroupDefOf.UpperHead||g==BodyPartGroupDefOf.Eyes);
 static bool HeadItem(Apparel a)=>!a.def.apparel.bodyPartGroups.Contains(BodyPartGroupDefOf.Torso)&&HeadCover(a);
 static bool LegItem(Apparel a){
  var groups=a.def.apparel.bodyPartGroups;
  return groups.Count>0&&groups.All(g=>g==BodyPartGroupDefOf.Legs||g.defName is "Feet" or "Foot" or "Waist")
    &&groups.Any(g=>g!=null&&g.defName!="Waist");
 }
 static bool Major(Apparel a,Pawn pawn){
  if(HeadItem(a)||LegItem(a))return false;
  if(a.def.GetModExtension<CartonCoverage59>() is { } rule)return rule.large;
  var d=a.def.apparel;
  if(d.layers.Contains(ApparelLayerDefOf.Belt)||PawnRenderUtility.RenderAsPack(a)||a.def.defName=="Apparel_Sash")return false;
  bool torso=d.bodyPartGroups.Contains(BodyPartGroupDefOf.Torso);
  bool cape=d.layers.Contains(ApparelLayerDefOf.Shell)&&d.bodyPartGroups.Any(g=>g.defName=="Shoulders");
  if(!torso&&!cape)return false;
  if(torso&&a.def.thingCategories?.Any(c=>c.defName=="ApparelArmor")==true)return true;
  if(torso&&d.bodyPartGroups.Any(g=>g.defName is "Arms" or "Legs"))return true;
  // Some addon badges use the torso group alone. Compare the actual silhouette
  // in its worn canvas; inventory icons have different framing.
  var art=FrontArt(a,pawn);
  return art.Worn&&art.Area>=0 ? art.Area>=.047f : torso&&d.countsAsClothingForNudity;
 }
 static int Order(Apparel a)=>a.def.apparel.layers.Count==0?0:a.def.apparel.layers.Max(l=>l.drawOrder);

 static string MissingReason(Pawn p,Apparel a,string shape){
  if(MissingFixture)return "test-missing-fit";
  if(!assets.TryGetValue(a.def.defName,out var asset))return RegistrationFailure(a.def.defName);
  asset=ForShape(asset,shape);
  // An optional fit basis is never an admission requirement.
  if(!AutomaticClothingFit59.Has(a.def.defName,shape)&&!asset.Fits.ContainsKey(shape)&&
     (asset.BaseModel==null||asset.BaseModel.anchor!="head"&&BodyVariants53.ReferenceBody(shape)==null))
   return asset.InvalidSurfaceShapes?.Contains(shape)==true?"invalid-shape-surface":"missing-body-fit";
  return HeadwearRuntime59.SupportsItem(p,a)?null:"unsupported-head-combination";
 }
 static string RegistrationFailure(string name)=>unavailableRegistrations.Contains(name)?"invalid-asset-registration":"unregistered";
 static bool MissingModel(string reason)=>reason is "unregistered" or "missing-body-fit" or "missing-selected-mesh" or "test-missing-fit";
 static bool RejectedFit(string reason)=>reason is "fit-rejected"||reason.StartsWith("layer fit rejected:",StringComparison.Ordinal);
 sealed record NativeOutfit(Apparel[] Worn,BodyTypeDef Body,Apparel[] Visible,int Slots,long WearSequence) {
  internal bool Matches(Pawn pawn) {
   var current=pawn.apparel?.WornApparel;
   if(current==null||current.Count!=Worn.Length||pawn.story?.bodyType!=Body||
    Slots!=SharedApparel.Revision()||WearSequence!=SharedApparel.WearRevision(pawn))return false;
   for(int i=0;i<Worn.Length;i++)if(current[i]!=Worn[i])return false;
   return true;
  }
 }
 static bool UseCartonForMissing=>PlaybackMod.Preferences?.UseCartonForMissingApparel??false;
 static bool CartonReady(string shape)=>carton?.mesh!=null&&print?.mesh!=null&&paper!=null&&ink!=null&&
  (shape is not ("Thin" or "HulkChest" or "FatChest")||compressed.ContainsKey(shape));
 static void ResolveAppearance(Pawn p,ApparelVisibility59.Selection selection,string shape,Part baseBody,Outfit state){
  var missing=new Dictionary<Apparel,string>();var original=selection.Visible;
  foreach(var a in selection.Worn)if(!assets.ContainsKey(a.def.defName))missing[a]=RegistrationFailure(a.def.defName);
  state.UseCartonForMissing=UseCartonForMissing;
  state.ShowOriginalOnFitRejection=ShowOriginalOnFitRejection;
  state.RejectedOriginals.Clear();
  state.Replacements.Clear();
  var available=selection.Worn.Where(a=>!missing.ContainsKey(a)).ToList();
  foreach(var a in available)if(MissingReason(p,a,shape) is { } reason)missing[a]=reason;
  IReadOnlyDictionary<Apparel,string> rejectedSlots;
  while(true){
   // Reallocate after a failed fit so losing an unavailable winner does
   // not reserve its slots or leave the next valid garment invisible.
   available=selection.Worn.Where(a=>!missing.ContainsKey(a)).ToList();
   rejectedSlots=SharedApparel.ResolveSlots(p,available);
   var shown=missing.Count==0&&rejectedSlots.Count==0?original.ToList():ApparelVisibility59.Resolve(
    available.Where(a=>!rejectedSlots.ContainsKey(a)).ToList()).Visible;
   // A healthy retained layer still draws alongside the missing garment’s carton.
   state.Box=!state.UseCartonForMissing||!CartonReady(shape)||selection.BedOnly?null:
    original.Where(a=>missing.TryGetValue(a,out var reason)&&MissingModel(reason)&&Major(a,p)).OrderBy(Order).LastOrDefault();
   state.Print=state.Box==null?default:FrontArt(state.Box,p);
   if(state.Box!=null&&(!state.Print.Worn||state.Print.Area<=0)){state.Box=null;state.Print=default;}
   bool retry=false;
   foreach(var a in shown)if(!state.Replacements.ContainsKey(a)&&MissingReason(p,a,shape) is { } reason){missing[a]=reason;retry=true;}
   if(retry)continue;
   Build(p,shown,p.apparel.WornApparel,shape,baseBody,state);
   if(state.WaitingForFit){state.Shown=shown;break;}
   if(state.FailedItem!=null){missing[state.FailedItem]="fit-rejected";continue;}
   if(state.Items.FirstOrDefault(i=>i.Part==null) is { } empty){missing[empty.Apparel]="missing-selected-mesh";continue;}
   state.Shown=shown;break;
  }
  state.Omitted=new Dictionary<Apparel,string>(missing);
  foreach(var rejected in rejectedSlots)state.Omitted[rejected.Key]=rejected.Value;
  state.Source=selection.Visible;state.Fault=MissingFixture;
  state.DrawItems=state.RejectedOriginals.Count==0?state.Items:state.Items.Concat(state.RejectedOriginals).ToArray();
  state.SkippedHead=selection.Worn.Any(a=>HeadCover(a)&&!state.Shown.Contains(a))&&!state.HasHeadgear;
  state.Style=state.Box?.StyleDef;state.PrintPath=state.Box?.WornGraphicPath;state.NativeBody=p.story?.bodyType;
  state.Ear=EarSourceVisibility.Variant(p)??EarSourceVisibility.ExpectedVariant(p);
  state.Sway=new CartonSway();
  // A waiting draft carries the current slot-filtered native snapshot for a first frame
  // without a drawable predecessor. The presentation owner can still retain legal 3D.
  state.Native=state.WaitingForFit||original.Any(a=>a!=state.Box&&!rejectedSlots.ContainsKey(a)&&missing.TryGetValue(a,out var reason)
    &&!RejectedFit(reason)&&reason!="unsupported-head-combination")
    ?new NativeOutfit(p.apparel.WornApparel.ToArray(),p.story?.bodyType,
      ApparelVisibility59.Resolve(selection.Worn.Where(a=>!rejectedSlots.ContainsKey(a)&&
        (!missing.TryGetValue(a,out var why)||!RejectedFit(why)||
         state.RejectedOriginals.Any(item=>item.Apparel==a))).ToList()).Visible.ToArray(),
      SharedApparel.Revision(),SharedApparel.WearRevision(p))
    :null;
  foreach(var kv in state.Omitted)AssetCompatibility.Note("apparel",kv.Key.def.defName,kv.Key==state.Box?"carton":null);
 }
 internal static string RenderedStyle(Pawn p,Apparel a)=>Get(p).Replacements.GetValueOrDefault(a,a.def.defName);
 internal static List<Apparel> RenderedApparel(Pawn p)=>Scoped(p)?Get(p).Shown:ApparelVisibility59.Get(p).Visible;
 // The native card may start building requests on a worker before an outfit
 // has been resolved on the game thread. Retain actual native visibility.
 internal static bool AllowsNativeRequest(Pawn pawn,Apparel item){
  var outfit=Published(pawn);
  if(outfit?.Native is { } native&&native.Matches(pawn))
   return Array.IndexOf(native.Visible,item)>=0;
  return ApparelVisibility59.VisibleNative(pawn,item)&&
   (!Scoped(pawn)||pawn.apparel==null||SharedApparel.SlotFailure(pawn,item,pawn.apparel.WornApparel)==null);
 }
 internal static bool ShowsNativeItem(Pawn p,Apparel a){
  var outfit=Published(p);
  if(outfit?.Native is { } native&&native.Matches(p))
   return Array.IndexOf(native.Visible,a)>=0;
  if(UnityData.IsInMainThread)outfit=Get(p);
  if(outfit==null||outfit.Native!=null)return AllowsNativeRequest(p,a);
  return LiveApparel(p,outfit,a)&&outfit.Shown.Contains(a)&&(!outfit.Frozen||ApparelVisibility59.VisibleNative(p,a));
 }
 static bool ShowWornExtras(Apparel __instance)=>!Api.Dev.View3DActive||__instance.Wearer is not { } pawn||
  !Scoped(pawn)||ShowsNativeItem(pawn,__instance);
 static void PatchWornExtras(HarmonyLib.Harmony harmony){
  var methods=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel)
   .Select(d=>HarmonyLib.AccessTools.Method(d.thingClass,nameof(Apparel.DrawWornExtras)).DeclaringType).Distinct()
   .Select(type=>HarmonyLib.AccessTools.DeclaredMethod(type,nameof(Apparel.DrawWornExtras)));
  var prefix=new HarmonyLib.HarmonyMethod(typeof(Clothing59),nameof(ShowWornExtras));
  foreach(var method in methods)harmony.Patch(method,prefix:prefix);
 }
 internal static bool SkipsHead(Pawn p)=>Scoped(p)&&p.apparel!=null&&Get(p).SkippedHead;
 readonly record struct PrintArt(Texture2D Tex,string Source,bool Worn,Vector4 UV,float Area);
 static readonly ConditionalWeakTable<Texture2D,PrintBounds> boundsByTexture=new();
 sealed class PrintBounds {
  public Vector4 UV=new(0,0,1,1);public float Area=-1;
  public PrintBounds(Texture2D tex){
   const int w=128,h=128;
   var px=SpritePixels.Sample(tex,Vector2.one,Vector2.zero,w);
   if(px==null)return;
   int x0=w,y0=h,x1=-1,y1=-1,n=0;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(px[y*w+x].a>=32){
    x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);n++;
   }
   Area=(float)n/(w*h);
   if(n>0){x0=Math.Max(0,x0-1);y0=Math.Max(0,y0-1);x1=Math.Min(w,x1+2);y1=Math.Min(h,y1+2);
    UV=new((float)x0/w,(float)y0/h,(float)(x1-x0)/w,(float)(y1-y0)/h);}
  }
 }
 static PrintArt FrontArt(Apparel item,Pawn p){
  var path=item.WornGraphicPath;
  var body=p.story?.bodyType;
  if(path.NullOrEmpty()||path==BaseContent.PlaceholderImagePath||path==BaseContent.PlaceholderGearImagePath||body==null||
     !ApparelGraphicRecordGetter.TryGetGraphicApparel(item,body,false,out var record)||record.sourceApparel!=item)
   return default;
  var resolved=record.graphic?.path;
  if(resolved!=path&&resolved!=path+"_"+body.defName)return default;
  var south=resolved+"_south";
  var tex=ContentFinder<Texture2D>.Get(south,false);
  if(tex==null||tex==BaseContent.BadTex)return default;
  var bounds=boundsByTexture.GetValue(tex,t=>new PrintBounds(t));
  return new(tex,south,true,bounds.UV,bounds.Area);
 }
 static Part carton,print;
 static Bounds cartonBounds;
 static Material paper,ink;
 static readonly Dictionary<string,Part> compressed=new();
 static readonly Dictionary<string,Part> shellByAge=new();
 static readonly MaterialPropertyBlock paperBlock=new(),inkBlock=new();
 static void LoadCarton(){
  var dir=Path.Combine(PlaybackMod.Pack.RootDir,"ClothingAssets59","Carton");
  Part Load(string name)=>new(Path.Combine(dir,name+".bin"),new MeshInfo{name=name,anchor="body"});
  Part ReadCartonPart(string name){
   try{return Load(name);}
   catch(Exception e){AssetCompatibility.Fault("apparel asset","Carton/"+name,e);return null;}
  }
  carton=ReadCartonPart("carton");print=ReadCartonPart("carton-print");
  if(carton?.mesh==null||print?.mesh==null)return;
  cartonBounds=carton.mesh.bounds;
  foreach(string shape in new[]{"Thin","HulkChest","FatChest"}){
   string file="carton-body-"+shape;
   if(ReadCartonPart(file) is not {mesh:not null} body)continue;
   body.mesh.name="Body53_worn_"+file;compressed[shape]=body;
  }
  try{
   foreach(string texture in new[]{"Clothing59/Carton/paper","Clothing59/Carton/rough"}){
    var image=ContentFinder<Texture2D>.Get(texture,false);
    if(image==null||image==BaseContent.BadTex){AssetCompatibility.Note("apparel asset",texture,null);return;}
   }
   paper=GarmentSurface59.Load(new[]{new GarmentSurface59.Definition{material="rough-cloth",texture="Clothing59/Carton/paper",control="Clothing59/Carton/rough",selfLight=.22f}},new[]{1})[0];
   ink=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinPlaybackAlpha").Shader){name="Carton garment print"};
   ink.SetFloat("_HasTexture",1);ink.SetFloat("_Opacity",1);ink.SetFloat("_RecolorKind",4);
   paperBlock.SetVector("_HairTone",new(1,1,1,1));
  }catch(Exception e){ink=null;AssetCompatibility.Fault("apparel asset","Carton/material",e);}
 }
 static float MountY(string shape)=>shape=="Child"?-.102f:shape=="Baby"?-.19f:0;
 static Part CartonShell(string shape){
  if(MountY(shape)==0)return carton;
  if(!shellByAge.TryGetValue(shape,out var part)){
   var off=Vector3.up*MountY(shape);
   shellByAge[shape]=part=new Part(carton,carton.basis.Select(v=>v+off).ToArray(),carton.normals,"carton-"+shape);
  }
  return part;
 }
 sealed class CartonSway {
  float clock=float.NaN,originY,position,speed;
  public float Offset,Driver,Filtered;
  public void Sample(FigureFrame f,Matrix4x4 root){
   float now=BodyPartMotion.Clock/60f;
   float axis=Math.Max(.001f,root.MultiplyVector(Vector3.up).magnitude);
   if(!float.IsFinite(clock))originY=root.m13;
   float lift=(root.m13-originY)/axis;
   float carriedMotion=ElasticMotion52.Current.x*.13f+BreastMotion54.Left(f.Pawn).y*.8f;
   float target=lift+carriedMotion,dt=now-clock;Driver=target;
   if(!float.IsFinite(dt)||dt<0||dt>.20f||f.Lying||f.Carried||f.Seated||f.Dead||Math.Abs(position-target)>.22f){
    position=target;speed=Offset=0;
   }else if(dt>0){
    // Closed-form underdamped spring. No random term, and repeated camera draws
    // at the same simulation time never advance it a second time.
    float dist=position-target,decay=MathF.Exp(-11*dt),c=MathF.Cos(13*dt),s=MathF.Sin(13*dt);
    position=target+decay*(dist*c+(speed+11*dist)*s/13);
    speed=decay*(speed*c-(11*speed+290*dist)*s/13);
    Offset=Math.Clamp(position-lift,-.013f,.013f);
   }
   Filtered=lift+Offset;clock=now;
  }
 }
 internal static void PrepareCartonMotion(FigureFrame f,Matrix4x4 root){
  BreastMotion54.CartonRim=0;BreastMotion54.CartonContact=false;BreastMotion54.CartonOffset=0;
  if(!Scoped(f.Pawn)||f.Pawn.apparel==null)return;
  var state=Get(f.Pawn);
  if(state.Box==null)return;
  state.Sway.Sample(f,root);
  if(compressed.ContainsKey(state.Shape)){
   BreastMotion54.CartonContact=true;BreastMotion54.CartonOffset=state.Sway.Offset;
  }
  if(state.Shape is "HulkChest" or "FatChest")
   BreastMotion54.CartonRim=cartonBounds.max.y+state.Sway.Offset;
 }
 static void DrawCarton(FigureFrame f,Matrix4x4 root,Outfit state){
  if(!f.BodyShown)return;

  var offset=state.Sway.Offset;
  var pivot=new Vector3(0,cartonBounds.center.y,0);
  var matrix=root*Matrix4x4.TRS(pivot+Vector3.up*(offset+MountY(state.Shape)),Quaternion.Euler(offset*74,0,0),Vector3.one)*Matrix4x4.Translate(-pivot);
  DrawMountedPart(carton.mesh,matrix,paper,0,paperBlock);
  if(state.Print.Tex is {} tex){
   var uv=state.Print.UV;float aspect=tex.width*uv.z/(tex.height*uv.w);
   float width=Math.Min(cartonBounds.size.x*.80f,cartonBounds.size.y*.80f*aspect),height=width/aspect;
   var c=state.Frozen?state.BoxColor:(state.BoxColor=state.Box.DrawColor);
   inkBlock.SetVector("_HairTone",new(c.r,c.g,c.b,1));inkBlock.SetVector("_UvST",uv);inkBlock.SetTexture("_MainTex",tex);
   var panel=Matrix4x4.TRS(new(0,cartonBounds.center.y,cartonBounds.max.z+.00055f),Quaternion.identity,new(width*.5f,height*.5f,1));
   DrawMountedPart(print.mesh,matrix*panel,ink,0,inkBlock);
  }
  Draws++;DrawByPawn[f.Pawn.thingIDNumber]=DrawByPawn.GetValueOrDefault(f.Pawn.thingIDNumber)+1;
 }
 internal static bool ReviewCompatibilityRendered(Pawn p,int draws){
  var s=Get(p);return CanDraw(p)&&(s.Box!=null||s.Shown.Count>0?draws>0:draws==0);
 }
 internal static object CompatibilitySnapshot(Pawn p){
  var s=Get(p);return new{box=s.Box?.def.defName,item=s.Box?.thingIDNumber,print=s.Print.Source,printArea=s.Print.Area,
   cartonReady=CartonReady(s.Shape),cartonSelected=s.UseCartonForMissing,missingModels=s.Omitted.Where(k=>MissingModel(k.Value)).Select(k=>k.Key.def.defName).ToArray(),
   fitRejections=s.Omitted.Where(k=>k.Value=="fit-rejected"||k.Value.StartsWith("layer fit rejected:",StringComparison.Ordinal)).Select(k=>k.Key.def.defName).ToArray(),
   hideFailedApparelFit=!s.ShowOriginalOnFitRejection,fitPreviews=s.RejectedOriginals.Select(item=>item.Apparel.def.defName).ToArray(),
   shown=s.Shown.Select(a=>a.def.defName).ToArray(),nativeFallback=s.Native!=null,nativeExpected=s.Native?.Visible.Select(a=>a.def.defName).ToArray(),omitted=s.Omitted.Select(k=>new{def=k.Key.def.defName,reason=k.Value}).ToArray(),
   shell=s.Box==null?null:carton.mesh.name,wearingBody=s.Box!=null&&compressed.TryGetValue(s.Shape,out var proxy)?proxy.mesh.name:null,
   clock=BodyPartMotion.Clock/60f,input=s.Sway?.Driver??0,filtered=s.Sway?.Filtered??0,offset=s.Sway?.Offset??0,
   dimensions=s.Box==null?null:new[]{carton.mesh.bounds.size.x,carton.mesh.bounds.size.y,carton.mesh.bounds.size.z}};
 }
 internal static Apparel ReviewCarton(Pawn p)=>Get(p).Box;
 internal static bool UsesCompatibility(Pawn p)=>Scoped(p)&&p.apparel!=null&&Get(p).Omitted.Count>0;
}

