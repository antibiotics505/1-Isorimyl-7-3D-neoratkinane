int fails=0;
void Check(string tag,bool yes){Console.WriteLine($"{(yes?"PASS":"FAIL")} {tag}");if(!yes)fails++;}
(float Recoil,int Shots,float ReleasedHand) Probe(int mode){
 var pawn=new Pawn();var frame=new FigureFrame{Pawn=pawn};var item=pawn.equipment.Primary;
 WeaponEquipment59.CombatClock=600;
 WeaponEquipment59.Pass(pawn,()=>{
  WeaponEquipment59.CombatBodyRoot(frame,default);
  WeaponEquipment59.Shot(pawn);
  WeaponEquipment59.Hand(frame,1,true);
  if(mode>0)WeaponEquipment59.Pass(pawn,()=>{
   if(mode==1){var hidden=new FigureFrame{Pawn=pawn,BodyShown=false};WeaponEquipment59.CombatBodyRoot(hidden,default);}
   if(mode==2){pawn.equipment.Primary=new();WeaponEquipment59.CombatBodyRoot(frame,default);}
   if(mode==3){WeaponEquipment59.CombatBodyRoot(frame,default);WeaponEquipment59.Hand(frame,4,true);}
  });
  pawn.equipment.Primary=item;
 });
 WeaponEquipment59.CombatClock+=1;
 float recoil=0,hand=0;
 WeaponEquipment59.Pass(pawn,()=>{
  recoil=WeaponEquipment59.CombatBodyRoot(frame,default).Offset.z;
  hand=WeaponEquipment59.Hand(frame,0,false);
 });
 return(recoil,WeaponEquipment59.Read(pawn).Shots,hand);
}
var oracle=Probe(0);
Check("uninterrupted shot leaves a measurable recoil and known previous palm",Math.Abs(oracle.Recoil)>.0001f&&oracle.Shots==1&&Math.Abs(oracle.ReleasedHand-1)<1e-4);
var hidden=Probe(1);var changed=Probe(2);var unrelatedPalm=Probe(3);
Check("hidden nested look at same actor preserves next outer recoil",Math.Abs(oracle.Recoil-hidden.Recoil)<1e-5f&&hidden.Shots==oracle.Shots);
Check("temporary nested item preserves next outer recoil",Math.Abs(oracle.Recoil-changed.Recoil)<1e-5f&&changed.Shots==oracle.Shots);
Check("temporary nested hand placement preserves outer release easing",Math.Abs(oracle.ReleasedHand-unrelatedPalm.ReleasedHand)<1e-4);
var actor=new Pawn();var firing=new FigureFrame{Pawn=actor};
Find.TickManager.TicksGame=350;WeaponEquipment59.CombatClock=350;
WeaponEquipment59.Shot(actor);
WeaponEquipment59.Pass(actor,()=>{
 WeaponEquipment59.CombatBodyRoot(firing,default);
 WeaponEquipment59.Pass(actor,()=>{
  WeaponEquipment59.CombatBodyRoot(firing,default);
  WeaponEquipment59.Pass(actor,()=>{
   WeaponEquipment59.CombatBodyRoot(firing,default);
   ++Find.TickManager.TicksGame;++WeaponEquipment59.CombatClock;
   WeaponEquipment59.Shot(actor);WeaponEquipment59.Shot(actor);
   Check("same-tick real discharge is seen once in the deepest drawing",WeaponEquipment59.ObservedShots(actor)==2);
  });
  Check("suspended view observes the real discharge on resume",WeaponEquipment59.ObservedShots(actor)==2);
 });
 Check("outer drawing keeps the native discharge",WeaponEquipment59.ObservedShots(actor)==2);
 ++Find.TickManager.TicksGame;++WeaponEquipment59.CombatClock;
 WeaponEquipment59.Shot(actor);
});
Check("real discharges before during and after nesting each survive once",WeaponEquipment59.Read(actor).Shots==3);
return fails==0?0:1;
