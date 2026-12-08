using System.Numerics;
namespace RatkinFacePlaybackTest;

// One garment field for every hairstyle. Restrict changes to its covered cap;
// lower hair is preserved for a separate cloth collision path. Offline candidate.
sealed class HeadwearFit59 {
 public string defName{get;set;}public string sourceSHA256{get;set;}
 public string meshFile{get;set;}public string meshSHA256{get;set;}
 public string drapeFile{get;set;}
 public bool rigidHelmet{get;set;}public bool opaqueFace{get;set;}public bool napeHair{get;set;}
 public float[][] hairRim{get;set;}
 public bool adaptBand{get;set;}public float bandHeight{get;set;}
 public float crownRadius{get;set;}
 public string hairContactField{get;set;}
 public float[] hairContactMin{get;set;}
 public float[] hairContactMax{get;set;}
 public sealed class HairContactVariant {
  public string texture{get;set;}
  public string meshSha256{get;set;}
  public float[] min{get;set;}
  public float[] max{get;set;}
 }
 public Dictionary<string,HairContactVariant> hairContactByStyle{get;set;}
 public ScalpPin59 scalpPin{get;set;}
 // A small cap sits on the natural crown; the source hair remains untouched.
 public float CrownLift(Vector3[] hair){
  float radius=crownRadius*.46f,cy=centerY*.46f;
  return hair.Where(p=>p.X*p.X+(p.Z+cy)*(p.Z+cy)<=radius*radius).Max(p=>p.Y)-(capHeight+.008f)*.46f;
 }

 public Dictionary<string,float[][]> earPoses{get;set;}
 public int heightCount{get;set;}public int angleCount{get;set;}
 public float low{get;set;}public float high{get;set;}public float centerY{get;set;}public float inset{get;set;}
 public float[] radii{get;set;}public float[] coverage{get;set;}
 public float hiddenLow{get;set;}public float hiddenBlend{get;set;}public float frontLimit{get;set;}public float frontBlend{get;set;}public float capHeight{get;set;}public float maxHiddenMove{get;set;}
 static float Smooth(float value){value=Math.Clamp(value,0,1);return value*value*(3-2*value);}
 public int[] BandCore(Vector3[] points,int[] triangles){
  // Weld only for connectivity analysis; the actual source vertices stay intact.
  var parent=Enumerable.Range(0,points.Length).ToArray();var same=new Dictionary<(int,int,int),int>();
  int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
  foreach(int i in triangles.Distinct()){var p=points[i];var key=((int)MathF.Round(p.X/.0000046f),(int)MathF.Round(p.Y/.0000046f),(int)MathF.Round(p.Z/.0000046f));if(same.TryGetValue(key,out int old))parent[Find(i)]=Find(old);else same.Add(key,i);}
  for(int i=0;i<triangles.Length;i+=3){int root=Find(triangles[i]);parent[Find(triangles[i+1])]=root;parent[Find(triangles[i+2])]=root;}
  var groups=triangles.Distinct().GroupBy(Find).OrderByDescending(g=>g.Count()).ToArray();
  var cap=groups.FirstOrDefault(g=>g.Any(i=>points[i].X<0)&&g.Any(i=>points[i].X>0)&&g.Max(i=>points[i].Y)>bandHeight*.46f)??groups[0];int selected=cap.Key;
  var result=new List<int>();for(int i=0;i<triangles.Length;i+=3)if(Find(triangles[i])==selected){result.Add(triangles[i]);result.Add(triangles[i+1]);result.Add(triangles[i+2]);}return result.ToArray();
 }
 public float[] BandOffsets(Vector3[] hair,int[] triangles){
  var peak=new float[angleCount];
  foreach(var v in triangles.Distinct().Select(i=>hair[i])){
   float height=v.Y/.46f;if(MathF.Abs(height-bandHeight)>.04f)continue;
   float x=v.X/.46f,y=-v.Z/.46f-centerY;float angle=MathF.Atan2(x,y);if(angle<0)angle+=2*MathF.PI;
   int i=(int)(angle*angleCount/(2*MathF.PI))%angleCount;peak[i]=Math.Max(peak[i],MathF.Sqrt(x*x+y*y));
  }
  var surface=new float[angleCount];var basis=new float[angleCount];
  for(int i=0;i<angleCount;i++){float sum=0,count=0;for(int h=0;h<heightCount;h++)if(coverage[h*angleCount+i]>=.99f){sum+=radii[h*angleCount+i];count++;}basis[i]=count>0?sum/count:0;}
  var original=(float[])basis.Clone();
  for(int i=0;i<angleCount;i++)if(original[i]==0){int left=1,right=1;while(original[(i-left+angleCount)%angleCount]==0)left++;while(original[(i+right)%angleCount]==0)right++;basis[i]=(original[(i-left+angleCount)%angleCount]*right+original[(i+right)%angleCount]*left)/(left+right);}
  // At the sides/back follow the first scalp-hair layer, inside loose tails.
  // Plane intersections avoid treating the outer ponytail as head circumference.
  var inner=new float[angleCount];
  Span<Vector2> cut=stackalloc Vector2[3];
  foreach(float height in new[]{bandHeight-.025f,bandHeight,bandHeight+.025f}){
   var segments=new List<(Vector2,Vector2)>();
   for(int k=0;k<triangles.Length;k+=3){
    int count=0;
    for(int edge=0;edge<3;edge++){
     var a=hair[triangles[k+edge]]/.46f;var b=hair[triangles[k+(edge+1)%3]]/.46f;
     if((a.Y<=height&&b.Y>height)||(b.Y<=height&&a.Y>height)){float t=(height-a.Y)/(b.Y-a.Y);var q=a+(b-a)*t;cut[count++]=new(q.X,-q.Z-centerY);}
    }
    if(count==2)segments.Add((cut[0],cut[1]));
   }
   for(int i=0;i<angleCount;i++){
    float angle=i*2*MathF.PI/angleCount;var d=new Vector2(MathF.Sin(angle),MathF.Cos(angle));float nearest=float.PositiveInfinity;
    foreach(var (a,b) in segments){var e=b-a;float determinant=d.X*e.Y-d.Y*e.X;if(MathF.Abs(determinant)<1e-9f)continue;float ray=(a.X*e.Y-a.Y*e.X)/determinant,u=(a.X*d.Y-a.Y*d.X)/determinant;if(ray>.12f&&u>=0&&u<=1)nearest=Math.Min(nearest,ray);}
    if(float.IsFinite(nearest))inner[i]=Math.Max(inner[i],nearest+.025f);
   }
  }
  for(int i=0;i<angleCount;i++){
   float value=0;for(int j=-4;j<=4;j++)value=Math.Max(value,peak[(i+j+angleCount)%angleCount]);
   if(MathF.Cos(i*2*MathF.PI/angleCount)>-.2f&&inner[i]>0)value=inner[i];
   surface[i]=value>0?value:basis[i];
  }
  var delta=new float[angleCount];
  for(int i=0;i<angleCount;i++)delta[i]=(surface[(i-2+angleCount)%angleCount]+2*surface[i]+surface[(i+2)%angleCount])/4+.012f-basis[i];
  return delta;
 }
 public Vector3 BandPoint(Vector3 runtime,float[] offsets){
  var p=new Vector3(runtime.X,-runtime.Z,runtime.Y)/.46f;float x=p.X,y=p.Y-centerY,r=MathF.Sqrt(x*x+y*y);
  float angle=MathF.Atan2(x,y);if(angle<0)angle+=2*MathF.PI;float f=angle*angleCount/(2*MathF.PI);int i=(int)f;float d=offsets[i]*(1-f+i)+offsets[(i+1)%angleCount]*(f-i);
  p.X+=x/r*d;p.Y+=y/r*d;return new Vector3(p.X,p.Z,-p.Y)*.46f;
 }
 // The opening heights run from the nape around either side to the brow.
 // Only the short run into the shell is tucked. Original ends below that run
 // keep their positions, colour, UVs, and the shape of their hair ornaments.
 public Vector3 HelmetHair(Vector3 runtime, out bool hidden){
  var p=new Vector3(runtime.X,-runtime.Z,runtime.Y)/.46f;
  float dx=p.X,dy=p.Y-centerY,r=MathF.Sqrt(dx*dx+dy*dy);
  float arc=MathF.Atan2(MathF.Abs(dx),dy)*(hairRim.Length-1)/MathF.PI;
  int left=Math.Min((int)arc,hairRim.Length-2);
  float t=arc-left;var a=hairRim[left];var b=hairRim[left+1];
  float rim=a[0]+(b[0]-a[0])*t, inner=a[1]+(b[1]-a[1])*t;
  if(napeHair){
   float front=Smooth((-dy/Math.Max(r,1e-6f)+.10f)/.70f);
   inner+=(.14f-inner)*front;
  }
  hidden=p.Z>rim+.035f;
  float tuck=Smooth((p.Z-rim+.115f)/.115f);
  if(tuck<=0||r<1e-6f)return runtime;
  float factor=1-Math.Max(0,1-inner/r)*tuck;
  p.X=dx*factor;p.Y=centerY+dy*factor;
  p.Z=Math.Min(p.Z,rim+.038f);
  return new Vector3(p.X,p.Z,-p.Y)*.46f;
 }

 public Vector3 Fit(Vector3 runtime,float[] offsets=null){
  var p=new Vector3(runtime.X,-runtime.Z,runtime.Y)/.46f;
  if(p.Z<=hiddenLow||p.Z<=low||p.Z>=high)return runtime;
  float region=Smooth((p.Z-hiddenLow)/hiddenBlend)*Math.Max(Smooth((p.Y-frontLimit)/frontBlend),Smooth((p.Z-capHeight)/hiddenBlend));
  if(region==0)return runtime;
  float dx=p.X,dy=p.Y-centerY,radius=MathF.Sqrt(dx*dx+dy*dy);if(radius<1e-6f)return runtime;
  float angle=MathF.Atan2(dx,dy);if(angle<0)angle+=2*MathF.PI;
  float fa=angle*angleCount/(2*MathF.PI),fh=(p.Z-low)/(high-low)*(heightCount-1);int a=(int)fa,b=(a+1)%angleCount,h=(int)fh;
  int ia=h*angleCount+a,ib=h*angleCount+b,ic=(h+1)*angleCount+a,id=(h+1)*angleCount+b;
  float x=fa-a,y=fh-h,wa=(1-x)*(1-y)*coverage[ia],wb=x*(1-y)*coverage[ib],wc=(1-x)*y*coverage[ic],wd=x*y*coverage[id],weight=wa+wb+wc+wd;
  if(weight<=0)return runtime;
  float cover=(radii[ia]*wa+radii[ib]*wb+radii[ic]*wc+radii[id]*wd)/weight;
  if(offsets!=null)cover+=offsets[a]*(1-x)+offsets[b]*x;
  if(offsets!=null&&radius-cover>.07f)return runtime;
  float amount=Math.Min(maxHiddenMove,Math.Max(0,radius-cover+inset))*Smooth(weight)*region;
  if(amount==0)return runtime;
  p.X-=dx/radius*amount;p.Y-=dy/radius*amount;
  return new Vector3(p.X,p.Z,-p.Y)*.46f;
 }
}
