int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
WeaponEquipment59.Swinging=true;
foreach(bool nested in new[]{true,false}){
    string name=nested?"nested":"second top-level";
    var p=new Pawn();var a=Matrix4x4.Translate(new(1,0,0));var b=Matrix4x4.Translate(new(2,0,0));
    Find.TickManager=new(){TicksGame=600};Time.frameCount++;
    int startingMeshes=Mesh.Created;
    WeaponEquipment59.InPass(p,()=>WeaponEquipment59.SetDraw(p,a));
    Time.frameCount++;Find.TickManager.TicksGame++;
    (Mesh Mesh,Matrix4x4 Root) queued=default;
    Vector3[] vertices=null;Vector2[] uv=null;Color[] colours=null;
    void ReadQueue(){
        WeaponEquipment59.SetDraw(p,b);
        queued=Api.QueuedRibbons[^1];
        vertices=queued.Mesh.vertices;uv=queued.Mesh.uv;colours=queued.Mesh.colors;
        WeaponEquipment59.SetDraw(p,b);
        Check(name+" identical real-time redraw reuses its queued upload",
            Mesh.Created==startingMeshes+1&&ReferenceEquals(queued.Mesh,Api.QueuedRibbons[^1].Mesh));
    }
    Mesh second=null;
    void Repaint(){
        float before=WeaponEquipment59.CombatClock;
        Time.realtimeSinceStartupAsDouble+=.012;
        WeaponEquipment59.SetDraw(p,b);
        Check(name+" unpaused sub-tick advances inside the same Unity frame",WeaponEquipment59.CombatClock>before+.5f);
        Check(name+" second draw submits both layers of the visible sweep",Api.Ribbons.Count==2);
        second=Api.QueuedRibbons[^1].Mesh;
        Check(name+" later submission receives the later vertex fade",!colours.SequenceEqual(second.colors));
        Check(name+" queued mesh preserves positions UV and per-vertex colours",
            vertices.SequenceEqual(queued.Mesh.vertices)&&uv.SequenceEqual(queued.Mesh.uv)&&colours.SequenceEqual(queued.Mesh.colors));
    }
    WeaponEquipment59.InPass(p,()=>{ReadQueue();if(nested)WeaponEquipment59.InPass(p,Repaint);});
    if(!nested)WeaponEquipment59.InPass(p,Repaint);
    Find.TickManager.TicksGame++;Time.frameCount++;
    WeaponEquipment59.InPass(p,()=>WeaponEquipment59.SetDraw(p,b,swinging:false));
    Check(name+" next frame reuses the mesh and updates the fading colours",
        Mesh.Created<=startingMeshes+2&&ReferenceEquals(queued.Mesh,Api.QueuedRibbons[^1].Mesh)&&!colours.SequenceEqual(queued.Mesh.colors));
    Time.realtimeSinceStartupAsDouble+=.012;
    WeaponEquipment59.InPass(p,()=>WeaponEquipment59.SetDraw(p,b,swinging:false));
    Check(name+" next frame reuses the second slot at the later real time",
        Mesh.Created<=startingMeshes+2&&ReferenceEquals(second,Api.QueuedRibbons[^1].Mesh));
    if(nested)WeaponEquipment59.DisposeMap(p.Map);
    else{Time.frameCount+=181;WeaponEquipment59.RetireCombatEffects();}
    Check(name+" map unload or inactive expiry releases every ribbon once",queued.Mesh.Destroyed&&second.Destroyed);
}
return failures==0?0:1;
