using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

internal static class OfficialSettingsEntryAdapter {
    static Type owner;
    internal static bool Install(Harmony harmony, Type modType){
        if(harmony==null)throw new ArgumentNullException(nameof(harmony));
        if(modType==null||!typeof(Mod).IsAssignableFrom(modType))throw new ArgumentException(nameof(modType));
        if(owner!=null)throw new InvalidOperationException("Official settings entry already installed");
        var host=AccessTools.DeclaredMethod(typeof(Dialog_Options),"DoModOptions",new[]{typeof(Listing_Standard)});
        var repaint=AccessTools.Method(typeof(Window),"InnerWindowOnGUI",new[]{typeof(int)});
        if(host==null||repaint==null)return false;
        owner=modType;
        try {
            harmony.Patch(host,transpiler:new HarmonyMethod(typeof(OfficialSettingsEntryAdapter),nameof(RewriteOfficialClick)));
            harmony.Patch(repaint,prefix:new HarmonyMethod(typeof(SettingsEntryRoute),nameof(SettingsEntryRoute.DrawUncoveredOrigin)));
        }
        catch {
            harmony.Unpatch(host,HarmonyPatchType.Transpiler,harmony.Id);
            owner=null;
            throw;
        }
        return true;
    }
    static void FromOfficialRow(WindowStack stack,Mod mod,Dialog_Options origin){
        if(owner!=null&&owner.IsInstanceOfType(mod)){
            if(SettingsEntryRoute.TryOpenFromOrigin(stack,origin)) return;
        }
        stack.Add(new Dialog_ModSettings(mod));
    }
    internal static IEnumerable<CodeInstruction> RewriteOfficialClick(IEnumerable<CodeInstruction> original){
        var body=original.ToList();
        var native=AccessTools.Constructor(typeof(Dialog_ModSettings),new[]{typeof(Mod)});
        var add=AccessTools.Method(typeof(WindowStack),nameof(WindowStack.Add),new[]{typeof(Window)});
        var replacement=AccessTools.DeclaredMethod(typeof(OfficialSettingsEntryAdapter),nameof(FromOfficialRow));
        var targets=Enumerable.Range(0,Math.Max(0,body.Count-1)).Where(i=>
            body[i].opcode==OpCodes.Newobj&&Equals(body[i].operand,native)&&
            (body[i+1].opcode==OpCodes.Call||body[i+1].opcode==OpCodes.Callvirt)&&Equals(body[i+1].operand,add)).ToArray();
        if(targets.Length!=1)return body;
        var j=targets[0];if(body[j+1].labels.Count>0||body[j].blocks.Count>0||body[j+1].blocks.Count>0)return body;
        var origin=new CodeInstruction(OpCodes.Ldarg_0);origin.labels.AddRange(body[j].labels);
        body[j]=origin;body[j+1]=new CodeInstruction(OpCodes.Call,replacement);
        return body;
    }
}
