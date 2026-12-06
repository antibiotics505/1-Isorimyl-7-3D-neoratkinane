using IsoRim;
using RatkinFacePlaybackTest;
using RimWorld;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name, bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
Part MeshWithSize(Vector3 size){
    var center=new Vector3(.25f,.5f,-.125f);
    var corners=new List<Vector3>();
    for(int i=0;i<8;i++)
        corners.Add(center+Vector3.Scale(size*.5f,new((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
    return new Part{mesh=new Mesh{bounds=new(center,size)},basis=corners.ToArray()};
}
Apparel Register(string key,Part mesh){
    var def=new ThingDef(); DefDatabase<ThingDef>.Defs.Add(key,def);
    LooseApparel59.Register(key,"head",new(){{"fit",mesh}},new(),new(),new(),null,null);
    return new(){def=def};
}
bool Close(Vector3 a,Vector3 b)=>Math.Abs(a.x-b.x)<.0001f&&Math.Abs(a.y-b.y)<.0001f&&Math.Abs(a.z-b.z)<.0001f;
bool Submitted(Apparel item,Part mesh,Vector3 expected){
    Graphics.Submissions.Clear();
    if(!LooseApparel59.Draw(item,new(3,1,-4))||Graphics.Submissions.Count!=1)return false;
    var vertices=mesh.basis.Select(Graphics.Submissions[0].MultiplyPoint3x4).ToArray();
    return Close(new(vertices.Max(p=>p.x)-vertices.Min(p=>p.x),vertices.Max(p=>p.y)-vertices.Min(p=>p.y),
                     vertices.Max(p=>p.z)-vertices.Min(p=>p.z)),expected)&&Math.Abs(vertices.Min(p=>p.y)-1.004f)<.0001f;
}
bool Contacts(Apparel item,Vector3 expected){
    return LooseApparel59.CarryGeometry(item,out var dims,out var left,out var right)&&Close(dims,expected)&&
        Math.Abs(left.x+expected.x*.5f)<.0001f&&Math.Abs(right.x-expected.x*.5f)<.0001f&&
        float.IsFinite(left.y)&&float.IsFinite(left.z)&&float.IsFinite(right.y)&&float.IsFinite(right.z);
}
Apparel Reload(Apparel old,bool legacy=false){
    Scribe_Values.Loading=false;Scribe_Values.Values.Clear();old.Saved.PostExposeData();
    if(legacy)Scribe_Values.Values.Remove("rkLooseApparel_dimensions");
    var item=new Apparel{def=old.def};
    Scribe_Values.Loading=true;item.Saved.PostExposeData();return item;
}

foreach(var (axis,size) in new[]{("X",new Vector3(0,2,4)),("Y",new Vector3(3,0,4)),("Z",new Vector3(3,2,0))}){
    var mesh=MeshWithSize(size);
    var item=Register(axis,mesh);
    Check($"never worn plane {axis} draws at default size",Submitted(item,mesh,size*Appearance54.DisplayScale));
    // The fitted shape may have different extents on both remaining axes.
    var fitted=Vector3.Scale(size,new(1.25f,.75f,.5f));
    LooseApparel59.Remember(new FigureFrame{Size=2},item,"fit",MeshWithSize(fitted));
    Check($"dropped worn plane {axis} keeps its two fitted extents",Submitted(item,mesh,fitted*2));
    Check($"reloaded plane {axis} has finite carry contacts on first query",Contacts(Reload(item),fitted*2));
    Check($"legacy record {axis} without dimensions keeps its saved size",Submitted(Reload(item,true),mesh,size*2));
}
var volume=MeshWithSize(new(1,2,3));
var solid=Register("volume",volume);
var modified=new Vector3(4,3,2);
LooseApparel59.Remember(new FigureFrame{Size=2},solid,"fit",MeshWithSize(modified));
Check("volumetric gear keeps all three independent dimensions",Submitted(solid,volume,modified*2)&&Contacts(Reload(solid),modified*2));
return failures==0?0:1;
