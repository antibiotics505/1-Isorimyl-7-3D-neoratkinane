using RatkinFacePlaybackTest;
using UnityEngine;
namespace Verse { public class DefModExtension{} }
namespace UnityEngine {
 public record struct Vector3(float x,float y,float z) {
  public static Vector3 zero=>new(); public static Vector3 forward=>new(0,0,1);
  public static Vector3 operator +(Vector3 p,Vector3 q)=>new(p.x+q.x,p.y+q.y,p.z+q.z);
  public static Vector3 operator -(Vector3 p,Vector3 q)=>new(p.x-q.x,p.y-q.y,p.z-q.z);
  public static Vector3 operator *(Vector3 p,float k)=>new(p.x*k,p.y*k,p.z*k);
  public static Vector3 Scale(Vector3 p,Vector3 q)=>new(p.x*q.x,p.y*q.y,p.z*q.z);
  public static float Dot(Vector3 p,Vector3 q)=>p.x*q.x+p.y*q.y+p.z*q.z;
 }
 public record struct Bounds(Vector3 center,Vector3 size){
  public Vector3 extents=>size*.5f; public Vector3 min=>center-extents; public Vector3 max=>center+extents; }
 public record struct Quaternion(float x,float y,float z,float w) {
  public static Quaternion identity=>new(0,0,0,1);
  public static Quaternion Euler(float x,float y,float z)=>identity;
  public static Quaternion AngleAxis(float angle,Vector3 axis)=>throw new InvalidOperationException();
  public static Quaternion operator *(Quaternion a,Quaternion b)=>throw new InvalidOperationException(); }
 public static class Mathf { public static float Abs(float n)=>MathF.Abs(n); }
}
namespace RatkinFacePlaybackTest {
 static class AssetCompatibility { public static void Fault(string g,string k,Exception e)=>throw e; }
 static class SharedApparel { public static int Revision()=>0;public static void RegisterSlot(string id,bool exclusive,double? layer){}public static double? DeclaredLayer(IEnumerable<string> ids)=>null; }
}
class Program{
 static int Main(){
    var input=new List<(float x,int count)>();
    var currentBody=new Bounds(new(),new(1,1,1));
    EquipmentMountSlots59.RegisterRule("custom.fit",(a,b)=>a);
    EquipmentMountSlots59.RegisterClearance("custom.clearance",i=>new[]{Vector3.zero});
    EquipmentMountSlots59.RegisterComposition("custom.composition",i=>{
        input.Add((i.Item.Anchor.Position.x,i.Neighbours.Count));return new[]{new EquipmentMountOrientation59(i.Item.Anchor.Rotation,0)};
    });
    var requests=new List<EquipmentMountRequest59>();
    for(int i=0;i<3;i++){
        string slot=$"slot{i}";
        EquipmentMountSlots59.RegisterSlot(slot,"custom.fit",new(new(i,0,0),Quaternion.identity),i<2?"same":"different","custom.clearance",new(0,0,0),null,"custom.composition");
        requests.Add(new(i.ToString(),slot,a=>new[]{new Bounds(a.Position,new(.1f,.1f,.1f))}));
    }
    var placed=EquipmentMountSlots59.Place(new(currentBody,currentBody),requests,Array.Empty<Bounds>());
    Console.WriteLine($"placed {placed.Count}, clearance {string.Join(',',placed.Select(p=>p.ClearanceMet))}, same/same/different area neighbour counts {string.Join(',',input.Select(t=>t.count))}");

    bool byArea=placed.Count==3&&placed.All(p=>p.ClearanceMet)&&input.SequenceEqual(new (float,int)[]{(0,0),(1,1),(2,0)});
    EquipmentMountAnchor59 Origin(float z)=>new(new(0,0,z),Quaternion.identity);
    EquipmentMountRequest59 Request(string id,string slot,float rank)=>new(id,slot,a=>new[]{new Bounds(a.Position,new(.10f,.10f,.10f))},null,rank);
    EquipmentMountSlots59.RegisterSlot("rear","custom.fit",Origin(0),"rear",EquipmentMountSlots59.BackClearance,new(0,0,.3f),null,EquipmentMountSlots59.BackComposition);
    var rear=EquipmentMountSlots59.Place(new(currentBody,currentBody),new[]{Request("a-outer","rear",10),Request("z-inner","rear",-1)},Array.Empty<Bounds>());
    bool rankedRear=rear.Count==2&&rear[0].ItemId=="z-inner"&&rear[1].ItemId=="a-outer"&&rear[1].Placement.Anchor.Position.z<rear[0].Placement.Anchor.Position.z&&rear.All(r=>r.ClearanceMet);
    Console.WriteLine($"built-in back ranking and depth preserved={rankedRear}");
    EquipmentMountSlots59.RegisterSlot("foreign","custom.fit",Origin(-1),"mixed","custom.clearance",new(),null,"custom.composition");
    EquipmentMountSlots59.RegisterSlot("otherRear","custom.fit",Origin(1),"mixed",EquipmentMountSlots59.BackClearance,new(),null,"custom.composition");
    input.Clear();
    var mixed=EquipmentMountSlots59.Place(new(currentBody,currentBody),new[]{Request("first","foreign",0),Request("next","otherRear",10)},Array.Empty<Bounds>());
    bool skipsForeignDepth=mixed.Count==2&&mixed.All(r=>r.ClearanceMet)&&mixed[1].Placement.Anchor.Position.z==1;
    Console.WriteLine($"mixed area avoids imposing rear-depth restrictions on independent policies={skipsForeignDepth}");
    bool mixedPeers=input.Select(t=>t.count).SequenceEqual(new[]{0,1});
    Console.WriteLine($"mixed clearance registry ids in one area observe peers={mixedPeers}");
    return byArea&&rankedRear&&skipsForeignDepth&&mixedPeers?0:1;
 }
}
