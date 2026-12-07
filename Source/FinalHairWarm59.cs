using RatkinFacePlaybackTest.ClothingCache;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

sealed partial class FinalHeadPlacements59 {
 internal record HairSlot(int Node,ulong Mask,string ShellDigest,string HeadDigest,Vector3[] Head,int[] Faces,int[] NativeFaces,Vector3 Center,Matrix4x4 Placement);
 internal IEnumerable<HairSlot> HairSlots(){
  for(int i=0;i<shells.Length;i++){
   var s=shells[i];if(!s.Hair)continue;
   for(int h=0;h<heads.Length;h++){
    var shape=catalog[h].Geometry;
    yield return new(s.Node,s.Mask,s.Digest,heads[h],shape.Positions,shape.Faces,shape.Native,shape.Center,
      HeadwearRuntime59.PlacementMatrix(fitted[i][h]));
   }
  }
 }
}

static partial class Clothing59 {
 sealed class HairWarmCoverage { public bool Complete; }
 sealed record HairPlacementReady(long Generation):IFitInstallData;
 sealed record HairWarmResult(bool Durable,bool DiskHit,long Generation):IFitInstallData;
 sealed partial class FinalGeometry {
  sealed record HairReadResult(long Generation,int Loaded):IFitInstallData;
  public Func<CancellationToken,IFitInstallData> PrepareShellHairRead(Pawn pawn,string outfitKey,out string workKey){
   workKey=null;
   if(!headPlacements.HasHair||HairAssetCatalog.LoadedFinalSource(pawn) is not {} mesh||!FinalShellHair59.TrySource(mesh,out var hair))return null;
   var binding=EarAssetCatalog.Requested?EarAssetCatalog.HairMatrix(pawn,Matrix4x4.identity):Matrix4x4.identity;
   var preferred=FinalShellHair59.CurrentHead(pawn);
   long generation=ClothingFitCache59.Store.ContactGeneration;
   workKey=FinalShellHair59.Address(outfitKey,0,preferred??"",hair,binding,Matrix4x4.identity)+"/"+generation;
   return token=>{
    int loaded=0;
    foreach(var slot in headPlacements.HairSlots()){
     token.ThrowIfCancellationRequested();
     if(preferred!=null&&slot.HeadDigest!=preferred)continue;
     string key=FinalShellHair59.Address(slot.ShellDigest,slot.Mask,slot.HeadDigest,hair,binding,slot.Placement);
     if(FinalShellHair59.Load(key,hair,generation,token)!=null)loaded++;
    }
    return new HairReadResult(generation,loaded);
   };
  }
  public IEnumerable<FitInput> WarmShellHair(WarmLayers menu,FitSelection selection,string shape,Part baseBody,string outfitKey,HairWarmCoverage coverage){
   bool all=!unboundHead;
   if(!headPlacements.HasHair){coverage.Complete=all;yield break;}
   if(!headPlacements.Ready){
    long generation=ClothingFitCache59.Store.ContactGeneration;
    menu.StageHair("placement/"+outfitKey,t=>{headPlacements.Solve(t);return new HairPlacementReady(generation);});
    yield return null;menu.FinishHairPlacement();
   }
   if(!TryBind(selection,shape,baseBody,out _,out var sources))yield break;
   var store=ClothingFitCache59.Store;long epoch=store.ContactGeneration,diskEpoch=menu.FinalDiskEpoch;
   var hairDefs=HairAssetCatalog.HairDefs;if(hairDefs.Length==0)yield break;
   foreach(var slot in headPlacements.HairSlots()){
    var node=nodes[slot.Node];var raw=sources[node.Source];
    var rest=node.Derived?node.Basis:raw.basis;var topology=node.Derived?node.Topology:raw.Topology;
    var used=topology.Select((t,i)=>(slot.Mask&(1UL<<i))!=0?t:Array.Empty<int>()).ToArray();
    var faces=used.SelectMany(t=>t).ToArray();Vector3[] mounted=null;Vector3 size=default;
    foreach(var id in hairDefs){
     foreach(var turn in menu.OwnerFrame())yield return turn;
     var mesh=HairAssetCatalog.FinalSourceMesh(id);
     if(mesh==null||!FinalShellHair59.TrySource(mesh,out var hair)){all=false;continue;}
     var seen=new HashSet<string>();
     foreach(var binding in EarAssetCatalog.FinalHairBindings(id)){
      string key=FinalShellHair59.Address(slot.ShellDigest,slot.Mask,slot.HeadDigest,hair,binding,slot.Placement);
      if(!seen.Add(key))continue;
      // Probe first so resuming after a pause does no owner mesh upload for a durable prefix.
      HairWarmResult Probe(CancellationToken token){
       var bytes=store.ReadFinal(key,out long actual,token);
       if(actual!=diskEpoch)throw new IOException("Outfit cache changed before hair probe");
       return new(ShellHairGeometry59.Read(bytes,hair.Points.Length,hair.Slots.Length)!=null&&store.ContactGeneration==epoch,true,epoch);
      }
      menu.StageHair(key,t=>Probe(t));yield return null;
      if(menu.HairPresent())continue;
      if(mounted==null){
       foreach(var turn in menu.OwnerFrame())yield return turn;
       mounted=rest.Select(slot.Placement.MultiplyPoint3x4).ToArray();
       // Ask the same native Mesh implementation for bounds. RecalculateBounds may use native precision.
       var scratch=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
       try{
        scratch.vertices=mounted;scratch.subMeshCount=used.Length;
        for(int s=0;s<used.Length;s++)scratch.SetTriangles(used[s],s);
        scratch.RecalculateBounds();size=scratch.bounds.size;
       }finally{UnityEngine.Object.Destroy(scratch);}
      }
      IFitInstallData Work(CancellationToken token){
       var prior=store.ReadFinal(key,out long generation,token);
       if(generation!=diskEpoch||generation<0||store.ContactGeneration!=epoch)return new HairWarmResult(false,false,epoch);
       if(ShellHairGeometry59.Read(prior,hair.Points.Length,hair.Slots.Length)!=null)return new HairWarmResult(true,true,epoch);
       Vector3[] Project(Vector3[] p,int[] f)=>CapeCollarCoverage59.FinalHairProjection(p,f,mounted,faces,slot.Head,slot.NativeFaces,slot.Center,size,token);
       token.ThrowIfCancellationRequested();
       var result=ShellHairGeometry59.Solve(mounted,faces,slot.Head,slot.Faces,hair.Points,hair.Slots,binding,Project);
       token.ThrowIfCancellationRequested();return new HairWarmResult(store.WriteFinal(key,diskEpoch,result.Bytes(),token)&&store.ContactGeneration==epoch,false,epoch);
      }
      menu.StageHair(key,Work);yield return null;menu.FinishHair();
     }
    }
   }
   coverage.Complete=all&&headPlacements.MatchesCatalog();
  }
 }
}
