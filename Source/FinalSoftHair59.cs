using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Verse;
using RimWorld;
namespace RatkinFacePlaybackTest;

internal sealed record FinalHairStyle59(string Id,string Digest,Mesh Source);

static partial class HeadwearRuntime59 {
 static readonly ConditionalWeakTable<Part,Dictionary<(Asset,Mesh),(Part Hat,FinalSoftHair59 Hair)>> softFits=new();
 static FinalSoftHair59 activeSoftHair;
 internal static FinalHairStyle59 SelectedFinalHair(Pawn pawn)=>
  HairAssetCatalog.FinalStyle(HairAssetCatalog.Selected(pawn));
 internal static IEnumerable<FinalHairStyle59> RegisteredFinalHairStyles(){
  foreach(string id in HairAssetCatalog.RegisteredStyles){
   if(DefDatabase<HairDef>.GetNamedSilentFail(id)==HairDefOf.Bald)continue;
   if(HairAssetCatalog.FinalStyle(id) is {} style)yield return style;
  }
 }
 internal static string BindHairKey(string baseKey,FinalHairStyle59 style){
  if(baseKey==null||style==null)return baseKey;
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
  w.Write(baseKey);w.Write(style.Id);w.Write(style.Digest);w.Write(PlaybackMod.DownedHeadTuck);w.Flush();
  return Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
 }
}

static partial class Clothing59{
 internal static FinalSoftHair59 SoftHairFor(Pawn pawn,Apparel apparel){
  if(!outfits.TryGetValue(pawn,out var outfit))return null;
  foreach(var item in outfit.DrawItems)if(ReferenceEquals(item.Apparel,apparel))return item.SoftHair;
  return null;
 }
}

// One worn item's rendered hair. A restored drape never mutates the bare hair or another item's fitted mesh.
sealed class FinalSoftHair59 {
 readonly string style,digest;
 readonly Mesh source,shown;
 readonly Surface surface;
 readonly bool identity;
 sealed record Surface(string Name,Vector3[] Points,Vector3[] Normals,Vector2[] Uv,Vector2[] Detail,Vector4[] Tangents,int[][] Faces);
 FinalSoftHair59(string style,string digest,bool identity,Mesh source,Mesh shown,Surface surface){
  this.style=style;this.digest=digest;this.identity=identity;this.source=source;this.shown=shown;this.surface=surface;
 }
 internal static FinalSoftHair59 Live(FinalHairStyle59 style,Mesh rendered)=>
  new(style.Id,style.Digest,ReferenceEquals(style.Source,rendered),style.Source,rendered,null);
 internal Mesh ForSource(Mesh hair)=>ReferenceEquals(source,hair)?shown:null;
 internal bool MatchesStyle()=>HairAssetCatalog.FinalStyle(style) is {} current&&current.Digest==digest;
 internal FinalSoftHair59 Snapshot(){
  if(identity)return new(style,digest,true,null,null,null);
  var m=shown;
  var snapshot=new Surface(m.name,m.vertices,m.normals,m.uv,m.uv2,m.tangents,
   Enumerable.Range(0,m.subMeshCount).Select(m.GetIndices).ToArray());
  return new(style,digest,false,null,null,snapshot);
 }
 internal FinalSoftHair59 Stage(){
  if(HairAssetCatalog.FinalStyle(style) is not {} current||current.Digest!=digest)return null;
  if(identity)return Live(current,current.Source);
  var s=surface;
  var mesh=new Mesh{name=s.Name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  try{
   mesh.vertices=s.Points;mesh.normals=s.Normals;mesh.uv=s.Uv;
   if(s.Detail.Length!=0)mesh.uv2=s.Detail;
   mesh.tangents=s.Tangents;mesh.subMeshCount=s.Faces.Length;
   for(int i=0;i<s.Faces.Length;i++)mesh.SetTriangles(s.Faces[i],i,false);
   mesh.RecalculateBounds();return Live(current,mesh);
  }catch{UnityEngine.Object.Destroy(mesh);throw;}
 }
 internal void DiscardStage(){if(!identity&&shown!=null)UnityEngine.Object.Destroy(shown);}
 internal void Write(BinaryWriter w){
  w.Write(style);w.Write(digest);w.Write(identity);
  if(identity)return;
  var s=surface;w.Write(s.Name);FinalFitWire.Array(w,s.Points);FinalFitWire.Array(w,s.Normals);
  FinalFitWire.Array(w,s.Uv);FinalFitWire.Array(w,s.Detail);
  w.Write(s.Tangents.Length);
  foreach(var t in s.Tangents){w.Write(t.x);w.Write(t.y);w.Write(t.z);w.Write(t.w);}
  w.Write(s.Faces.Length);foreach(var slot in s.Faces)FinalFitWire.Array(w,slot);
 }
 internal static FinalSoftHair59 Read(BinaryReader r){
  var style=r.ReadString();var digest=r.ReadString();bool identity=r.ReadBoolean();
  if(string.IsNullOrEmpty(style)||digest.Length!=64||!digest.All(Uri.IsHexDigit))throw new InvalidDataException("Invalid final hair identity");
  if(identity)return new(style,digest,true,null,null,null);
  var name=r.ReadString();var p=FinalFitWire.Vectors(r);int count=p.Length;
  var n=FinalFitWire.Vectors(r,count);var uv=FinalFitWire.Uvs(r,count);var detail=FinalFitWire.Array<Vector2>(r);
  int tCount=r.ReadInt32();
  if(count==0||detail.Length!=0&&detail.Length!=count||detail.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y))||
     tCount!=count||(long)tCount*16>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("Invalid final hair attributes");
  var tangents=new Vector4[tCount];
  for(int i=0;i<tCount;i++){
   var t=new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
   if(!float.IsFinite(t.x)||!float.IsFinite(t.y)||!float.IsFinite(t.z)||!float.IsFinite(t.w))throw new InvalidDataException("Invalid hair tangent");
   tangents[i]=t;
  }
  int slots=FinalFitWire.Count(r,4);if(slots==0)throw new InvalidDataException("Missing hair slots");
  var faces=new int[slots][];
  for(int i=0;i<slots;i++){
   faces[i]=FinalFitWire.Array<int>(r);
   if(faces[i].Length%3!=0||faces[i].Any(j=>(uint)j>=(uint)count))throw new InvalidDataException("Invalid hair slot");
  }
  return new(style,digest,false,null,null,new(name,p,n,uv,detail,tangents,faces));
 }
}
