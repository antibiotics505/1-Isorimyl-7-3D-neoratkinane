using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace RatkinFacePlaybackTest;

// Numeric payload only. Its owner installs new mutable Part buffers for each live outfit.
// Null references use -1. Node numbers preserve sharing (including hands, pose variants and clipped draws).
static partial class Clothing59 {
 sealed partial class FinalGeometry {
  const int Format=7;
  readonly FinalHeadPlacements59 headPlacements;
  readonly bool unboundHead;
  public bool NeedsHeadPlacementOrHair=>unboundHead||headPlacements.HasHair;
  sealed class Node {
   public int Source=-1,Down=-1;
   public bool Derived,Breast;
   public string Name;
   public Vector3[] Basis,Normals;
   public Vector2[] Uv,Detail;
   public int[][] Topology,Native;
   public Vector3 BoundMin,BoundMax;
  }
  sealed record Row(string Def,string Variant,string Basis,bool HasBasis,bool Auto,bool? Covered,int[] Parts,Vector3[] MountPoints,VeilContact59.RestRecord Veil,FinalSoftHair59 Hair);
  readonly string shape;
  readonly int sourceCount;
  readonly Node[] nodes;
  readonly Row[] rows;
  readonly GarmentEnvelope59[] envelopes;
  readonly HandPlacement.Result hands;
  readonly int[] handSources;

  FinalGeometry(string shape,bool needsHeadPlacementOrHair,FinalHeadPlacements59 headPlacements,int sourceCount,Node[] nodes,Row[] rows,GarmentEnvelope59[] envelopes,HandPlacement.Result hands,int[] handSources){
   this.shape=shape;this.headPlacements=headPlacements;unboundHead=needsHeadPlacementOrHair;this.sourceCount=sourceCount;this.nodes=nodes;this.rows=rows;
   this.envelopes=envelopes;this.hands=hands;this.handSources=handSources;
  }

  // Keep positional slots for missing and aliased sources. A late fit-basis selection can
  // change row.Part, so this binding table uses only installed catalog entries and the live body.
  static Part[] Sources(FitSelection selection,string shape,Part baseBody){
   var table=new List<Part>();
   void Add(Part part){
    table.Add(part);
    table.Add(part!=null&&downedParts.TryGetValue(part,out var downed)?downed:null);
   }
   Add(baseBody);Add(selection.Body);
   foreach(var row in selection.Rows){
    Add(row.Asset.BaseModel);Add(row.Asset.Fits.GetValueOrDefault(shape));Add(row.Asset.WornBodies.GetValueOrDefault(shape));
    Add(AutomaticClothingFit59.UnwornSource(row.Name,shape));
    foreach(var basis in row.Asset.FitBases)Add(basis.Fits.GetValueOrDefault(shape));
   }
   return table.ToArray();
  }
  public static FinalGeometry Capture(FitSelection selection,string shape,Part baseBody,Item[] items,GarmentEnvelope59[] envelopes,HandPlacement.Result hands){
   if(!FinalFitWire.Layout||items.Length!=selection.Rows.Length||envelopes.Length!=items.Length||
      items.Any(i=>i.Part==null))return null;
   var sources=Sources(selection,shape,baseBody);
   var listed=new Dictionary<Part,int>();
   var graph=new List<Node>();
   bool valid=true;
   int Index(Part part){
    if(part==null)return -1;
    if(listed.TryGetValue(part,out var previous))return previous;
    int id=graph.Count;var n=new Node{Breast=FollowsBreast(part)};
    listed.Add(part,id);graph.Add(n);
    n.Source=Array.IndexOf(sources,part);
    if(n.Source<0){
     n.Source=Array.FindIndex(sources,source=>source!=null&&ReferenceEquals(source.materialIds,part.materialIds)&&
      ReferenceEquals(source.module,part.module)&&source.anchor==part.anchor);
     if(n.Source<0){valid=false;return id;}
     n.Derived=true;n.Name=part.Name??part.mesh.name;
     n.Basis=part.basis;n.Normals=part.normals;n.Uv=part.CachedUv??part.mesh.uv;n.Detail=part.CachedDetailUv??part.mesh.uv2;
     n.Topology=part.Topology;
     if(n.Normals.Length!=n.Basis.Length||n.Uv.Length!=n.Basis.Length||n.Detail.Length!=n.Basis.Length||
        n.Topology.Length!=part.materialIds.Length){valid=false;return id;}
     var cachedNative=part.ReadNativeIndices();
     var native=new int[n.Topology.Length][];
     for(int i=0;i<native.Length;i++){
      var indices=cachedNative[i];
      if(!indices.AsSpan().SequenceEqual(n.Topology[i]))native[i]=indices;
     }
     n.Native=native.Any(t=>t!=null)?native:null;
     var bounds=part.CachedBounds;n.BoundMin=bounds.min;n.BoundMax=bounds.max;
    }
    if(downedParts.TryGetValue(part,out var pose))n.Down=Index(pose);
    return id;
   }
   var rows=new Row[items.Length];
   for(int i=0;i<items.Length;i++){
    var item=items[i];
    rows[i]=new(selection.Rows[i].Name,item.Variant,item.FitBasisId,selection.Rows[i].Choice!=null,item.AutoFitSource,item.CoveredTailRoot,
     [Index(item.Part),Index(item.PreContactPart),Index(item.CrownRegion),Index(item.CoveredDrawPart),
      Index(item.ClosedStandingDrawPart),Index(item.ClosedOtherPoseDrawPart),Index(item.DrawnPart)],item.Asset.Mount?.StowedVertices(item.Part),item.VeilMotion?.CaptureRest(Index),item.SoftHair?.Snapshot());
   }
   var ids=hands?.Sources.Select(Index).ToArray();
   var placements=CaptureHeadPlacements(items,Index,out bool otherHeadFit);
   return valid?new(shape,otherHeadFit,placements,sources.Length,graph.ToArray(),rows,(GarmentEnvelope59[])envelopes.Clone(),
    hands==null?null:hands with {Sources=null,BuildMs=0,BuildBytes=0},ids):null;
  }
  bool TryBind(FitSelection selection,string shape,Part baseBody,out FitBasis[] choices,out Part[] sources){
   choices=null;sources=null;
   if(shape!=this.shape||selection.Rows.Length!=rows.Length||!headPlacements.MatchesCatalog())return false;
   choices=new FitBasis[rows.Length];
   for(int i=0;i<rows.Length;i++){
    if(rows[i].Hair?.MatchesStyle()==false||selection.Rows[i].Name!=rows[i].Def||(selection.Rows[i].Asset.Mount!=null)!=(rows[i].MountPoints!=null))return false;
    if(rows[i].HasBasis){
     var choice=selection.Rows[i].Asset.FitBases.FirstOrDefault(b=>b.Id==rows[i].Basis&&b.Fits.ContainsKey(shape));
     if(choice==null)return false;
     choices[i]=choice;
    }
   }
   sources=Sources(selection,shape,baseBody);
   if(sources.Length!=sourceCount)return false;
   var liveSources=sources;
   int VertexCount(int node)=>nodes[node].Derived?nodes[node].Basis.Length:liveSources[nodes[node].Source]?.basis.Length??-1;
   foreach(var row in rows)if(row.Veil!=null&&!row.Veil.Bindable(VertexCount))return false;
   foreach(var n in nodes){
    var source=sources[n.Source];
    if(source==null)return false;
    if(n.Derived){
     if(source.materialIds.Length!=n.Topology.Length)return false;
    }else{
     downedParts.TryGetValue(source,out var down);
     if(n.Breast!=FollowsBreast(source)||n.Down<0&&down!=null||
        n.Down>=0&&(nodes[n.Down].Derived||!ReferenceEquals(down,sources[nodes[n.Down].Source])))return false;
    }
   }
   return true;
  }
  public bool CanBind(FitSelection selection,string shape,Part baseBody)=>TryBind(selection,shape,baseBody,out _,out _);
  public Installation BeginInstall(FitSelection selection,string shape,Part baseBody)=>
   TryBind(selection,shape,baseBody,out var choices,out var sources)?new(this,selection,choices,sources):null;

  // A Wear owns its unpublished meshes. The owner pump calls Advance once per slice.
  // Disposing a cancelled prefix never touches catalog meshes or another subscriber.
  public sealed class Installation : IDisposable {
   readonly FinalGeometry graph;
   readonly FitSelection selection;
   readonly FitBasis[] choices;
   readonly Part[] sources,parts;
   readonly FinalSoftHair59[] hair;int hairIndex;
   int index;
   bool released,published;
   public bool Complete=>!released&&index==parts.Length&&hairIndex==hair.Length;
   public bool Failed {get;private set;}
   internal Installation(FinalGeometry graph,FitSelection selection,FitBasis[] choices,Part[] sources){
    this.graph=graph;this.selection=selection;this.choices=choices;this.sources=sources;
    parts=new Part[graph.nodes.Length];hair=new FinalSoftHair59[graph.rows.Length];
   }
   public bool Advance(){
    if(released||Complete)return Complete;
    bool allocated=false;
    try{
     while(index<parts.Length){
      var n=graph.nodes[index];var source=sources[n.Source];
      if(!n.Derived){parts[index++]=source;continue;}
      if(allocated)break;
      var fitted=parts[index]=new Part(source,n.Basis,n.Normals,n.Name,n.Uv,n.Detail,n.Topology);
      if(n.Native!=null){
       var nativeCopy=(int[][])n.Topology.Clone();
       for(int slot=0;slot<n.Native.Length;slot++)if(n.Native[slot]!=null){fitted.mesh.SetTriangles(n.Native[slot],slot,false);nativeCopy[slot]=n.Native[slot];}
       fitted.CachedNativeIndices=nativeCopy;
      }
      var bounds=fitted.mesh.bounds;
      if(!FinalFitWire.Same(bounds.min,n.BoundMin)||!FinalFitWire.Same(bounds.max,n.BoundMax)){
       Failed=true;Dispose();return false;
      }
      index++;allocated=true;
     }
     while(index==parts.Length&&hairIndex<hair.Length){
      var saved=graph.rows[hairIndex].Hair;
      if(saved==null){hairIndex++;continue;}
      if(allocated)break;
      hair[hairIndex]=saved.Stage();
      if(hair[hairIndex]==null){Failed=true;Dispose();return false;}
      hairIndex++;allocated=true;
     }
     return Complete;
    }catch{
     Failed=true;Dispose();throw;
    }
   }
   public bool Commit(Item[] items,GarmentEnvelope59[] target,out HandPlacement.Result restoredHands){
    restoredHands=null;
    if(!Complete||published||items.Length!=graph.rows.Length||target.Length!=graph.rows.Length)return false;
    graph.BindParts(selection,choices,parts,items,target,out restoredHands);
    for(int i=0;i<hair.Length;i++)items[i].SoftHair=hair[i];
    published=true;
    return true;
   }
   public void Dispose(){
    if(released)return;
    released=true;
    if(!published)foreach(var h in hair)h?.DiscardStage();
    if(!published)for(int i=0;i<parts.Length;i++)if(graph.nodes[i].Derived&&parts[i]!=null)UnityEngine.Object.Destroy(parts[i].mesh);
   }
  }
  public bool Install(FitSelection selection,string shape,Part baseBody,Item[] items,GarmentEnvelope59[] target,out HandPlacement.Result restoredHands){
   restoredHands=null;
   using var stage=BeginInstall(selection,shape,baseBody);
   if(stage==null)return false;
   while(!stage.Complete&&!stage.Failed)stage.Advance();
   return stage.Commit(items,target,out restoredHands);
  }
  void BindParts(FitSelection selection,FitBasis[] choices,Part[] parts,Item[] items,GarmentEnvelope59[] target,out HandPlacement.Result restoredHands){
   Part Get(int index)=>index<0?null:parts[index];
   for(int i=0;i<nodes.Length;i++){
    var n=nodes[i];
    if(!n.Derived)continue;
    if(n.Breast)breastParts.TryAdd(parts[i],breastMotionMarker);
    if(n.Down>=0)downedParts.AddOrUpdate(parts[i],parts[n.Down]);
   }
   for(int i=0;i<items.Length;i++){
    var item=items[i];var row=rows[i];var choice=choices[i];var asset=selection.Rows[i].Asset;
    item.Variant=row.Variant;item.FitBasisId=row.Basis;item.AutoFitSource=row.Auto;item.CoveredTailRoot=row.Covered;
    item.SurfaceDefinitions=choice?.SurfaceDefinitions??asset.SurfaceDefinitions;
    item.MaterialSlots=choice?.MaterialSlots??asset.MaterialSlots;
    item.Surface=choice?.Surface??asset.Surfaces.GetValueOrDefault(shape,asset.Surface);
    var ids=row.Parts;
    item.Part=Get(ids[0]);item.PreContactPart=Get(ids[1]);item.CrownRegion=Get(ids[2]);item.CoveredDrawPart=Get(ids[3]);
    item.ClosedStandingDrawPart=Get(ids[4]);item.ClosedOtherPoseDrawPart=Get(ids[5]);item.DrawnPart=Get(ids[6]);item.MountPoints=row.MountPoints;item.VeilMotion=row.Veil?.Restore(Get);
    target[i]=envelopes[i];
   }
   headPlacements.Install(parts);
   restoredHands=hands==null?null:hands with {Sources=handSources.Select(Get).ToArray()};
  }
  public byte[] Encode()=>Encode(CancellationToken.None);
  public byte[] Encode(CancellationToken token){
   using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
   w.Write(Format);w.Write(shape);w.Write(unboundHead);w.Write(sourceCount);w.Write(nodes.Length);
   foreach(var n in nodes){
    w.Write(n.Source);w.Write(n.Down);w.Write(n.Breast);w.Write(n.Derived);
    if(!n.Derived)continue;
    w.Write(n.Name);FinalFitWire.Array(w,n.Basis);FinalFitWire.Array(w,n.Normals);FinalFitWire.Array(w,n.Uv);FinalFitWire.Array(w,n.Detail);
    FinalFitWire.Array(w,new[]{n.BoundMin,n.BoundMax});
    w.Write(n.Topology.Length);
    for(int s=0;s<n.Topology.Length;s++){FinalFitWire.Array(w,n.Topology[s]);FinalFitWire.Array(w,n.Native?[s]);}
   }
   w.Write(rows.Length);
   for(int i=0;i<rows.Length;i++){
    var row=rows[i];w.Write(row.Def);w.Write(row.Variant);w.Write(row.Basis);w.Write(row.HasBasis);w.Write(row.Auto);
    w.Write((byte)(row.Covered==null?0:row.Covered==true?1:2));FinalFitWire.Array(w,row.Parts);FinalFitWire.Array(w,row.MountPoints);
    w.Write(row.Veil!=null);row.Veil?.Write(w);w.Write(row.Hair!=null);row.Hair?.Write(w);
    w.Write(envelopes[i]!=null);envelopes[i]?.WriteFinal(w);
   }
   w.Write(hands!=null);
   if(hands!=null){
    var h=hands;
    FinalFitWire.Array(w,new[]{h.SidesLeft,h.SidesRight,h.FoldedLeft,h.FoldedRight,h.MotionLeft,h.MotionRight,h.MotionFoldedLeft,
     h.MotionFoldedRight,h.NarrowLeft,h.NarrowRight,h.CrawlLeft,h.CrawlRight,h.RaisedLeft,h.RaisedRight,h.RunLeft,h.RunRight,
     h.SleepLowLeft,h.SleepLowRight,h.SleepHighLeft,h.SleepHighRight,h.BodySize,h.MotionScale});
    FinalFitWire.Array(w,new[]{h.TransitFront,h.TransitLeftX,h.TransitRightX,h.WorkFront,h.Scale,h.Radius});
    // Stopwatch and allocation counters describe the cold run, not the fitted hands.
    w.Write(h.PreferFolded);w.Write(h.Triangles);FinalFitWire.Array(w,handSources);
   }
   headPlacements.Write(w,token);
   w.Flush();return stream.ToArray();
  }
  public static FinalGeometry Decode(byte[] bytes){
   using var stream=new MemoryStream(bytes,false);using var r=new BinaryReader(stream);
   if(!FinalFitWire.Layout||r.ReadInt32()!=Format)throw new InvalidDataException("Final outfit format");
   string shape=r.ReadString();bool needsHeadPlacementOrHair=r.ReadBoolean();
   int sourceCount=r.ReadInt32();
   if(sourceCount<=0)throw new InvalidDataException("Final outfit sources");
   int count=FinalFitWire.Count(r,10);
   var nodes=new Node[count];
   bool Ref(int index)=>index>=-1&&index<count;
   for(int i=0;i<count;i++){
    var n=nodes[i]=new(){Source=r.ReadInt32(),Down=r.ReadInt32(),Breast=r.ReadBoolean(),Derived=r.ReadBoolean()};
    if((uint)n.Source>=(uint)sourceCount||!Ref(n.Down))throw new InvalidDataException("Final part source");
    if(!n.Derived)continue;
    n.Name=r.ReadString();n.Basis=FinalFitWire.Vectors(r);int v=n.Basis.Length;
    n.Normals=FinalFitWire.Vectors(r,v);n.Uv=FinalFitWire.Uvs(r,v);n.Detail=FinalFitWire.Uvs(r,v);
    var bounds=FinalFitWire.Vectors(r,2);n.BoundMin=bounds[0];n.BoundMax=bounds[1];
    int slots=FinalFitWire.Count(r,8);n.Topology=new int[slots][];
    for(int s=0;s<slots;s++){
     n.Topology[s]=FinalFitWire.Array<int>(r);
     var native=FinalFitWire.Array<int>(r,optional:true);
     if(!Valid(n.Topology[s])||native!=null&&!Valid(native))throw new InvalidDataException("Final garment indices");
     if(native!=null)(n.Native??=new int[slots][])[s]=native;
    }
    bool Valid(int[] indices)=>indices.Length%3==0&&indices.All(j=>(uint)j<(uint)v);
   }
   int length=FinalFitWire.Count(r,36);var rows=new Row[length];var envelopes=new GarmentEnvelope59[length];
   for(int i=0;i<length;i++){
    var def=r.ReadString();var variant=r.ReadString();var basis=r.ReadString();bool hasBasis=r.ReadBoolean(),auto=r.ReadBoolean();byte flag=r.ReadByte();
    var ids=FinalFitWire.Array<int>(r,7);
    if(flag>2||ids[0]<0||!ids.All(Ref))throw new InvalidDataException("Final garment row");
    var mount=FinalFitWire.Array<Vector3>(r,optional:true);
    if(mount!=null&&mount.Any(p=>!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z)))throw new InvalidDataException("Nonfinite mount points");
    rows[i]=new(def,variant,basis,hasBasis,auto,flag==0?null:flag==1,ids,mount,r.ReadBoolean()?VeilContact59.RestRecord.Read(r,count):null,r.ReadBoolean()?FinalSoftHair59.Read(r):null);
    if(r.ReadBoolean())envelopes[i]=GarmentEnvelope59.ReadFinal(r);
   }
   HandPlacement.Result h=null;int[] src=null;
   if(r.ReadBoolean()){
    var p=FinalFitWire.Vectors(r,22);var f=FinalFitWire.Floats(r,6);
    h=new(p[0],p[1],p[2],p[3],r.ReadBoolean(),r.ReadInt32(),0,0,null){
     MotionLeft=p[4],MotionRight=p[5],MotionFoldedLeft=p[6],MotionFoldedRight=p[7],NarrowLeft=p[8],NarrowRight=p[9],
     CrawlLeft=p[10],CrawlRight=p[11],RaisedLeft=p[12],RaisedRight=p[13],RunLeft=p[14],RunRight=p[15],
     SleepLowLeft=p[16],SleepLowRight=p[17],SleepHighLeft=p[18],SleepHighRight=p[19],BodySize=p[20],MotionScale=p[21],
     TransitFront=f[0],TransitLeftX=f[1],TransitRightX=f[2],WorkFront=f[3],Scale=f[4],Radius=f[5]};
    src=FinalFitWire.Array<int>(r);
    if(src.Length==0||src.Any(i=>i<0||!Ref(i)))throw new InvalidDataException("Final hand sources");
   }
   var placements=FinalHeadPlacements59.Read(r,count);
   if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing final outfit data");
   return new(shape,needsHeadPlacementOrHair,placements,sourceCount,nodes,rows,envelopes,h,src);
  }
 }
}

static class FinalFitWire {
 public static bool Layout=>BitConverter.IsLittleEndian&&System.Runtime.CompilerServices.Unsafe.SizeOf<Vector3>()==12&&
  System.Runtime.CompilerServices.Unsafe.SizeOf<Vector2>()==8;
 public static bool Same(Vector3 a,Vector3 b)=>BitConverter.SingleToInt32Bits(a.x)==BitConverter.SingleToInt32Bits(b.x)&&
  BitConverter.SingleToInt32Bits(a.y)==BitConverter.SingleToInt32Bits(b.y)&&BitConverter.SingleToInt32Bits(a.z)==BitConverter.SingleToInt32Bits(b.z);
 public static int Count(BinaryReader r,int minimum){
  int count=r.ReadInt32();
  if(count<0||(long)count*minimum>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("Final outfit array length");
  return count;
 }
 public static void Array<T>(BinaryWriter w,T[] data) where T:unmanaged{
  w.Write(data?.Length??-1);
  if(data!=null)w.Write(MemoryMarshal.AsBytes(data.AsSpan()));
 }
 public static T[] Array<T>(BinaryReader r,int expected=-1,bool optional=false) where T:unmanaged{
  int count=r.ReadInt32();
  if(optional&&count==-1)return null;
  if(count<0||expected>=0&&count!=expected||(long)count*System.Runtime.CompilerServices.Unsafe.SizeOf<T>()>r.BaseStream.Length-r.BaseStream.Position)
   throw new InvalidDataException("Final outfit numeric array length");
  var values=new T[count];r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));return values;
 }
 static bool Finite<T>(T[] values) where T:unmanaged{
  foreach(float v in MemoryMarshal.Cast<T,float>(values.AsSpan()))if(!float.IsFinite(v))return false;
  return true;
 }
 public static Vector3[] Vectors(BinaryReader r,int expected=-1){
  var v=Array<Vector3>(r,expected);return Finite(v)?v:throw new InvalidDataException("Final outfit vector");
 }
 public static Vector2[] Uvs(BinaryReader r,int count){
  var v=Array<Vector2>(r,count);return Finite(v)?v:throw new InvalidDataException("Final outfit UV");
 }
 public static float[] Floats(BinaryReader r,int count,bool optional=false){
  var v=Array<float>(r,count,optional);return v==null||Finite(v)?v:throw new InvalidDataException("Final outfit float");
 }
}

sealed partial class GarmentEnvelope59 {
 internal void WriteFinal(BinaryWriter w){
  w.Write(low);w.Write(high);w.Write(step);w.Write(UnderHemExit);w.Write(RearRootBarrier);w.Write(inferTailCover);
  FinalFitWire.Array(w,radius);FinalFitWire.Array(w,innerRadius);FinalFitWire.Array(w,surfaceRadius);
 }
 internal static GarmentEnvelope59 ReadFinal(BinaryReader r)=>new(r);
 GarmentEnvelope59(BinaryReader r){
  low=r.ReadSingle();high=r.ReadSingle();step=r.ReadSingle();UnderHemExit=r.ReadSingle();RearRootBarrier=r.ReadBoolean();inferTailCover=r.ReadBoolean();
  if(!float.IsFinite(low)||!float.IsFinite(high)||high<low||!float.IsFinite(step)||step<0||float.IsInfinity(UnderHemExit))
   throw new InvalidDataException("Final garment envelope bounds");
  radius=FinalFitWire.Floats(r,H*A);innerRadius=FinalFitWire.Floats(r,H*A,true);surfaceRadius=FinalFitWire.Floats(r,H*A,true);
  if(inferTailCover&&innerRadius==null)throw new InvalidDataException("Final garment envelope interior");
 }
}
