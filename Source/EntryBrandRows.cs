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

// Opt-in isolated candidate. Hooks draw calls, not window creation, loading
// and input. The settings list and loading summary don't call one another.
internal static class EntryBrandRows {
    static Type owner;
    static string package;
    static Texture2D wordmark,paper; static Func<float,Texture2D> level;
    static Rect? optionPaintArea,summaryPaintArea;
    static readonly MethodInfo tip=AccessTools.Method(typeof(TooltipHandler),nameof(TooltipHandler.TipRegion),new[]{typeof(Rect),typeof(TipSignal)});
    static readonly MethodInfo label=AccessTools.Method(typeof(Widgets),nameof(Widgets.Label),new[]{typeof(Rect),typeof(string)});
    static readonly MethodInfo box=AccessTools.Method(typeof(Widgets),nameof(Widgets.DrawBoxSolid),new[]{typeof(Rect),typeof(Color)});
    static readonly MethodInfo option=AccessTools.Method(typeof(Widgets),"DrawOptionBackground",new[]{typeof(Rect),typeof(bool)});
    static readonly MethodInfo category=AccessTools.Method(typeof(Mod),nameof(Mod.SettingsCategory),Type.EmptyTypes);
    static readonly MethodInfo metaName=AccessTools.PropertyGetter(typeof(ModMetaData),nameof(ModMetaData.Name));
    static HarmonyMethod Hook(string n)=>new(typeof(EntryBrandRows),n);
    internal static bool Install(Harmony optionsOwner,Harmony loadingOwner,Type modType,string packageId,Texture2D art,Texture2D repeatPaper,Func<float,Texture2D> levelAt=null){
        if(optionsOwner==null||loadingOwner==null||modType==null||!typeof(Mod).IsAssignableFrom(modType)||
           string.IsNullOrEmpty(packageId)||art==null||repeatPaper==null||owner!=null)return false;
        var settings=OptionsHost();
        if(settings==null)return false;
        var summary=SummaryHost();  // versions without the optional summary do not affect settings.
        owner=modType;package=packageId;wordmark=art;paper=repeatPaper;level=levelAt;
        optionsOwner.Patch(settings,transpiler:Hook(nameof(Options)));
        if(summary!=null)loadingOwner.Patch(summary,transpiler:Hook(nameof(Summary)));
        return true;
    }
    internal static MethodInfo OptionsHost()=>AccessTools.DeclaredMethod(typeof(Dialog_Options),"DoModOptions",new[]{typeof(Listing_Standard)});
    internal static MethodInfo SummaryHost(){
        // Find the row closure by its actual field and DrawContents signature rather than its compiler ordinal.
        var methods=typeof(ModMetaData).Assembly.GetType("Verse.ModSummaryWindow")?.GetNestedTypes(BindingFlags.Public|BindingFlags.NonPublic)
            .Where(t=>t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Count(f=>f.FieldType==typeof(ModMetaData))==1)
            .SelectMany(t=>t.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
            .Where(m=>m.Name.StartsWith("<DrawContents>b__",StringComparison.Ordinal) && m.ReturnType==typeof(void)
                  && m.GetParameters().Select(x=>x.ParameterType).SequenceEqual(new[]{typeof(Rect)}))
            .ToArray();
        return methods?.Length==1 ? methods[0] : null;
    }
    static bool Calls(CodeInstruction c,MethodInfo m)=>m!=null&&(c.opcode==OpCodes.Call||c.opcode==OpCodes.Callvirt)&&Equals(c.operand,m);
    static bool Safe(CodeInstruction c)=>c.blocks.Count==0;
    static bool IsTruncation(CodeInstruction c)=>c.operand is MethodInfo m && m.DeclaringType==typeof(GenText)&&m.Name=="Truncate";
    static int Slot(CodeInstruction c){
        if(c.opcode==OpCodes.Ldloc_0)return 0;if(c.opcode==OpCodes.Ldloc_1)return 1;
        if(c.opcode==OpCodes.Ldloc_2)return 2;if(c.opcode==OpCodes.Ldloc_3)return 3;
        if(c.opcode!=OpCodes.Ldloc&&c.opcode!=OpCodes.Ldloc_S)return -1;
        return c.operand switch {LocalVariableInfo local=>local.LocalIndex,byte b=>b,ushort s=>s,int i=>i,_=>-1};
    }
    static MethodInfo Draw(string n)=>AccessTools.DeclaredMethod(typeof(EntryBrandRows),n);
    static void Redirect(List<CodeInstruction> code,int i,MethodInfo to,params CodeInstruction[] pre){
        pre[0].labels.AddRange(code[i].labels);
        code[i]=new CodeInstruction(OpCodes.Call,to);
        code.InsertRange(i,pre);
    }
    internal static IEnumerable<CodeInstruction> Options(IEnumerable<CodeInstruction> input,MethodBase original){
        var c=input.ToList();var locals=original.GetMethodBody()?.LocalVariables;
        var labels=Enumerable.Range(7,Math.Max(0,c.Count-7)).Where(i=>Calls(c[i],label)&&IsTruncation(c[i-1])&&Calls(c[i-6],category)).ToArray();
        var fills=Enumerable.Range(0,c.Count).Where(i=>Calls(c[i],option)).ToArray();
        if(labels.Length!=1||fills.Length!=1||!Safe(c[labels[0]])||!Safe(c[fills[0]])||fills[0]>=labels[0])return c;
        var load=c[labels[0]-7];int local=Slot(load);
        if(locals==null||local<0||local>=locals.Count||locals[local].LocalType!=typeof(Mod))return c;
        CodeInstruction Fresh()=>new(load.opcode,load.operand);
        Redirect(c,labels[0],Draw(nameof(OptionLabel)),Fresh());
        for(int i=3;i<c.Count;i++){
            if(Calls(c[i],tip)&&Safe(c[i])&&Calls(c[i-2],category)&&Slot(c[i-3])==local){Redirect(c,i,Draw(nameof(OptionTooltip)),Fresh());break;}
        }
        Redirect(c,fills[0],Draw(nameof(OptionBackground)),Fresh());
        return c;
    }
    internal static IEnumerable<CodeInstruction> Summary(IEnumerable<CodeInstruction> input,MethodBase original){
        var c=input.ToList();
        var field=original.DeclaringType?.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
           .SingleOrDefault(f=>f.FieldType==typeof(ModMetaData));
        var labels=Enumerable.Range(4,Math.Max(0,c.Count-4)).Where(i=>Calls(c[i],label)&&IsTruncation(c[i-4])&&Slot(c[i-1])>=0&&Slot(c[i-2])>=0).ToArray();
        var fills=Enumerable.Range(0,c.Count).Where(i=>Calls(c[i],box)).ToArray();
        if(field==null||labels.Length!=1||fills.Length!=1||fills[0]>=labels[0]||!Safe(c[labels[0]])||!Safe(c[fills[0]])
           ||!c.Skip(fills[0]).Take(labels[0]-fills[0]).Any(x=>Calls(x,metaName)))return c;
        Redirect(c,labels[0],Draw(nameof(SummaryLabel)),new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,field));
        Redirect(c,fills[0],Draw(nameof(SummaryBackground)),new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,field));
        var hover=AccessTools.Method(typeof(Widgets),nameof(Widgets.DrawHighlightIfMouseover),new[]{typeof(Rect)});
        var highlights=Enumerable.Range(0,c.Count).Where(i=>Calls(c[i],hover)&&Safe(c[i])).ToArray();
        if(highlights.Length==1)Redirect(c,highlights[0],Draw(nameof(SummaryHover)),new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,field));
        var tips=Enumerable.Range(0,c.Count).Where(i=>Calls(c[i],tip)&&Safe(c[i])).ToArray();
        if(tips.Length==1)Redirect(c,tips[0],Draw(nameof(SummaryTooltip)),new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,field));
        return c;
    }
    static bool Own(Mod m)=>owner!=null&&m!=null&&owner.IsInstanceOfType(m);
    static bool Own(ModMetaData m)=>m!=null&&package!=null&&string.Equals(m.PackageId,package,StringComparison.OrdinalIgnoreCase);
    static void OptionBackground(Rect area,bool selected,Mod mod){
        bool branded=Own(mod)&&paper!=null;
        optionPaintArea=branded?area:null;
        if(branded){PaintPaper(area);PaintHover(area,selected);}else Widgets.DrawOptionBackground(area,selected);
    }
    static void SummaryBackground(Rect area,Color native,ModMetaData mod){
        // The native incompatible-version warning takes precedence over cosmetics.
        bool branded=Own(mod)&&mod.VersionCompatible&&paper!=null;
        summaryPaintArea=branded?area:null;
        if(branded)PaintPaper(area);else Widgets.DrawBoxSolid(area,native);
    }
    static void OptionLabel(Rect area,string text,Mod mod)=>PaintRowLabel(area,text,Own(mod),ref optionPaintArea);
    static void SummaryLabel(Rect area,string text,ModMetaData mod)=>PaintRowLabel(area,text,Own(mod)&&mod.VersionCompatible,ref summaryPaintArea);
    static void SummaryHover(Rect area,ModMetaData mod){
        if(Own(mod)&&mod.VersionCompatible&&paper!=null)PaintHover(area,false);
        else Widgets.DrawHighlightIfMouseover(area);
    }
    static void PaintRowLabel(Rect area,string text,bool own,ref Rect? pending){
        // Native text may extend beyond the background bounds in the summary.
        // Consume this row's paint bounds; never use a resolution/host offset.
        var bounds=pending;pending=null;
        if(own&&bounds is {} row){
            area=Rect.MinMaxRect(Math.Max(area.xMin,row.xMin),Math.Max(area.yMin,row.yMin),
                Math.Min(area.xMax,row.xMax),Math.Min(area.yMax,row.yMax));
            if(area.width>0&&area.height>0){PaintLabel(area,text,true);return;}
        }
        PaintLabel(area,text,false);
    }
    static void OptionTooltip(Rect area,TipSignal tip,Mod mod){if(!Own(mod))TooltipHandler.TipRegion(area,tip);}
    static void SummaryTooltip(Rect area,TipSignal tip,ModMetaData mod){if(!Own(mod)||!mod.VersionCompatible)TooltipHandler.TipRegion(area,tip);}
    static void PaintHover(Rect area,bool selected){
        if(Event.current?.type!=EventType.Repaint)return;
        bool over=Mouse.IsOver(area);
        if(!over&&!selected)return;
        Widgets.DrawBoxSolid(area,new Color32(125,43,78,(byte)(over?(Input.GetMouseButton(0)?62:38):24)));
    }
    // One repeat-sampled, opaque tile holds the accepted list palette and round dot.
    static void PaintPaper(Rect area){
        if(Event.current?.type!=EventType.Repaint||area.width<=0||area.height<=0)return;
        const float pitch=7f;
        float phase=(float)((Time.realtimeSinceStartupAsDouble/.88)%1);
        var old=GUI.color;
        try{
            GUI.color=Color.white;
            GUI.DrawTextureWithTexCoords(area,paper,new Rect(-phase,phase,area.width/pitch,area.height/pitch),false);
        }finally{GUI.color=old;}
    }
    static void PaintLabel(Rect rect,string native,bool branded){
        if(!branded||wordmark==null||wordmark.height<1){Widgets.Label(rect,native);return;}
        const float inset=3f;
        float ratio=(float)wordmark.width/wordmark.height;
        float h=Math.Min(rect.height-2*inset,(rect.width-2*inset)/ratio);
        if(Event.current?.type!=EventType.Repaint)return;
        float scale=MathF.Sqrt(GUI.matrix.m00*GUI.matrix.m00+GUI.matrix.m10*GUI.matrix.m10);
        if(h<=0)return;
        var art=level?.Invoke(h*ratio*scale)??wordmark;
        var old=GUI.color;
        try{GUI.color=Color.white;GUI.DrawTexture(new Rect(rect.x+inset,rect.y+(rect.height-h)*.5f,h*ratio,h),art);}
        finally{GUI.color=old;}
    }
}
