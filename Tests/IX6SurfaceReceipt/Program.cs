using W=WeaponEquipment59;
int fails=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)fails++;}
#if !PART_RECEIPTS
foreach(var how in new[]{W.Delivery.Drop,W.Delivery.SkipOriginal,W.Delivery.ForeignNested}){
    W.Begin();W.Policy["body"]=how;
    Check(how+" missing main keeps native aim",W.Main()&&!W.Seen.Contains("body"));
    Check(how+" missing main cannot borrow an accepted sheath",!W.Sheath()&&W.Seen.Count(x=>x=="sheath")==1);
}
#else
W.Begin();W.TwoSurfaces();W.Policy["second"]=W.Delivery.Drop;
Check("partial visible material set retains native main",W.Main()&&W.Seen.Contains("first")&&!W.Seen.Contains("second"));
W.Begin();W.TwoSurfaces(true);W.Policy["second"]=W.Delivery.Drop;
Check("hidden attachment slots do not require a scene submission",!W.Main()&&W.Seen.Contains("first")&&!W.Seen.Contains("second"));
W.Begin(); W.Policy["body"]=W.Delivery.Drop;
Check("legacy route keeps native when the main was dropped",W.Legacy()&&!W.Seen.Contains("body"));
W.Begin(); W.Policy["sheath"]=W.Delivery.Drop;
Check("legacy route keeps the combined native draw if the visible sheath was dropped",W.Legacy()&&!W.Seen.Contains("sheath"));
W.Begin();W.Policy["load"]=W.Delivery.Drop;
Check("carried reload prop stays native if only the weapon and sheath drew",W.Carried()&&!W.Seen.Contains("load"));
W.Begin();W.Policy["load"]=W.Delivery.Drop;
bool modernFirst=W.Main();
Check("prior main receipt cannot hide a rejected carried prop",!modernFirst&&W.Carried()&&W.Seen.Count(s=>s=="body")==1);
W.Begin();bool nativeMain=W.Main(),nativeSheath=W.Sheath(),nativeLoad=W.Carried();
Check("accepted main sheath and load each take over once",!nativeMain&&!nativeSheath&&!nativeLoad&&
      new[]{"body","sheath","load"}.All(id=>W.Seen.Count(s=>s==id)==1));
W.Begin();bool nativeLegacy=W.Legacy();bool nativeRepeat=W.Legacy();
Check("accepted legacy replacement can be reused by the same pass",!nativeLegacy&&!nativeRepeat&&W.Seen.Count(s=>s=="body")==1);
W.Begin();W.Hide("body");
Check("a visible sheath alone can replace a deliberately stowed main",!W.Legacy()&&W.Seen.Contains("sheath")&&!W.Seen.Contains("body"));
W.Begin();W.Hide("sheath");
Check("a deliberately hidden sheath does not block the accepted main",!W.Legacy()&&W.Seen.Contains("body")&&!W.Seen.Contains("sheath"));
foreach(var route in new (string Name,Func<bool> Call)[]{("legacy",W.Legacy),("carried",W.Carried),("modern",W.Main)}){
    W.Begin();W.Policy["body"]=W.Delivery.Throw;
    bool usesNative;try{usesNative=route.Call();}catch(InvalidOperationException){usesNative=false;}
    Check(route.Name+" replacement failure returns control to the native caller",usesNative);
}
#endif
return fails==0?0:1;
