using System.Runtime.CompilerServices;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// The installed FA owns appearance, state and clock. This reader does not roll
// random styles or derive expressions independently from mood/job names.
static class FaceSource47 {
 public static long ReloadBytes,GraphicBytes;
 public static bool Requested=>(!PlaybackMod.ReviewSession || GenCommandLine.CommandLineArgPassed("ratkinfaceparts47"));
 public sealed class Channel {
  public string name,type,shape;public Color color,color2;public Vector3 offset,left,right;
  public string basicPath,coverPath,bottomPath,coverMask,leftPath,rightPath;public Color resolvedColor,resolvedColor2;
 }
 public sealed class Snapshot {public int pawn,tick;public bool complete;public Channel[] channels;}
 public static object Evidence(Snapshot s)=>new{s.pawn,s.tick,s.complete,channels=s.channels.Select(c=>new{c.name,c.type,c.shape,color=new[]{c.color.r,c.color.g,c.color.b,c.color.a},color2=new[]{c.color2.r,c.color2.g,c.color2.b,c.color2.a},offset=new[]{c.offset.x,c.offset.y,c.offset.z},left=new[]{c.left.x,c.left.y,c.left.z},right=new[]{c.right.x,c.right.y,c.right.z},c.basicPath,c.coverPath,c.bottomPath,c.coverMask,c.leftPath,c.rightPath,resolvedColor=new[]{c.resolvedColor.r,c.resolvedColor.g,c.resolvedColor.b,c.resolvedColor.a},resolvedColor2=new[]{c.resolvedColor2.r,c.resolvedColor2.g,c.resolvedColor2.b,c.resolvedColor2.a}}).ToArray()};
 sealed class Binding {
  public Type type;public string name;
  public Func<object,string> style;public Func<object,Def> shape;
  public Func<object,Color> authoredColor,color,color2;public Func<object,Vector3> offset,left,right;
  public Func<object,Graphic> basic,cover,bottom,leftGraphic,rightGraphic,rawBasic,rawLeft,rawRight;
  public Action<object> initialize,reload;
 }
 static readonly string[] names={"Head","Brow","Lid","Eyeball","Mouth","Emotion","LidOption"};
 static readonly Dictionary<string,Binding> bindings=new();
 static readonly ConditionalWeakTable<Pawn,object[]> controllers=new();
 static Func<object,T> Getter<T>(Type type,MemberInfo member,T fallback=default){
  if(member==null)return _=>fallback;
  var p=Expression.Parameter(typeof(object));var x=Expression.Convert(p,type);
  Expression body=member is FieldInfo f?Expression.Field(x,f):Expression.Property(x,(PropertyInfo)member);
  return Expression.Lambda<Func<object,T>>(Expression.Convert(body,typeof(T)),p).Compile();
 }
 static Func<object,T> Method<T>(Type type,string name){var p=Expression.Parameter(typeof(object));return Expression.Lambda<Func<object,T>>(Expression.Call(Expression.Convert(p,type),AccessTools.Method(type,name)),p).Compile();}
 static Action<object> Action(Type type,string name){var p=Expression.Parameter(typeof(object));return Expression.Lambda<Action<object>>(Expression.Call(Expression.Convert(p,type),AccessTools.Method(type,name)),p).Compile();}
 static Func<object,Graphic> GraphicGetter(Type type,string layer){
  var m=AccessTools.Method(type,"GetGraphic");var args=m.GetParameters();var p=Expression.Parameter(typeof(object));
  return Expression.Lambda<Func<object,Graphic>>(Expression.Call(Expression.Convert(p,type),m,Expression.Constant(Enum.Parse(args[0].ParameterType,layer)),Expression.Constant(Enum.ToObject(args[1].ParameterType,1))),p).Compile();
 }
 static Func<object,Graphic> RawGraphicGetter(Type type,string layer){
  // Native GetGraphic returns null for hidden animation layers. Their appearance
  // still exists; read the current collection instead of retaining yesterday's colour.
  var p=Expression.Parameter(typeof(object));var x=Expression.Convert(p,type);var field=AccessTools.Field(type,"graphicList");var list=Expression.Field(x,field);var types=field.FieldType.GetGenericArguments();var key=Expression.Constant(Enum.Parse(types[0],layer));var graphic=Expression.Property(list,"Item",key);var method=AccessTools.Method(types[1],"GetSubGraphic");var rot=method.GetParameters()[2].ParameterType;
  var call=Expression.Convert(Expression.Call(graphic,method,Expression.Field(x,AccessTools.Field(type,"pawn")),Expression.Field(x,AccessTools.Field(type,"Shape")),Expression.Constant(Enum.ToObject(rot,1))),typeof(Graphic));
  return Expression.Lambda<Func<object,Graphic>>(Expression.Condition(Expression.Call(list,"ContainsKey",null,key),call,Expression.Constant(null,typeof(Graphic))),p).Compile();
 }
 static Binding GetBinding(string name){
  if(bindings.TryGetValue(name,out var b))return b;
  var type=AccessTools.TypeByName("FacialAnimation."+name+"ControllerComp");if(type==null)return null;
  b=new(){type=type,name=name,style=Getter<string>(type,AccessTools.Property(type,"FaceTypeDefName")),shape=Getter<Def>(type,AccessTools.Field(type,"Shape")),authoredColor=Getter<Color>(type,AccessTools.Property(type,"FaceColor")),color=Method<Color>(type,"GetCurrentColor"),color2=Getter<Color>(type,AccessTools.Property(type,"FaceSecondColor"),Color.clear),offset=Getter<Vector3>(type,AccessTools.Field(type,"Offset")),left=Getter<Vector3>(type,AccessTools.Field(type,"OffsetL")),right=Getter<Vector3>(type,AccessTools.Field(type,"OffsetR")),basic=GraphicGetter(type,"Basic"),cover=GraphicGetter(type,"Cover"),bottom=GraphicGetter(type,"Bottom"),initialize=Action(type,"InitializeIfNeed"),reload=Action(type,"ReloadIfNeed")};
  b.leftGraphic=GraphicGetter(type,"L_Basic");b.rightGraphic=GraphicGetter(type,"R_Basic");if(name=="Eyeball"){b.rawBasic=RawGraphicGetter(type,"Basic");b.rawLeft=RawGraphicGetter(type,"L_Basic");b.rawRight=RawGraphicGetter(type,"R_Basic");}bindings.Add(name,b);return b;
 }
 static object[] Controllers(Pawn p)=>controllers.GetValue(p,BindControllers);
 static object[] BindControllers(Pawn p){
  var found=new object[names.Length];for(int i=0;i<names.Length;i++){var b=GetBinding(names[i]);if(b!=null)found[i]=p.AllComps.FirstOrDefault(c=>b.type.IsInstanceOfType(c));}
  return found;
 }
 public static Snapshot CreateSnapshot()=>new(){channels=names.Select(n=>new Channel{name=n}).ToArray()};
 internal static object BookLidController(Pawn p)=>Controllers(p)[Array.IndexOf(names,"Lid")];
 internal static void InitBookControllers(Pawn p){
  var cs=Controllers(p);
  for(int i=0;i<names.Length;i++){
   var binding=GetBinding(names[i]);
   if(cs[i]==null || binding==null)throw new InvalidDataException("Missing pawn face channel "+names[i]);
   binding.initialize(cs[i]);
  }
 }
 static class BookEyeOrder {
  static readonly Func<bool> swapped = Bind();
  internal static bool Swapped => swapped();
  static Func<bool> Bind(){
   var mod = AccessTools.TypeByName("FacialAnimation.FacialAnimationMod");
   var settings = AccessTools.Field(mod,"Settings") ?? throw new MissingFieldException("FacialAnimationMod.Settings");
   var opt = AccessTools.Field(settings.FieldType,"SwitchLeftAndRightEyes") ?? throw new MissingFieldException("SwitchLeftAndRightEyes");
   return Expression.Lambda<Func<bool>>(Expression.Field(Expression.Field(null, settings), opt)).Compile();
  }
 }
 internal static Snapshot ReadBookChannels(Pawn pawn, Snapshot result, int tick) {
  var cs = Controllers(pawn);
  result.complete = false;
  for (int i = 0; i < names.Length; i++) {
   var binding = GetBinding(names[i]);
   var component = cs[i];
   if (component == null || binding == null) throw new InvalidDataException("Missing preview face channel " + names[i]);
   var row = result.channels[i];
   row.type = binding.style(component);
   row.shape = binding.shape(component)?.defName;
   if (row.type == null || row.shape == null) throw new InvalidDataException("Incomplete preview face channel " + names[i]);
   row.color = binding.authoredColor(component);
   row.color2 = binding.color2(component);
   row.offset = binding.offset(component);
   row.left = binding.left(component);
   row.right = binding.right(component);
   row.resolvedColor = row.color;
   row.resolvedColor2 = row.color2;
   // Native L_Basic uses secondary and R_Basic primary, before FA's eye swap.
   if (nameIsEye(names[i]) && !BookEyeOrder.Swapped)
    (row.resolvedColor, row.resolvedColor2) = (row.color2, row.color);
  }
  result.pawn = pawn.thingIDNumber;
  result.tick = tick;
  result.complete = true;
  return result;
 }
 public static Snapshot Read(Pawn p)=>Fill(p,CreateSnapshot());
 public static Snapshot Fill(Pawn p,Snapshot result){
  var cs=Controllers(p);var rows=result.channels;bool complete=true;
  for(int i=0;i<rows.Length;i++){
   var o=cs[i];var b=GetBinding(names[i]);if(o==null||b==null){complete=false;continue;}
   long before=GC.GetAllocatedBytesForCurrentThread();b.initialize(o);b.reload(o);ReloadBytes+=GC.GetAllocatedBytesForCurrentThread()-before;before=GC.GetAllocatedBytesForCurrentThread();var basic=b.basic(o);var cover=b.cover(o);var bottom=b.bottom(o);
   var row=rows[i];row.type=b.style(o);row.shape=b.shape(o)?.defName;row.color=b.color(o);row.color2=b.color2(o);row.offset=b.offset(o);row.left=b.left(o);row.right=b.right(o);row.basicPath=basic?.path;row.coverPath=cover?.path;row.bottomPath=bottom?.path;
   if(basic!=null){row.resolvedColor=basic.Color;row.resolvedColor2=basic.ColorTwo;}
   var lg=b.leftGraphic(o);var rg=b.rightGraphic(o);rows[i].coverMask=cover?.maskPath;rows[i].leftPath=lg?.path;rows[i].rightPath=rg?.path;
   if(nameIsEye(b.name)){var raw=b.rawBasic(o);row.resolvedColor=raw?.Color??row.color;row.resolvedColor2=raw?.ColorTwo??row.color2;var rawL=b.rawLeft(o);var rawR=b.rawRight(o);if(rawL!=null)row.resolvedColor=rawL.Color;if(rawR!=null)row.resolvedColor2=rawR.Color;}
   GraphicBytes+=GC.GetAllocatedBytesForCurrentThread()-before;
   complete&=rows[i].type!=null&&rows[i].shape!=null;
  }
  result.pawn=p.thingIDNumber;result.tick=Find.TickManager.TicksGame;result.complete=complete;return result;
 }
 static bool nameIsEye(string s)=>s=="Eyeball";
 public static void ApplyFixtureFrame(Pawn p){
  var frameType=AccessTools.TypeByName("FacialAnimation.FaceAnimationDef+AnimationFrame");var frame=Activator.CreateInstance(frameType);var cs=Controllers(p);
  foreach(var f in frameType.GetFields())if(f.FieldType==typeof(Vector3))f.SetValue(frame,Vector3.zero);
  for(int i=0;i<names.Length;i++){
   var name=names[i];string field=char.ToLowerInvariant(name[0])+name.Substring(1)+"ShapeDef";
   AccessTools.Field(frameType,field).SetValue(frame,GetBinding(name).shape(cs[i]));
  }
  var mapperType=AccessTools.TypeByName("FacialAnimation.AnimationFrameMapper");var mapper=Activator.CreateInstance(mapperType,new object[]{p});
  AccessTools.Method(mapperType,"ApplyFrame").Invoke(mapper,new object[]{frame,true});
 }
 // Isolated fixture only. Runtime selection never calls these setters.
 public static void SetLayerVisible(Pawn p,string name,string layer,bool visible){int i=Array.IndexOf(names,name);var b=GetBinding(name);var m=AccessTools.Method(b.type,"SetVisible");m.Invoke(Controllers(p)[i],new[]{Enum.Parse(m.GetParameters()[0].ParameterType,layer),(object)visible});}
 public static void SetEyeColors(Pawn p,Color left,Color right){var b=GetBinding("Eyeball");var o=Controllers(p)[3];AccessTools.Property(b.type,"FaceColor").SetValue(o,left);AccessTools.Property(b.type,"FaceSecondColor").SetValue(o,right);AccessTools.Method(b.type,"SetDirty").Invoke(o,null);b.reload(o);}
 public static void SetEyeOffset(Pawn p,Vector3 value){var b=GetBinding("Eyeball");AccessTools.Field(b.type,"Offset").SetValue(Controllers(p)[3],value);}
 public static void SetAppearance(Pawn p,string name,string style){
  int i=Array.IndexOf(names,name);var b=GetBinding(name);var c=Controllers(p)[i];b.initialize(c);AccessTools.Property(b.type,"FaceTypeDefName").SetValue(c,style);AccessTools.Method(b.type,"SetDirty").Invoke(c,null);b.reload(c);p.Drawer.renderer.SetAllGraphicsDirty();
 }
 public static void SetFixture(Pawn p,string name,string style=null,string shape="normal",Color? color=null){
  int i=Array.IndexOf(names,name);var b=GetBinding(name);var c=Controllers(p)[i];if(c==null)throw new Exception("Missing actual FA controller "+name);
  b.initialize(c);
  if(style!=null)AccessTools.Property(b.type,"FaceTypeDefName").SetValue(c,style);
  if(color.HasValue)AccessTools.Property(b.type,"FaceColor").SetValue(c,color.Value);
  var set=AccessTools.Method(b.type,"SetShape");var def=GenDefDatabase.GetDef(set.GetParameters()[0].ParameterType,shape,true);set.Invoke(c,new object[]{def});
  AccessTools.Method(b.type,"SetDirty").Invoke(c,null);b.reload(c);p.Drawer.renderer.SetAllGraphicsDirty();
 }
}
