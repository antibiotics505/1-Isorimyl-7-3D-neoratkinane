using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;
using Verse.AI;
using RimWorld;

namespace RatkinFacePlaybackTest;

internal static class SocialEmotes {
    static readonly ConditionalWeakTable<LogEntry,object> seen=new();
    static readonly object Used=new();
    static readonly FieldInfo interaction=AccessTools.Field(typeof(PlayLogEntry_Interaction),"intDef");
    static readonly FieldInfo initiator=AccessTools.Field(typeof(PlayLogEntry_Interaction),"initiator");
    static readonly FieldInfo recipient=AccessTools.Field(typeof(PlayLogEntry_Interaction),"recipient");
    static readonly FieldInfo sentences=AccessTools.Field(typeof(PlayLogEntry_Interaction),"extraSentencePacks");

    sealed class Fight {
        internal MentalState_SocialFighting first, second;
    }
    static ConditionalWeakTable<MentalState_SocialFighting,Fight> fights=new();
    static readonly ConditionalWeakTable<MentalState_SocialFighting,object> loadedFights=new();
    internal static void ResetFights(){fights=new();}
    static bool Live=>Scribe.mode==LoadSaveMode.Inactive && Current.ProgramState==ProgramState.Playing;
    static bool Visible(Pawn actor)=>actor?.Spawned==true && actor.Map==Find.CurrentMap &&
        !actor.Position.Fogged(actor.Map) && actor.def.defName=="Ratkin";
    internal static bool Responsive(Pawn actor)=>!actor.Dead && !actor.Downed && actor.Awake();
    static bool Ready(Pawn actor)=>Visible(actor) && Responsive(actor);
    static bool Colonist(Pawn pawn)=>pawn?.IsFreeColonist==true;

    internal static void Install(Harmony h) {
        if(interaction!=null && initiator!=null && recipient!=null)
            h.Patch(AccessTools.Method(typeof(PlayLog),nameof(PlayLog.Add)),
                postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnAdded)));
        h.Patch(AccessTools.Method(typeof(Pawn_InteractionsTracker),nameof(Pawn_InteractionsTracker.StartSocialFight)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnFightStarted)));
        h.Patch(AccessTools.DeclaredMethod(typeof(MentalState_SocialFighting),nameof(MentalState_SocialFighting.ExposeData)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(MarkLoadedFight)));
        h.Patch(AccessTools.DeclaredMethod(typeof(MentalState_SocialFighting),nameof(MentalState_SocialFighting.PostEnd)),
            prefix:new HarmonyMethod(typeof(SocialEmotes),nameof(MatchLoadedFight)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnFightEnded)));
        h.Patch(AccessTools.DeclaredMethod(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnBreakStarted)));
        h.Patch(AccessTools.DeclaredMethod(typeof(TaleRecorder),nameof(TaleRecorder.RecordTale)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnMilestone)));
        h.Patch(AccessTools.DeclaredMethod(typeof(Pawn_TrainingTracker),nameof(Pawn_TrainingTracker.Train)),
            prefix:new HarmonyMethod(typeof(SocialEmotes),nameof(BeforeTraining)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(AfterTraining)));
        h.Patch(AccessTools.DeclaredMethod(typeof(MentalBreakWorker),nameof(MentalBreakWorker.TryStart)),
            postfix:new HarmonyMethod(typeof(SocialEmotes),nameof(OnDeclaredBreakStarted)));
    }
    // This worker identifies a declared break. A direct mental-state assignment may have another cause.
    static void OnDeclaredBreakStarted(MentalBreakWorker __instance,Pawn pawn,bool __result){
        if(__result && Live && PlaybackMod.Preferences is {Emotes:true,NonSocialFaces:true} &&
           pawn?.MentalState is {} state && state.def==__instance.def?.mentalState){
            if(state is MentalState_WanderOwnRoom)FaceLive47.NoteBreak(pawn,state,PersonalOutcomes.Event.Withdrawal);
            else if(state is MentalState_WanderSad)FaceLive47.NoteBreak(pawn,state,PersonalOutcomes.Event.SadWander);
            else if(state is MentalState_Berserk && __instance.def.defName=="Berserk")
                FaceLive47.NoteBreak(pawn,state,PersonalOutcomes.Event.Tantrum);
        }
    }
    static void OnBreakStarted(Pawn ___pawn,MentalStateDef stateDef,bool __result) {
        if(!__result || !Live || PlaybackMod.Preferences is not {Emotes:true,NonSocialFaces:true} ||
            ___pawn?.MentalState is not {} state || state.def!=stateDef)return;
        var kind=state switch {
            MentalState_InsultingSpree => PersonalOutcomes.Event.InsultBreak,
            MentalState_TantrumAll or MentalState_TargetedTantrum or MentalState_BedroomTantrum => PersonalOutcomes.Event.Tantrum,
            MentalState_FireStartingSpree => PersonalOutcomes.Event.FireStarting,
            MentalState_WanderPsychotic => PersonalOutcomes.Event.Daze,
            MentalState_PanicFleeFire => PersonalOutcomes.Event.FirePanic,
            _=>PersonalOutcomes.Event.None
        };
        if(kind!=PersonalOutcomes.Event.None)FaceLive47.NoteBreak(___pawn,state,kind);
    }
    // These four original producers record the result after success and identify the worker.
    static void OnMilestone(TaleDef def,Tale __result){
        if(__result is not Tale_SinglePawnAndDef tale || tale.def!=def || !Live ||
           PlaybackMod.Preferences is not {Emotes:true,NonSocialFaces:true})return;
        bool master=def==TaleDefOf.GainedMasterSkillWithPassion;
        bool built=def==TaleDefOf.CompletedLongConstructionProject;
        bool crafted=def==TaleDefOf.CompletedLongCraftingProject;
        bool research=def==TaleDefOf.FinishedResearchProject;
        if(!master && !built && !crafted && !research)return;
        var pawn=tale.pawnData?.pawn;
        if(!Ready(pawn))return;
        var item=tale.defData?.def;
        SkillDef skill=master?item as SkillDef:research && item is ResearchProjectDef?SkillDefOf.Intellectual:
            item is ThingDef && built?SkillDefOf.Construction:item is ThingDef && crafted?pawn.CurJob?.bill?.recipe?.workSkill:null;
        if(skill==null || pawn.skills?.skills is not {} records)return;
        for(int i=0;i<records.Count;i++){
            if(records[i].def!=skill)continue;
            if(records[i].passion is Passion.Minor or Passion.Major)
                FaceLive47.NoteCompleted(pawn,records[i].passion==Passion.Major?PersonalOutcomes.Event.Milestone:PersonalOutcomes.Event.QuietMilestone);
            return;
        }
    }
    static void BeforeTraining(Pawn_TrainingTracker __instance,TrainableDef td,Pawn trainer,bool complete,
        DefMap<TrainableDef,bool> ___learned,out bool __state){
        __state=!complete && Live && PlaybackMod.Preferences is {Emotes:true,NonSocialFaces:true} &&
            td!=null && Ready(trainer) && trainer.CurJob is {} job && JobDefOf.Train!=null &&
            job.def==JobDefOf.Train && job.targetA.Thing==__instance.pawn && !___learned[td];
    }
    static void AfterTraining(TrainableDef td,DefMap<TrainableDef,bool> ___learned,Pawn trainer,bool __state){
        if(__state && ___learned[td])FaceLive47.NoteCompleted(trainer,PersonalOutcomes.Event.Trained);
    }
    static void AcceptedSocial(LogEntry entry,InteractionDef def,List<RulePackDef> packs){
        if(!Live || packs==null || seen.TryGetValue(entry,out _) ||
           initiator.GetValue(entry) is not Pawn a || recipient.GetValue(entry) is not Pawn b || a==b)return;
        bool recruit=def==InteractionDefOf.RecruitAttempt, proposal=def==InteractionDefOf.MarriageProposal;
        var accepted=recruit?RulePackDefOf.Sentence_RecruitAttemptAccepted:proposal?RulePackDefOf.Sentence_MarriageProposalAccepted:RulePackDefOf.Sentence_RomanceAttemptAccepted;
        var rejected=recruit?RulePackDefOf.Sentence_RecruitAttemptRejected:proposal?RulePackDefOf.Sentence_MarriageProposalRejected:RulePackDefOf.Sentence_RomanceAttemptRejected;
        if(accepted==null || !packs.Contains(accepted) || packs.Contains(rejected) ||
           (proposal && packs.Contains(RulePackDefOf.Sentence_MarriageProposalRejectedBrokeUp)))return;
        // Consume this exact log packet once, even if an actor is currently ineligible.
        seen.Add(entry,Used);
        bool showA=Ready(a),showB=Ready(b);
        if(!showA && !showB)return;
        if(recruit){
            if(a.Faction==null || a.Faction!=b.Faction || b.RaceProps?.Humanlike!=true)return;
            if(showA)FaceLive47.NoteCompleted(a,PersonalOutcomes.Event.Recruiting);
            if(showB && ThoughtDefOf.RecruitedMe!=null &&
               b.needs?.mood?.thoughts.memories.GetFirstMemoryOfDef(ThoughtDefOf.RecruitedMe) is Thought_MemorySocial opinion &&
               opinion.otherPawn==a && opinion.age==0 && opinion.OpinionOffset()>0)
                FaceLive47.NoteCompleted(b,PersonalOutcomes.Event.Recruited);
            return;
        }
        var relation=proposal?PawnRelationDefOf.Fiance:PawnRelationDefOf.Lover;
        int now=Find.TickManager.TicksGame;
        if(relation==null || a.relations?.GetDirectRelation(relation,b)?.startTicks!=now)return;
        var kind=proposal?PersonalOutcomes.Event.Engaged:PersonalOutcomes.Event.NewPartners;
        if(showA)FaceLive47.NoteCompleted(a,kind);
        if(showB)FaceLive47.NoteCompleted(b,kind);
    }
    static void OnAdded(LogEntry entry) {
        if(entry is not PlayLogEntry_Interaction || PlaybackMod.Preferences?.Emotes!=true)return;
        var def=interaction.GetValue(entry) as InteractionDef;
        if(def==null)return;
        if(def==InteractionDefOf.TameAttempt){
            if(!Live || !PlaybackMod.Preferences.NonSocialFaces || sentences?.GetValue(entry) is not List<RulePackDef> result ||
                RulePackDefOf.Sentence_RecruitAttemptAccepted==null || !result.Contains(RulePackDefOf.Sentence_RecruitAttemptAccepted) ||
                result.Contains(RulePackDefOf.Sentence_RecruitAttemptRejected) || seen.TryGetValue(entry,out _))return;
            if(initiator.GetValue(entry) is Pawn handler && Ready(handler)){seen.Add(entry,Used);FaceLive47.NoteTamed(handler);}
            return;
        }
        if(!PlaybackMod.Enabled || !PlaybackMod.Preferences.SocialFaces)return;
        if(def==InteractionDefOf.MarriageProposal || def==InteractionDefOf.RecruitAttempt){
            AcceptedSocial(entry,def,sentences?.GetValue(entry) as List<RulePackDef>);
            return;
        }
        Pawn actor;
        int row;
        if(def==InteractionDefOf.RomanceAttempt) {
            if(!Live || sentences?.GetValue(entry) is not List<RulePackDef> packs)return;
            if(RulePackDefOf.Sentence_RomanceAttemptAccepted!=null && packs.Contains(RulePackDefOf.Sentence_RomanceAttemptAccepted)){
                AcceptedSocial(entry,def,packs);
                return;
            }
            if(RulePackDefOf.Sentence_RomanceAttemptRejected==null || !packs.Contains(RulePackDefOf.Sentence_RomanceAttemptRejected))return;
            actor=initiator.GetValue(entry) as Pawn;
            if(!Ready(actor))return;
            row=ReactionTable.AwkwardSmile;
        } else {
            string name=def.defName;
            row=name switch {"Chitchat"=>0,"DeepTalk"=>15,"KindWords"=>2,"Slight"=>17,"Insult"=>6,_=>-1};
            if(row<0)return;
            actor=(name=="Chitchat" || name=="DeepTalk"?initiator:recipient).GetValue(entry) as Pawn;
            if(!Visible(actor))return;
        }
        if(seen.TryGetValue(entry,out _))return;
        seen.Add(entry,Used);
        var native=def==InteractionDefOf.Chitchat && recipient.GetValue(entry) is Pawn other
            ? NativeChatReplacement.Bind(actor,other):null;
        FaceLive47.NoteSocial(actor,row,native);
    }
    static void OnFightStarted(Pawn ___pawn, Pawn otherPawn) {
        if(!Live || !Colonist(___pawn) || !Colonist(otherPawn) || ___pawn==otherPawn ||
            ___pawn.MentalState is not MentalState_SocialFighting a || a.otherPawn!=otherPawn ||
            otherPawn.MentalState is not MentalState_SocialFighting b || b.otherPawn!=___pawn ||
            fights.TryGetValue(a,out _) || fights.TryGetValue(b,out _))return;
        RegisterFight(a,b);
    }

    static void MarkLoadedFight(MentalState_SocialFighting __instance) {
        if(Scribe.mode==LoadSaveMode.PostLoadInit)loadedFights.GetValue(__instance,static _=>Used);
    }

    static void MatchLoadedFight(MentalState_SocialFighting __instance) {
        // At the first native PostEnd, its own handler may already be clear.
        // The other handler still has the reciprocal loaded state until native recovery runs.
        if(!Live || !loadedFights.TryGetValue(__instance,out _) || fights.TryGetValue(__instance,out _))return;
        var actor=__instance.pawn;
        var partner=__instance.otherPawn;
        if(!Colonist(actor) || !Colonist(partner) || actor==partner || !actor.Spawned || !partner.Spawned ||
            actor.Map!=partner.Map || actor.MentalState is {} current && current!=__instance ||
            partner.MentalState is not MentalState_SocialFighting other ||
            other.pawn!=partner || other.otherPawn!=actor ||
            !loadedFights.TryGetValue(other,out _) || fights.TryGetValue(other,out _))return;
        loadedFights.Remove(__instance);
        loadedFights.Remove(other);
        RegisterFight(__instance,other);
    }

    static void RegisterFight(MentalState_SocialFighting a,MentalState_SocialFighting b) {
        var pair=new Fight {first=a,second=b};
        fights.Add(a,pair);fights.Add(b,pair);
        FaceLive47.ClearFightEnd(a.pawn);FaceLive47.ClearFightEnd(b.pawn);
    }
    static void OnFightEnded(MentalState_SocialFighting __instance) {
        if(!fights.TryGetValue(__instance,out var pair))return;
        if(pair.first.pawn.MentalState==pair.first || pair.second.pawn.MentalState==pair.second)return;
        fights.Remove(pair.first);fights.Remove(pair.second);
        if(!Live || PlaybackMod.Preferences is not {Emotes:true,SocialFaces:true})return;
        foreach(var participant in new[]{pair.first.pawn,pair.second.pawn})
            if(Colonist(participant) && Ready(participant) && participant.MentalState is not MentalState_SocialFighting)
                FaceLive47.NoteFightEnd(participant);
    }
}

