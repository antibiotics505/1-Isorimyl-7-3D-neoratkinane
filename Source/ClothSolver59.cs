using System.Numerics;
namespace RatkinFacePlaybackTest;

// Small cloth control mesh. Render vertices, UVs and source folds are separate.
// XPBD distance constraints follow Matthias Muller's Ten Minute Physics 14;
// project-specific moving anchors, contact callback and bounded rest attraction.
sealed class ClothSolver59 {
 readonly record struct Edge(int A,int B,float Length,float Compliance);
 readonly Edge[] edges;readonly Vector3[] previous,velocity,contactNormal;readonly float[] inverseMass,lambda;
 public readonly Vector3[] Rest,Position;public int Contacts;public float MaxStretch;
 public ClothSolver59(Vector3[] rest,int[] triangles,float[] mass){
  Rest=(Vector3[])rest.Clone();Position=(Vector3[])rest.Clone();previous=new Vector3[rest.Length];velocity=new Vector3[rest.Length];contactNormal=new Vector3[rest.Length];inverseMass=mass;
  var adjacency=new Dictionary<(int,int),int>();var constraints=new List<Edge>();
  for(int i=0;i<triangles.Length;i+=3)for(int k=0;k<3;k++){
   int a=triangles[i+k],b=triangles[i+(k+1)%3],opposite=triangles[i+(k+2)%3];var key=a<b?(a,b):(b,a);
   if(adjacency.TryGetValue(key,out int other)){
    if(other!=opposite){float length=Vector3.Distance(rest[other],rest[opposite]);constraints.Add(new(other,opposite,length,.001f*length*length));}
   }else{adjacency.Add(key,opposite);constraints.Add(new(a,b,Vector3.Distance(rest[a],rest[b]),0));}
  }
  edges=constraints.ToArray();lambda=new float[edges.Length];
 }
 public void Reset(Vector3[] targets){Array.Copy(targets,Position,Position.Length);Array.Clear(velocity);}
 public void Settle(Vector3[] targets,Func<Vector3,Vector3> project){
  Reset(targets);
  for(int i=0;i<60;i++)Step(1f/60,Vector3.Zero,targets,project);
  Array.Clear(velocity);
 }
 public void Rebase(Matrix4x4 transform){
  for(int i=0;i<Position.Length;i++){Position[i]=Vector3.Transform(Position[i],transform);velocity[i]=Vector3.TransformNormal(velocity[i],transform);}
 }
 public void Step(float elapsed,Vector3 gravity,Vector3[] anchors,Func<Vector3,Vector3> project){
  if(elapsed<=0)return;
  int steps=(int)MathF.Ceiling(elapsed*240);float dt=elapsed/steps;Contacts=0;
  for(int sub=0;sub<steps;sub++){
   Array.Clear(lambda);Array.Clear(contactNormal);
   for(int i=0;i<Position.Length;i++){
    previous[i]=Position[i];
    if(inverseMass[i]==0){Position[i]=anchors[i];velocity[i]=Vector3.Zero;continue;}
    velocity[i]+=(gravity+(anchors[i]-Position[i])*10f)*dt;
    velocity[i]*=MathF.Exp(-2f*dt);Position[i]+=velocity[i]*dt;
   }
   for(int pass=0;pass<6;pass++){
    for(int e=0;e<edges.Length;e++){
     var edge=edges[e];
     float wa=inverseMass[edge.A],wb=inverseMass[edge.B],sum=wa+wb;if(sum==0)continue;
     var delta=Position[edge.B]-Position[edge.A];float length=delta.Length();if(length<1e-7f)continue;
     float alpha=edge.Compliance/(dt*dt),increment=(length-edge.Length+alpha*lambda[e])/(sum+alpha);lambda[e]-=increment;
     var correction=delta*(increment/length);
     Position[edge.A]+=correction*wa;Position[edge.B]-=correction*wb;
    }
    for(int i=0;i<Position.Length;i++)if(inverseMass[i]>0){
     var corrected=project(Position[i]);var correction=corrected-Position[i];if(correction.LengthSquared()>1e-12f){Contacts++;contactNormal[i]+=correction;}
     Position[i]=corrected;
    }
    // Endpoint contact alone can let a long edge cut across a shoulder or bag.
    foreach(var edge in edges)if(edge.Compliance==0){
     float wa=inverseMass[edge.A],wb=inverseMass[edge.B],sum=wa+wb;if(sum==0)continue;
     var middle=(Position[edge.A]+Position[edge.B])*.5f;var correction=project(middle)-middle;
     if(correction.LengthSquared()>1e-12f){Position[edge.A]+=correction*(2*wa/sum);Position[edge.B]+=correction*(2*wb/sum);contactNormal[edge.A]+=correction;contactNormal[edge.B]+=correction;Contacts++;}
    }
   }
   for(int i=0;i<Position.Length;i++)if(inverseMass[i]>0){
    var corrected=project(Position[i]);var correction=corrected-Position[i];
    if(correction.LengthSquared()>1e-12f){Contacts++;contactNormal[i]+=correction;}Position[i]=corrected;
   }
   for(int i=0;i<Position.Length;i++)if(inverseMass[i]>0){
    velocity[i]=(Position[i]-previous[i])/dt;
    // Outfit contact must not turn the initial separation into a launch impulse.
    if(contactNormal[i].LengthSquared()>1e-12f){var normal=Vector3.Normalize(contactNormal[i]);velocity[i]-=normal*Vector3.Dot(velocity[i],normal);velocity[i]*=.85f;}
   }
  }
  MaxStretch=1;
  foreach(var edge in edges)if(edge.Compliance==0&&edge.Length>1e-6f)MaxStretch=Math.Max(MaxStretch,Vector3.Distance(Position[edge.A],Position[edge.B])/edge.Length);
 }
}
