using System.Reflection;
using AlienRace;
using RatkinFacePlaybackTest;
using Verse;

namespace Verse {
    class Def { public string defName; }
    class Gene { public bool Active; public Def def; }
    class Genes { public List<Gene> GenesListForReading = new(); }
    class Pawn {
        public bool Dead, Spawned = true;
        public Pawn CarriedBy;
        public object ParentHolder;
        public int Rotation, thingIDNumber;
        public Def def;
        public Genes genes;
        public Drawer Drawer = new();
        public object GetPosture() => null;
        public object CurrentBed() => null;
    }
    class Drawer { public Renderer renderer = new(); }
    class Renderer { public PawnRenderTree renderTree = new(); }
    class Graphic { public string path; }
    class PawnRenderTree {
        public PawnRenderNode rootNode;
        public bool Resolved = true;
        public void EnsureInitialized(PawnRenderFlags _) { }
        void AdjustParms(ref PawnDrawParms _) { }
    }
    class PawnRenderNode {
        public PawnRenderNode[] children;
        public readonly Worker Worker = new();
        public Graphic PrimaryGraphic;
    }
    class Worker {
        public bool Shows = true;
        public bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms) => Shows;
    }
    [Flags] enum PawnRenderFlags { Clothes = 1, Headgear = 2 }
    struct PawnDrawParms {
        public static PawnDrawParms Default => new();
        public Pawn pawn; public bool dead; public object posture, bed; public int facing;
        public PawnRenderFlags flags; public ulong skipFlags;
    }
}
namespace RimWorld {
    class Corpse { public bool Spawned; }
    static class RenderSkipFlagDefOf { public const int Head = 1; }
}
namespace AlienRace {
    class AlienPartGenerator {
        internal class BodyAddon {
            public string path;
            public bool Static = true;
            public bool CanDrawAddonStatic(Pawn pawn) => Static;
            public bool CanDrawAddon(Pawn pawn) => true;
        }
        public List<BodyAddon> bodyAddons = new();
    }
    class AlienPawnRenderNode_BodyAddon : PawnRenderNode {
        public Props props = new();
        internal class Props { public AlienPartGenerator.BodyAddon addon; }
    }
    class ThingDef_AlienRace : Def { public Race alienRace = new(); }
    class Race { public GeneralSettings generalSettings = new(); }
    class GeneralSettings { public AlienPartGenerator alienPartGenerator = new(); }
    static class Utilities { public static List<AlienPartGenerator.BodyAddon> UniversalBodyAddons = new(); }
}
namespace IsoRim {
    [Flags] enum FigureParts {
        Head = 1, Addons = 2, Face = 4, Hair = 8, Beard = 16, Headgear = 32,
        EyeWear = 64, MouthWear = 128, Body = 256, Clothes = 512, Gear = 1024, Legs = 2048, Shield = 4096
    }
    class FigureFrame {
        public Pawn Pawn;
        public bool HeadHidden, Headless, Skull, HeadgearShown;
        public FigureParts Hidden;
        public void Hide(FigureParts mask) => Hidden |= mask;
    }
}
namespace HarmonyLib {
    static class AccessTools {
        public static MethodInfo Method(Type type, string name) =>
            type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    }
}
namespace RatkinFacePlaybackTest {
    static class EarAssetCatalog {
        public static bool Requested => true;
        public static bool HasFit(Pawn pawn) => true;
        public static Dictionary<int, EarRenderRoute> LastRoute = new();
        public static Dictionary<int, EarSides> LastDrawn = new();
    }
    static class Clothing59 {
        public static bool SkipsHead(Pawn pawn) => false;
        public static bool HeadgearAdapted(Pawn pawn) => false;
    }
}
