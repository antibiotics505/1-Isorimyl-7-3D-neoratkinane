int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
WeaponEquipment59.Swinging=true;
foreach(var nested in new[]{"another item","not held"}){
    var p=new Pawn();var item=p.equipment.Primary;
    var first=Matrix4x4.Translate(new(1,0,0));var next=Matrix4x4.Translate(new(2,0,0));
    var inner=Matrix4x4.Translate(new(10,3,-4));
    Find.TickManager=new(){TicksGame=600};Time.frameCount++;
    WeaponEquipment59.InPass(p,()=>{
        WeaponEquipment59.SetDraw(p,first);
        Check(nested+" outer real flash event accepted",WeaponEquipment59.Fire(p,1));
    });
    Time.frameCount++;Find.TickManager.TicksGame++;Find.TickManager.Paused=true;
    WeaponEquipment59.InPass(p,()=>{
        WeaponEquipment59.SetDraw(p,next);
        Check(nested+" outer submitted a flash and two ribbon layers",Api.Cards.Count==2&&Api.Ribbons.Count==2);
        var queued=Api.QueuedRibbons[^1];
        var positions=queued.Mesh.vertices.ToArray();
        var uv=queued.Mesh.uv.ToArray();var colours=queued.Mesh.colors.ToArray();
        try{
            WeaponEquipment59.InPass(p,()=>{
                if(nested=="another item")p.equipment.Primary=new();
                WeaponEquipment59.SetDraw(p,inner,nested!="not held");
                if(nested=="another item"){
                    Check("different item cannot draw the outer flash or sweep",Api.Cards.Count==0&&Api.Ribbons.Count==0);
                    // Either the native renderer or Ratkin must actually present this real event.
                    var handled=WeaponEquipment59.Fire(p,.5f);
                    WeaponEquipment59.SetDraw(p,inner);
                    Check("real event on a temporary item gets a visible route",!handled||Api.Cards.Count==2);
                }
                if(nested=="not held")Check("unheld nested item submits no effect",Api.Cards.Count==0&&Api.Ribbons.Count==0);
                throw new ArithmeticException();
            });
        }catch(ArithmeticException){}finally{p.equipment.Primary=item;}
        Check(nested+" queued outer ribbon retains its vertex data",positions.SequenceEqual(queued.Mesh.vertices)&&uv.SequenceEqual(queued.Mesh.uv)&&colours.SequenceEqual(queued.Mesh.colors));
        WeaponEquipment59.SetDraw(p,next);
        Check(nested+" resumed outer still displays its flash",Api.Cards.Count==2);
        Check(nested+" resumed outer still displays its swept ribbon",Api.Ribbons.Count==2);
        WeaponEquipment59.InPass(p,()=>{
            WeaponEquipment59.SetDraw(p,inner);
            // New simulation tick, actually discharged by the same item in the inner view.
            Find.TickManager.TicksGame++;
            Check(nested+" actual shot from the same owned item is accepted",WeaponEquipment59.Fire(p,.5f));
            Check(nested+" repeated event at the same tick preserves its first size",WeaponEquipment59.Fire(p,1));
        });
        WeaponEquipment59.SetDraw(p,next,swinging:false);
        Check(nested+" outer gets the real inner event exactly once",Api.Cards.Count==2&&
            Math.Abs(Api.Cards[0].z-2.035f)<.001f);
        Find.TickManager.Paused=false;Find.TickManager.TicksGame+=3;Time.frameCount++;
        WeaponEquipment59.SetDraw(p,next,swinging:false);
        Check(nested+" existing sweep is visible while fading",Api.Ribbons.Count==2);
        Find.TickManager.TicksGame+=4;Time.frameCount++;
        WeaponEquipment59.SetDraw(p,next,swinging:false);
        Check(nested+" flash and released sweep expire on game time",Api.Cards.Count==0&&Api.Ribbons.Count==0);
    });
}
return failures==0?0:1;
