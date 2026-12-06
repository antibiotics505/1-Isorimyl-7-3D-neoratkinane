using HarmonyLib;
using RimWorld;
using Verse;

namespace RatkinFacePlaybackTest;

internal static class InnerApparelPopup {
    internal static void Install(Harmony harmony) {
        var removed = AccessTools.DeclaredMethod(typeof(Pawn_ApparelTracker),
            nameof(Pawn_ApparelTracker.Notify_ApparelRemoved), new[] { typeof(Apparel) });
        PersonalOutcomes.Install(harmony);
        harmony.Patch(removed, postfix: new HarmonyMethod(typeof(InnerApparelPopup), nameof(OnRemoved)));
    }

    // Use the game's basic shirt/pants coverage and require an unambiguous skin layer.
    internal static bool Qualifies(ApparelProperties clothing) {
        if (clothing?.countsAsClothingForNudity != true || clothing.layers is not { Count: > 0 })
            return false;
        var skin = ApparelLayerDefOf.OnSkin;
        if (skin == null) return false;
        foreach (var layer in clothing.layers)
            if (layer != skin) return false;
        return (BodyPartGroupDefOf.Torso != null && clothing.CoversBodyPartGroup(BodyPartGroupDefOf.Torso))
            || (BodyPartGroupDefOf.Legs != null && clothing.CoversBodyPartGroup(BodyPartGroupDefOf.Legs));
    }

    private static void OnRemoved(Pawn_ApparelTracker __instance, Apparel apparel) {
        if (Scribe.mode != LoadSaveMode.Inactive || Current.ProgramState != ProgramState.Playing
            || PlaybackMod.Preferences is not { Emotes: true, NonSocialFaces: true }
            || !Qualifies(apparel?.def?.apparel)) return;
        if (__instance.pawn is { Dead: false } pawn)
            FaceLive47.NoteInnerRemoval(pawn);
    }
}
