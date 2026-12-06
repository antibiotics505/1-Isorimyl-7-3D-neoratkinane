using System.Xml.Linq;

int failed=0;
void Check(string label,bool ok) {
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}");
    if(!ok) failed++;
}
var race=new ThingDef();
BodyProfile53.SelectRace(race);
Pawn Read(string id,XElement data) {
    var pawn=new Pawn { Id=id,def=race };
    pawn.Comp=(CompRatkinAppearance54)Activator.CreateInstance(race.comps.Single().compClass);
    pawn.Comp.parent=pawn;
    Scribe.Node=data;
    foreach(var mode in new[]{LoadSaveMode.LoadingVars,LoadSaveMode.ResolvingCrossRefs,LoadSaveMode.PostLoadInit}) {
        Scribe.mode=mode;
        pawn.Comp.PostExposeData();
    }
    Scribe.mode=LoadSaveMode.Inactive;
    return pawn;
}
XElement Save(Pawn p) {
    Scribe.Node=new("pawn");
    Scribe.mode=LoadSaveMode.Saving;
    p.Comp.PostExposeData();
    Scribe.mode=LoadSaveMode.Inactive;
    return Scribe.Node;
}

var stored=new XElement("pawn",
    new XElement("rkAppearance54_assigned",true),new XElement("rkAppearance54_chest","Large"),
    new XElement("rkAppearance54_driver","body:Thin"),new XElement("rkAppearance54_seed",654321),
    new XElement("rkAppearance54_roll",0.25),new XElement("rkAppearance54_skinAssigned",true),
    new XElement("rkAppearance54_skinRgb",0x134579),new XElement("rkAppearance54_skinIndex",3));
var restored=Read("Pawn_40",stored);
Check("restoring an existing appearance needs no map spawn or new assignment",
      Appearance54.Assignments==0 && SkinPalette.Assignments==0 && restored.Comp.assigned && restored.Comp.skinAssigned);
Check("the first awake render selection uses the saved body override",BodyProfile53.ReadyForRender(restored) &&
      BodyProfile53.Read(restored).Shape==Appearance54.Shape("Large"));
Check("first figure colour reads the saved RGB independently of native skin",SkinPalette.ForFigure(restored)==SkinPalette.Colour(0x134579));
restored.Comp.PostSpawnSetup(true);
Check("spawning a restored world pawn preserves its saved RGB and roll",restored.Comp.skinRgb==0x134579 &&
      restored.Comp.roll==0.25 && Appearance54.Assignments==0 && SkinPalette.Assignments==0);
var legacy=Read("Pawn_41",new XElement("pawn"));
Check("a legacy pawn without fields survives every load stage unassigned",!legacy.Comp.assigned && !legacy.Comp.skinAssigned);
var saved=Save(legacy); // World pawn never spawned or rendered.
Check("the first world save assigns both identities to the never-drawn pawn",legacy.Comp.assigned &&
      legacy.Comp.skinAssigned && Appearance54.Assignments==1 && SkinPalette.Assignments==1);
var reloaded=Read(legacy.Id,saved);
Check("both legacy assignments survive round-trip and first body selection",BodyProfile53.ReadyForRender(reloaded) &&
      BodyProfile53.Read(reloaded).Shape==Appearance54.Shape(legacy.Comp.chest) &&
      SkinPalette.ForFigure(reloaded)==SkinPalette.Colour(legacy.Comp.skinRgb) &&
      reloaded.Comp.seed==legacy.Comp.seed && reloaded.Comp.roll==legacy.Comp.roll);
reloaded.Comp.PostSpawnSetup(true);
Check("a later spawn and second save do not reroll or change the serialized identity",XNode.DeepEquals(saved,Save(reloaded))
      && Appearance54.Assignments==1 && SkinPalette.Assignments==1);
return failed==0?0:1;
