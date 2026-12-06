using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

internal static class NativeChatReplacement
{
    internal sealed class Episode
    {
        internal Pawn Speaker;
        internal Map Map;
        internal int View, NativeDrawFrame=-1;
        internal bool Presented, Retired;
    }

    sealed class Interaction
    {
        internal Pawn Speaker, Recipient;
        internal MoteBubble Mote;
        internal Episode Episode;
        internal bool Ambiguous;
    }

    readonly record struct DrawRequest(MoteBubble Mote, Episode Episode, Vector3 Position, bool Flip);

    static readonly ConditionalWeakTable<MoteBubble,Episode> episodes=new();
    static readonly List<DrawRequest> deferred=new(12);
    static Interaction interaction;
    static int worldDepth;
    static bool replaying;

    static bool Active => PlaybackMod.Enabled && PlaybackMod.Preferences is
        {Emotes:true,SocialFaces:true,ReplaceNativeEmotes:true} && IsoRim.Api.View3DActive;

    internal static void Install(Harmony h)
    {
        var interact=AccessTools.DeclaredMethod(typeof(Pawn_InteractionsTracker),nameof(Pawn_InteractionsTracker.TryInteractWith),
            new[]{typeof(Pawn),typeof(InteractionDef)});
        var make=AccessTools.DeclaredMethod(typeof(MoteMaker),nameof(MoteMaker.MakeInteractionBubble),
            new[]{typeof(Pawn),typeof(Pawn),typeof(ThingDef),typeof(Texture2D),typeof(Color?)});
        var world=AccessTools.DeclaredMethod(typeof(DynamicDrawManager),nameof(DynamicDrawManager.DrawDynamicThings));
        var draw=AccessTools.DeclaredMethod(typeof(MoteBubble),"DrawAt",new[]{typeof(Vector3),typeof(bool)});
        if(interact==null||make==null||world==null||draw==null)return;
        HarmonyMethod Hook(string method)=>new(typeof(NativeChatReplacement),method);
        h.Patch(interact,prefix:Hook(nameof(BeginInteraction)),postfix:Hook(nameof(AfterInteraction)),
            finalizer:Hook(nameof(EndInteraction)));
        h.Patch(make,postfix:Hook(nameof(MadeMote)));
        h.Patch(world,prefix:Hook(nameof(BeginWorld)),finalizer:Hook(nameof(EndWorld)));
        h.Patch(draw,prefix:Hook(nameof(DeferMote)),postfix:Hook(nameof(AfterNativeMote)));
    }

    static void BeginInteraction(Pawn ___pawn,Pawn __0,InteractionDef __1,out Interaction __state)
    {
        __state=interaction;
        interaction=Active && __1==InteractionDefOf.Chitchat && ___pawn?.Map!=null &&
            ___pawn.Map==Find.CurrentMap && __0?.Map==___pawn.Map
            ? new Interaction{Speaker=___pawn,Recipient=__0} : null;
    }

    static void MadeMote(Pawn __0,Pawn __1,MoteBubble __result)
    {
        if(interaction is not {} current||current.Speaker!=__0||current.Recipient!=__1||__result==null)return;
        if(current.Mote!=null)current.Ambiguous=true;
        else current.Mote=__result;
    }

    internal static Episode Bind(Pawn speaker,Pawn recipient)
    {
        if(interaction is not {Mote:not null,Ambiguous:false,Episode:null} current||
            current.Speaker!=speaker||current.Recipient!=recipient)return null;
        return current.Episode=new Episode{Speaker=speaker,Map=speaker.Map,View=EmoteComposite.ViewGeneration};
    }

    static void AfterInteraction(bool __result)
    {
        if(__result && interaction is {Mote:not null,Episode:not null,Ambiguous:false} current)
            episodes.Add(current.Mote,current.Episode);
    }

    static void EndInteraction(Interaction __state)=>interaction=__state;

    static void BeginWorld(out bool __state)
    {
        __state=Active;
        if(__state)worldDepth++;
    }

    static void EndWorld(bool __state,Exception __exception)
    {
        if(!__state || --worldDepth!=0 || deferred.Count==0)return;
        try{
            foreach(var draw in deferred){
                bool submitted=false;
                if(__exception==null && Eligible(draw.Episode)){
                    if(draw.Episode.Retired && draw.Episode.Presented)continue;
                    try{
                        if(Find.UIRoot?.HideMotes!=true && draw.Mote.Alpha>0f)
                            submitted=EmoteComposite.TryDrawNativeChat(draw.Episode);
                    }catch(Exception e){
                        Log.WarningOnce($"[Ratkin3D] Native chat replacement fell back: {e.GetType().Name}",92138701);
                    }
                }
                if(submitted){draw.Episode.Presented=true;continue;}
                replaying=true;
                try{draw.Mote.DynamicDrawPhaseAt(DrawPhase.Draw,draw.Position,draw.Flip);}
                finally{replaying=false;}
            }
        }finally{deferred.Clear();}
    }

    static bool Eligible(Episode episode) => Active && episode.Speaker.Spawned &&
        episode.Speaker.Map==episode.Map && episode.Map==Find.CurrentMap &&
        EmoteComposite.IsCurrentView(episode.View);

    // Only the original draw of the matching Mote can claim this frame.
    // A deferred or replaced native draw leaves the ordinary GUI handoff available.
    static void AfterNativeMote(MoteBubble __instance,bool __runOriginal)
    {
        if(__runOriginal && Active && episodes.TryGetValue(__instance,out var episode) &&
            Eligible(episode) && Find.UIRoot?.HideMotes!=true && __instance.Alpha>0f)
            episode.NativeDrawFrame=Time.frameCount;
    }

    static bool DeferMote(MoteBubble __instance,Vector3 __0,bool __1)
    {
        if(replaying || worldDepth!=1 || !episodes.TryGetValue(__instance,out var episode) || !Eligible(episode))
            return true;
        deferred.Add(new DrawRequest(__instance,episode,__0,__1));
        return false;
    }
}