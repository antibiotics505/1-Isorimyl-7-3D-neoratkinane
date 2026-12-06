using W=WeaponEquipment59;
int fails=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)fails++;}
foreach(var how in new[]{W.Delivery.Drop,W.Delivery.SkipOriginal,W.Delivery.ForeignNested}){
    W.Begin();W.Policy["body"]=how;
    Check(how+" missing main keeps native aim",W.Main()&&!W.Seen.Contains("body"));
    Check(how+" missing main cannot borrow an accepted sheath",!W.Sheath()&&W.Seen.Count(x=>x=="sheath")==1);
}
return fails==0?0:1;
