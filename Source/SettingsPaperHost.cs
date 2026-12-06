using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

[StaticConstructorOnStartup]
internal static class SettingsPaperHost {
    // Only native dialogs constructed for this mod enter the table. Category
    // windows, dialogs belonging to another mod and their rendering stay native.
    sealed class NativeHost(PlaybackMod owner) {
        internal PlaybackMod Owner{get;}=owner;
        bool attempted,redirected;
        internal bool DrawPaper(bool authoredAvailable,bool repaint,Func<bool> open,Action close){
            if(redirected)return false;
            if(!authoredAvailable||attempted)return true;
            if(!repaint)return false;
            attempted=true;
            redirected=open();
            if(redirected)close();
            return !redirected;
        }
    }
    static readonly ConditionalWeakTable<Window,NativeHost> owners=new();
    static SettingsPaperHost(){
        var hooks=new Harmony("rimmod.ratkin.settings.book");
        HarmonyMethod Hook(string name)=>new(typeof(SettingsPaperHost),name);
        foreach(var type in new[]{typeof(Dialog_ModSettings),typeof(Dialog_Options)}){
            hooks.Patch(AccessTools.Constructor(type,new[]{typeof(Mod)}),postfix:Hook(nameof(Configure)));
            hooks.Patch(AccessTools.DeclaredMethod(type,"DoWindowContents"),prefix:Hook(nameof(Draw)));
            hooks.Patch(AccessTools.DeclaredMethod(type,"PreClose"),prefix:Hook(nameof(BeginClose)),finalizer:Hook(nameof(EndClose)));
        }
        hooks.Patch(AccessTools.Method(typeof(Window),"OnAcceptKeyPressed"),prefix:Hook(nameof(Accept)));
        hooks.Patch(AccessTools.Method(typeof(Window),"OnCancelKeyPressed"),prefix:Hook(nameof(Cancel)));
    }
    static void Configure(Window __instance,Mod __0){
        if(__0 is not PlaybackMod owner)return;
        owners.Add(__instance,new(owner));
        __instance.doWindowBackground=false;
        __instance.drawShadow=false;
        __instance.doCloseX=false;
        __instance.doCloseButton=false;
        __instance.optionalTitle=null;
    }
    static bool Draw(Window __instance,Rect __0){
        if(!owners.TryGetValue(__instance,out var host))return true;
        // Escape can remove this window during InnerWindowOnGUI, before it
        // calls DoWindowContents on the same stack frame.
        if(!Find.WindowStack.IsOpen(__instance))return false;
        if(!host.DrawPaper(RatkinSettingsEntryProof.SettingsEntryRoute.HasAuthoredPage,
            Event.current?.type==EventType.Repaint,
            ()=>RatkinSettingsEntryProof.SettingsEntryRoute.TryOpen(Find.WindowStack),()=>__instance.Close(false)))return false;
        var view=host.Owner.HostedBook;
        view.ShowClose=true;
        // Ask Verse which window owns this point before the scaled book groups
        // change GUIToScreenPoint. The button still clips in page coordinates.
        view.HostPointerAllowed=!Mouse.IsInputBlockedNow;
        view.Draw(__0);
        if(view.CloseRequested)__instance.Close();
        return false;
    }
    static bool Accept(Window __instance){
        if(!owners.TryGetValue(__instance,out var host))return true;
        if(host.Owner.FinishHostNumber(true))Event.current?.Use();
        // Otherwise the focused paper button receives Return in its normal GUI pass.
        return false;
    }
    static bool Cancel(Window __instance){
        if(!owners.TryGetValue(__instance,out var host) || !host.Owner.FinishHostNumber(false))return true;
        Event.current?.Use();
        return false;
    }
    static void BeginClose(Window __instance,out PlaybackMod __state){
        owners.TryGetValue(__instance,out var host);
        __state=host?.Owner;
        __state?.BeginHostClose();
    }
    static void EndClose(PlaybackMod __state)=>__state?.EndHostClose();
}
