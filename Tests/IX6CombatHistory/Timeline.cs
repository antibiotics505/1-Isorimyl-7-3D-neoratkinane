int failures=0;
void Check(string name,bool pass){
 Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
 if(!pass)failures++;
}
(float[] body,float[] palm) Trace(int start) {
 var p=new Pawn();var f=new FigureFrame{Pawn=p};
 Find.TickManager=new(){TicksGame=start};Time.realtimeSinceStartupAsDouble=0;
 WeaponEquipment59.Cast(p,false);WeaponEquipment59.Cast(p);WeaponEquipment59.Cast(p);
 Check($"successful native callback records once at {start}",WeaponEquipment59.Read(p).Shots==1);
 float[] body=new float[8],palm=new float[8];
 for(int i=0;i<body.Length;i++){
  Find.TickManager.TicksGame=start+i;Time.frameCount++;
  WeaponEquipment59.Pass(p,()=>{
   body[i]=WeaponEquipment59.CombatBodyRoot(f,default).Offset.z;
   palm[i]=WeaponEquipment59.Hand(f,i==0?1:0,i==0);
  });
 }
 Console.WriteLine($"tick {start}: first body={body[1]:R}, next release sample={palm[2]:R}");
 return(body,palm);
}
bool Same(float[] a,float[] b)=>a.Zip(b).All(v=>Math.Abs(v.First-v.Second)<1e-5f);
var young=Trace(600);
Check("young shot moves the body one tick later",Math.Abs(young.body[1])>.0001f);
Check("young release starts at the prior palm and eases to zero",young.palm[1]==1&&young.palm[2] is >0 and <1&&young.palm[7]==0);
foreach(int tick in new[]{(1<<24)-2,1<<24,1<<27}){
 var older=Trace(tick);
 Check($"body follows the same eight native ticks at {tick}",Same(young.body,older.body));
 Check($"hand release follows the same eight native ticks at {tick}",Same(young.palm,older.palm));
}
var pawn=new Pawn();var frame=new FigureFrame{Pawn=pawn};
Find.TickManager=new(){TicksGame=1<<24};Time.realtimeSinceStartupAsDouble=0;
WeaponEquipment59.Cast(pawn);Find.TickManager.TicksGame++;
float Draw()=>WeaponEquipment59.CombatBodyRoot(frame,default).Offset.z;
var moving=Draw();Find.TickManager.Paused=true;var paused=Draw();Time.realtimeSinceStartupAsDouble+=37;
Check("repeated paused drawing holds measured body recoil",Math.Abs(moving)>.0001f&&Draw()==paused&&paused==moving);
Find.TickManager.Paused=false;
Check("first resumed draw keeps paused phase",Draw()==paused);
Time.realtimeSinceStartupAsDouble+=.5/60d;
Check("half a tick on resume advances the body",Math.Abs(Draw()-paused)>1e-6f);
Find.TickManager=new(){TicksGame=Find.TickManager.TicksGame};Time.realtimeSinceStartupAsDouble=0;
Check("first draw on a new game clock is neutral",Draw()==0&&WeaponEquipment59.Read(pawn).Shots==0);
WeaponEquipment59.Cast(pawn);Find.TickManager.TicksGame++;Draw();pawn.Map=new();
Check("first draw on another map is neutral",Draw()==0&&WeaponEquipment59.Read(pawn).Shots==0);
return failures==0?0:1;
