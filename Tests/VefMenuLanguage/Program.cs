using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RatkinSettingsEntryProof;
using RimWorld;
using Verse;

class Program {
    class LocalizedMod : Mod {
        public override string SettingsCategory() => "Ratkin3D_SettingsCategory".Translate();
    }

    // The optional framework surface appears after the absent-framework check.
    static MethodInfo LoadOptionalFramework() {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("0ModSettingsFramework"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("Optional").DefineType(
            "ModSettingsFramework.Page_ModsConfig_DoModInfo_Transpiler", TypeAttributes.Public);
        var method = type.DefineMethod("AddCustomMenuOptions", MethodAttributes.Public | MethodAttributes.Static,
            typeof(void), new[]{typeof(List<FloatMenuOption>), typeof(ModMetaData), typeof(Page_ModsConfig)});
        method.GetILGenerator().Emit(OpCodes.Ret);
        return type.CreateType().GetMethod("AddCustomMenuOptions");
    }

    static int Main() {
        int failures = 0;
        void Check(string name, bool passed) {
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name}");
            if (!passed) failures++;
        }
        var mod = new LocalizedMod();
        mod.Content.PackageIdPlayerFacing = "sample.settings";
        SettingsEntryRoute.InstallOptionalVefMenu(mod);
        Check("no installation without optional framework", Harmony.InstallCount == 0);
        var target = LoadOptionalFramework();
        SettingsEntryRoute.InstallOptionalVefMenu(mod);
        SettingsEntryRoute.InstallOptionalVefMenu(mod);
        Check("one installation on matching optional API", Harmony.InstallCount == 1 && Harmony.Target == target && Harmony.Postfix != null);
        if (Harmony.Postfix == null) return 1;
        var origin = new Page_ModsConfig();
        var owner = new ModMetaData { PackageIdPlayerFacing = "SAMPLE.SETTINGS" };
        var foreign = new ModMetaData { PackageIdPlayerFacing = "sample.other" };
        void Append(List<FloatMenuOption> options, ModMetaData entry) =>
            Harmony.Postfix.Invoke(null, new object[]{options, entry, origin});

        var oldMenu = new List<FloatMenuOption>();
        Append(oldMenu, owner);
        Check("no row without configured page", oldMenu.Count == 0);
        SettingsEntryRoute.Configure(() => new DevelopmentHtmlSession());
        Append(oldMenu, owner);
        Check("initial locale and case-insensitive package", oldMenu.Count == 1 &&
            oldMenu[0].Label == "en/ModOptions · en/Ratkin3D_SettingsCategory");

        Language.Current = "ja";
        var reopened = new List<FloatMenuOption>();
        Append(reopened, foreign);
        Check("unrelated mod gets no row", reopened.Count == 0);
        Append(reopened, owner);
        Check("new menu translates both parts in current language", reopened.Count == 1 &&
            reopened[0].Label == "ja/ModOptions · ja/Ratkin3D_SettingsCategory");
        Append(reopened, owner);
        Check("repeat population keeps one row", reopened.Count == 1);
        return failures == 0 ? 0 : 1;
    }
}
