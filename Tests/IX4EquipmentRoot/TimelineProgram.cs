int failed=0;
void Check(string name,bool pass){
 Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
 if(!pass)failed++;
}
(int[] cards,int[] layers,float alpha) Trace(int start){
 var p=new Pawn();var a=Matrix4x4.Translate(new(1,0,0));var b=Matrix4x4.Translate(new(2,0,0));
 int[] cards=new int[9],layers=new int[9];float alpha=-1;
 Find.TickManager=new(){TicksGame=start};Time.frameCount++;Time.realtimeSinceStartupAsDouble=0;
 WeaponEquipment59.InPass(p,()=>{
  WeaponEquipment59.SetDraw(p,a,attack:start);
  Check($"native flash is accepted at {start}",WeaponEquipment59.Fire(p,1));
 });
 for(int i=0;i<cards.Length;i++){
  Find.TickManager.TicksGame=start+i;Time.frameCount++;
  WeaponEquipment59.InPass(p,()=>WeaponEquipment59.SetDraw(p,i==0?a:b,attack:start,swinging:i<=1));
  cards[i]=Api.Cards.Count;layers[i]=Api.Ribbons.Count;
  if(i==2&&layers[i]>0)alpha=Api.QueuedRibbons[^1].Mesh.colors[0].a;
 }
 Console.WriteLine($"start={start} flash={string.Join(",",cards)} sweep={string.Join(",",layers)} alpha={alpha:R}");
 return(cards,layers,alpha);
}
WeaponEquipment59.Swinging=true;
var normal=Trace(600);
Check("normal discharge expires on tick six",normal.cards.Take(6).All(n=>n==2)&&normal.cards.Skip(6).All(n=>n==0));
Check("normal sweep exists after the next native tick and fades",normal.layers[0]==0&&normal.layers[1]==2&&normal.layers[6]==2&&normal.layers[7]==0&&normal.alpha is >0 and <1);
foreach(int start in new[]{(1<<24)-2,1<<24,1<<27}){
 var late=Trace(start);
 Check($"flash has the same visible lifetime at {start}",normal.cards.SequenceEqual(late.cards));
 Check($"sweep has the same two-layer submissions at {start}",normal.layers.SequenceEqual(late.layers));
 Check($"uploaded sweep vertex has the same local fade at {start}",Math.Abs(normal.alpha-late.alpha)<1e-4f);
}
var actor=new Pawn();int tick=1<<24;var root=Matrix4x4.Translate(new(1,0,0));
Find.TickManager=new(){TicksGame=tick};Time.frameCount++;
void Draw()=>WeaponEquipment59.InPass(actor,()=>WeaponEquipment59.SetDraw(actor,root,attack:tick));
WeaponEquipment59.InPass(actor,()=>{WeaponEquipment59.SetDraw(actor,root,attack:tick);Check("pause control starts with an owned flash",WeaponEquipment59.Fire(actor,1));});
Find.TickManager.TicksGame++;Time.frameCount++;Find.TickManager.Paused=true;Draw();
var held=Api.Ribbons.Count>0?Api.QueuedRibbons[^1].Mesh.colors[0].a:-1;Time.realtimeSinceStartupAsDouble+=100;
Draw();Check("paused world retains the same flash and sampled sweep",Api.Cards.Count==2&&Api.Ribbons.Count==2&&Api.QueuedRibbons[^1].Mesh.colors[0].a==held);
Find.TickManager=new(){TicksGame=Find.TickManager.TicksGame};Draw();
Check("a replacement game at the same tick starts with no visible old flash or sweep",Api.Cards.Count==0&&Api.Ribbons.Count==0);
return failed==0?0:1;
