namespace RatkinFacePlaybackTest;

// Deterministic silhouette landmarks, in the same centred picture units used
// by SpriteSolids. Defs supply purpose and art direction; pixels supply contact.
public static class SpriteWeaponAnalysis59 {
 public readonly record struct Point(float X,float Y);
 public sealed record Result(Point Grip,Point Support,Point Tip,Point Centre,
  Point Min,Point Max,float Length,float Width,float Confidence);
 public static Result Analyse(byte[] alpha,int size,float width,float height,float angle,string kind){
  if(alpha==null||size<2||alpha.Length!=size*size||!float.IsFinite(width)||!float.IsFinite(height)
   ||width<=0||height<=0||!float.IsFinite(angle))return null;
  float rad=angle*MathF.PI/180,fx=MathF.Cos(rad),fy=MathF.Sin(rad);
  var points=new List<(Point P,float U,float V)>();
  float lo=float.PositiveInfinity,hi=float.NegativeInfinity,low=lo,high=hi,x0=lo,y0=lo,x1=hi,y1=hi;
  for(int y=0;y<size;y++)for(int x=0;x<size;x++)if(alpha[y*size+x]>128){
   var p=new Point(((x+.5f)/size-.5f)*width,((y+.5f)/size-.5f)*height);
   float u=p.X*fx+p.Y*fy,v=-p.X*fy+p.Y*fx;
   points.Add((p,u,v));lo=MathF.Min(lo,u);hi=MathF.Max(hi,u);low=MathF.Min(low,v);high=MathF.Max(high,v);
   x0=MathF.Min(x0,p.X);x1=MathF.Max(x1,p.X);y0=MathF.Min(y0,p.Y);y1=MathF.Max(y1,p.Y);
  }
  if(points.Count<8||hi-lo<2*MathF.Max(width,height)/size)return null;
  float length=hi-lo,span=MathF.Max(high-low,MathF.Max(width,height)/size);
  const int bins=48;var min=new float[bins];var max=new float[bins];var count=new int[bins];
  Array.Fill(min,float.PositiveInfinity);Array.Fill(max,float.NegativeInfinity);
  foreach(var p in points){int b=Math.Clamp((int)((p.U-lo)/length*(bins-1)),0,bins-1);min[b]=MathF.Min(min[b],p.V);max[b]=MathF.Max(max[b],p.V);count[b]++;}
  bool ranged=kind is "gun" or "bow",pole=kind=="pole";
  float target=kind=="bow"?.46f:kind=="gun"?.26f:pole?.32f:kind=="thrown"?.5f:.16f;
  float best=float.PositiveInfinity;Point grip=default;float chosenWidth=span;
  foreach(var p in points){
   float q=(p.U-lo)/length;int b=Math.Clamp((int)(q*(bins-1)),0,bins-1);
   if(q<(ranged?.10f:.04f)||q>(ranged?.53f:kind=="thrown"?.85f:.52f))continue;
   float w=max[b]-min[b],centre=(min[b]+max[b])*.5f;
   float score=MathF.Abs(q-target)*2+MathF.Abs(p.V-(ranged?min[b]+w*.28f:centre))/span;
   score+=ranged?(p.V-low)/span*.42f:w/span*.65f;
   if(score<best){best=score;grip=p.P;chosenWidth=w;}
  }
  Point Pick(float q,float v){
   Point chosen=default;float distance=float.PositiveInfinity;
   foreach(var p in points){float du=((p.U-lo)/length-q)*2,dv=(p.V-v)/span;float d=du*du+dv*dv;
    if(d<distance){distance=d;chosen=p.P;}}
   return chosen;
  }
  if(!float.IsFinite(best))return null;
  var tipPoints=points.Where(p=>p.U>=hi-length*.035f).ToArray();
  var tip=new Point(tipPoints.Average(p=>p.P.X),tipPoints.Average(p=>p.P.Y));
  // Support is on an opaque part of the fore-end/shaft, never the alpha hole.
  var support=Pick(pole?.58f:.64f,ranged?low+span*.38f:(low+high)*.5f);
  float confidence=Math.Clamp(.55f+.35f*(1-chosenWidth/span),.3f,.9f);
  return new(grip,support,tip,new((x0+x1)*.5f,(y0+y1)*.5f),new(x0-width/size*.5f,y0-height/size*.5f),
   new(x1+width/size*.5f,y1+height/size*.5f),length,span,confidence);
 }
}
