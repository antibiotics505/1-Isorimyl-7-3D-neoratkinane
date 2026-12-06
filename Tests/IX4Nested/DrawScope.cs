int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}

var pawn=new Pawn();
var neighbour=new Pawn();
foreach(bool legacy in new[]{false,true}){
    string route=legacy?"legacy":"modern";
    bool Native()=>legacy?WeaponEquipment59.Legacy(pawn):WeaponEquipment59.UseNative(pawn);
    WeaponEquipment59.Pass(pawn,()=>{
        PlaybackMod.Figure(pawn);
        Check(route+" accepted outer submits its own item",!Native());
        int before=WeaponEquipment59.Submits;
        WeaponEquipment59.Pass(pawn,()=>{
            // The host can skip the body provider altogether in this draw.
            Check(route+" same pawn skipped body keeps native item",Native());
            Check(route+" skipped body makes no authored submission",WeaponEquipment59.Submits==before);
        });
        pawn.FigureAvailable=false;
        try{
            WeaponEquipment59.Pass(pawn,()=>{
                PlaybackMod.Figure(pawn);
                Check(route+" declined inner uses native even under owned outer",Native());
                throw new BodyFault();
            });
        }catch(BodyFault){}finally{pawn.FigureAvailable=true;}
        before=WeaponEquipment59.Submits;
        Check(route+" outer regains its own item after declined inner fault",!Native());
        if(legacy)Check("outer legacy submission is not duplicated after inner fault",WeaponEquipment59.Submits==before);
        // A callback belonging to the suspended pawn cannot claim a different
        // actor's draw even if its previous receipt has the current frame number.
        WeaponEquipment59.Pass(neighbour,()=>{
            PlaybackMod.Figure(neighbour);
            Check(route+" suspended pawn cannot intercept different active figure",Native());
        });
    });
    Check(route+" deferred callback outside all pawn draws stays native",Native());
    WeaponEquipment59.Pass(pawn,()=>{
        pawn.FigureAvailable=false;PlaybackMod.Figure(pawn);
        pawn.FigureAvailable=true;
        WeaponEquipment59.Pass(pawn,()=>{
            PlaybackMod.Figure(pawn);
            Check(route+" owned inner of declined outer acquires an independent draw",!Native());
        });
        Check(route+" declined outer cannot borrow accepted inner",Native());
    });
}
WeaponEquipment59.Pass(pawn,()=>{
    PlaybackMod.Figure(pawn);
    WeaponEquipment59.Palm(pawn,12);
    WeaponEquipment59.Capture(pawn,()=>{
        WeaponEquipment59.Recover(pawn);
        Check("native slab uses its own observed palm",WeaponEquipment59.Slab(pawn)==12);
        WeaponEquipment59.Pass(pawn,()=>{
            Check("suspended capture cannot suppress an unowned inner item",WeaponEquipment59.NativeActive(pawn));
            PlaybackMod.Figure(pawn);
            Check("inner owner cannot borrow a suspended equipment capture",WeaponEquipment59.NativeActive(pawn));
            WeaponEquipment59.Palm(pawn,80);
            WeaponEquipment59.Capture(pawn,()=>{
                WeaponEquipment59.Recover(pawn);
                Check("nested fallback slab uses inner palm",WeaponEquipment59.Slab(pawn)==80);
            });
        });
        Check("outer native fallback slab recovers its own captured palm",WeaponEquipment59.Slab(pawn)==12);
    });
});
WeaponEquipment59.Pass(pawn,()=>{
    PlaybackMod.Figure(pawn);WeaponEquipment59.Palm(pawn,24);
    // The inner capture consumes a number before the outer capture even begins.
    WeaponEquipment59.Pass(pawn,()=>{
        PlaybackMod.Figure(pawn);WeaponEquipment59.Palm(pawn,41);
        WeaponEquipment59.Capture(pawn,()=>{WeaponEquipment59.Recover(pawn);});
    });
    WeaponEquipment59.Capture(pawn,()=>{
        WeaponEquipment59.Recover(pawn);
        Check("outer palm survives a capture that starts and ends before its capture",WeaponEquipment59.Slab(pawn)==24);
    });
});
Check("all draw ownership transitions use one engine frame",Time.frameCount==12);
return failures==0?0:1;
