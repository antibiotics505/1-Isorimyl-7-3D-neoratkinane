using SharedFigureRuntime.Contracts;
using System.Text.Json;
using UnityEngine;

namespace RatkinFacePlaybackTest;

static partial class RigidClothingFit59 {
 internal static object Provider {get;set;}

 internal static (Vector3[] positions,Vector3[] normals,RigidPoseDiagnosticV1[] poses,bool pass,string reason) FitSnapshot(
  Vector3[] points,Vector3[] normals,int[] triangles,int[] labels,
  IEnumerable<(object Identity,Func<(Vector3[] Points,int[] Triangles)> Snapshot)> contacts,
  PanelRule[] rules,JointRule joint,CancellationToken cancellation)=>
  ApparelContactV1.FitRigid(Provider,points,normals,triangles,labels,contacts,JsonSerializer.Serialize(rules),
   joint==null?null:JsonSerializer.Serialize(joint),cancellation);

 public static (Vector3[] positions,Vector3[] normals,object[] poses,bool pass,string reason) Fit(
  Part source,int[] labels,Part body,IReadOnlyList<Part> lower,PanelRule[] rules,JointRule joint){
  var contacts=lower.Prepend(body).Select(part=>
   ((object)part,(Func<(Vector3[],int[])>)(()=>(
    part.basis,Enumerable.Range(0,part.mesh.subMeshCount).SelectMany(part.mesh.GetIndices).ToArray()))));
  var fitted=FitSnapshot(source.basis,source.normals,source.Topology.SelectMany(t=>t).ToArray(),labels,contacts,rules,joint,default);
  // Preserve the existing Ratkin diagnostics representation for fit consumers.
  var poses=fitted.poses.Select(pose=>(object)new{panel=pose.Panel,angle=pose.Angle,shift=pose.Shift,lengthScale=pose.LengthScale}).ToArray();
  return(fitted.positions,fitted.normals,poses,fitted.pass,fitted.reason);
 }
}
