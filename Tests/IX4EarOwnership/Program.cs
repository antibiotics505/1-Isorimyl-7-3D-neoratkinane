using AlienRace;
using IsoRim;
using RatkinFacePlaybackTest;
using Verse;

int failures = 0;
void Check(string name, bool passes) {
    Console.WriteLine($"{(passes ? "PASS" : "FAIL")} {name}");
    if (!passes) failures++;
}
AlienPawnRenderNode_BodyAddon Ear(string suffix) {
    string path = "Things/Ratkin/BodyAddon/RK_Texture_Ear" + suffix;
    return new() {
        props = new() { addon = new() { path = path } },
        PrimaryGraphic = new() { path = path }
    };
}
var left = Ear("Left");
var right = Ear("Right");
var race = new ThingDef_AlienRace();
race.alienRace.generalSettings.alienPartGenerator.bodyAddons.AddRange([left.props.addon, right.props.addon]);
var pawn = new Pawn { def = race };
var tree = pawn.Drawer.renderer.renderTree;
tree.rootNode = new() { children = [left, right] };
FigureParts Draw(FigureParts prior = 0, bool headless = false) {
    var frame = new FigureFrame { Pawn = pawn, Hidden = prior, Headless = headless };
    PlaybackMod.Draw(frame);
    return frame.Hidden;
}
bool Fitted(EarSides sides) => EarAssetCatalog.LastRoute[pawn.thingIDNumber] == EarRenderRoute.FittedEars
    && EarAssetCatalog.LastDrawn[pawn.thingIDNumber] == sides;
bool Native() => EarAssetCatalog.LastRoute[pawn.thingIDNumber] == EarRenderRoute.OriginalRenderer
    && EarAssetCatalog.LastDrawn[pawn.thingIDNumber] == EarSides.None;

left.PrimaryGraphic.path = "Optional/AlternateLeft";
Check("first visible replacement leaves both native body and addons unclaimed", Draw() == 0 && Native());
left.PrimaryGraphic.path = left.props.addon.path;
Check("same tree immediately resumes its fitted pair when the source returns", Draw().HasFlag(FigureParts.Addons) && Fitted(EarSides.Both));
right.PrimaryGraphic.path = "Optional/AlternateRight";
Check("live right source swap yields ownership before native suppression", Draw() == 0 && Native());
right.Worker.Shows = false;
Check("an invisible replacement does not withdraw a valid left ear", Draw().HasFlag(FigureParts.Body) && Fitted(EarSides.Left));
right.Worker.Shows = true;
Check("a newly visible replacement resumes native drawing on the same tree", Draw() == 0 && Native());
right.PrimaryGraphic.path = right.props.addon.path;
right.PrimaryGraphic = null;
Check("missing graphic with a visible worker keeps the existing lazy-node decision", Draw().HasFlag(FigureParts.Body) && Fitted(EarSides.Both));
right.Worker.Shows = false;
Check("missing graphic with a hidden worker leaves only the left fitted", Draw().HasFlag(FigureParts.Body) && Fitted(EarSides.Left));
right.PrimaryGraphic = new() { path = right.props.addon.path };
right.Worker.Shows = true;
tree.rootNode.Worker.Shows = false;
Check("a hidden native ancestor keeps both ears hidden", Draw().HasFlag(FigureParts.Body)
    && EarAssetCatalog.LastRoute[pawn.thingIDNumber] == EarRenderRoute.Hidden);
tree.rootNode.Worker.Shows = true;
tree.rootNode = new() { children = [left] };
right.props.addon.Static = false;
Check("anatomically absent right ear leaves the supported left fitted", Draw().HasFlag(FigureParts.Body) && Fitted(EarSides.Left));
right.props.addon.Static = true;
Check("unexplained missing visible node leaves native addons unclaimed", Draw() == 0 && Native());
Check("already claimed pawn stays with its previous renderer", Draw(FigureParts.Head) == FigureParts.Head && Native());
Check("a headless figure can still provide its body", Draw(headless: true).HasFlag(FigureParts.Body) && Native());
return failures == 0 ? 0 : 1;
