using System.Reflection;

// Host fixture. Only the health data and the DirtyCache postfix notification
// are simulated. The mask, invalidation and eye-selection code are production.
namespace Verse {
    class Def { public string defName; }
    class BodyPartRecord { public Def def; public string untranslatedCustomLabel, customLabel; }
    class Hediff { public BodyPartRecord Part; }
    class Hediff_AddedPart : Hediff {}
    class Hediff_MissingPart : Hediff {}
    class HediffSet {
        public List<Hediff> hediffs = new();
        internal static Action<HediffSet> AfterDirty;
        public void DirtyCache() => AfterDirty(this);
    }
    class Health { public HediffSet hediffSet = new(); }
    class Pawn { public Def def; public Health health = new(); }
}

namespace HarmonyLib {
    static class AccessTools {
        public static MethodInfo Method(Type type, string method) =>
            type.GetMethod(method, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    }
    record HarmonyMethod(Type Type, string Name);
    class Harmony {
        public void Patch(MethodInfo original, HarmonyMethod postfix) {
            if (original.DeclaringType != typeof(Verse.HediffSet) || original.Name != "DirtyCache")
                throw new InvalidOperationException("Unexpected host hook");
            Verse.HediffSet.AfterDirty = AccessTools.Method(postfix.Type, postfix.Name).CreateDelegate<Action<Verse.HediffSet>>();
        }
    }
}
