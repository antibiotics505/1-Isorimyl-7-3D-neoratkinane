using IsoRim;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

namespace Ratkin3DExample;

[StaticConstructorOnStartup]
public static class PoseExample
{
    static PoseExample() => WeaponAnimations59.Register("RK_OneHanded", Adjust);

    private static void Adjust(FigureFrame figure, Thing weapon, WeaponPose59 pose)
    {
        if (!pose.Held || pose.Aiming || pose.AttackAgeTicks >= 0 ||
            !pose.Parts.TryGetValue("sword", out var sword) || !sword.Visible)
            return;
        sword.BodyLocal *= Matrix4x4.Rotate(Quaternion.AngleAxis(4f, Vector3.up));
    }
}
