using HarmonyLib;
using RimWorld;
using Verse;

namespace RatkinFacePlaybackTest;

internal static class PersonalOutcomes {
    internal const int WorkMask=(1<<4)|(1<<13)|(1<<14);
    // A scheduling reason only. The actual artwork comes from existing reaction rows.
    internal const int WitnessReason=60;
    // Keep sleep episode lifetime and budget identity separate from the artwork.
    internal const int DisturbedReason=35;
    internal enum Event : byte { None, Nuzzle, Meal, Party, RoughRest, Tamed, Trained, Milestone, QuietMilestone, NewPartners, Engaged, Recruiting, Recruited, NoTable, Disturbed, RawMeal, RottenMeal, Bedroom, PleasantRest, Recreation, Relief, Rescue, HumaneRelease, Grief, RelationshipLoss, FreshCorpse, RottenCorpse, InsultBreak, Tantrum, Withdrawal, SadWander, Daze, FirePanic, FireStarting }
    internal static bool Social(Event kind)=>kind is Event.Nuzzle or Event.Party or Event.RelationshipLoss or Event.HumaneRelease or Event.NewPartners or Event.Engaged or Event.Recruiting or Event.Recruited;
    internal struct RepeatTimes {
        int nuzzle,meal,party,rest,grief,recreation,relief,rescue,release,training,partnership,recruit,achievement;
        internal readonly int Until(Event kind)=>kind switch {Event.Milestone or Event.QuietMilestone=>achievement,Event.Trained=>training,Event.NewPartners or Event.Engaged=>partnership,Event.Recruiting or Event.Recruited=>recruit,Event.Nuzzle=>nuzzle,Event.Meal or Event.NoTable or Event.RawMeal or Event.RottenMeal=>meal,Event.Recreation=>recreation,Event.Relief=>relief,Event.Rescue=>rescue,Event.HumaneRelease=>release,Event.Party=>party,Event.Grief or Event.RelationshipLoss=>grief,_=>rest};
        internal void Set(Event kind,int tick){
            switch(kind){
                case Event.Milestone:case Event.QuietMilestone:achievement=tick;break;
                case Event.Trained:training=tick;break;
                case Event.NewPartners:case Event.Engaged:partnership=tick;break;
                case Event.Recruiting:case Event.Recruited:recruit=tick;break;
                case Event.Nuzzle:nuzzle=tick;break;case Event.Grief:case Event.RelationshipLoss:grief=tick;break;case Event.Rescue:rescue=tick;break;case Event.HumaneRelease:release=tick;break;case Event.Recreation:recreation=tick;break;case Event.Relief:relief=tick;break;case Event.RawMeal:case Event.RottenMeal:case Event.NoTable:case Event.Meal:meal=tick;break;case Event.Party:party=tick;break;default:rest=tick;break;}
        }
    }
    static ThoughtDef happyNude, fineMeal, lavishMeal, freshCorpse, rottenCorpse;

    // Built once from installed definitions. Only a receipt for this pawn reaches the sign check.
    static readonly Dictionary<ThoughtDef,Event> extra=new();
    static void Register(ThoughtDef def,Event kind){if(def!=null)extra[def]=kind;}
    static void RegisterInstalled(){
        foreach(var key in new[]{
            ("AteWithoutTable",Event.NoTable),("SleepDisturbed",Event.Disturbed),
            ("AteRawFood",Event.RawMeal),("AteRottenFood",Event.RottenMeal),
            ("Rescued",Event.Rescue),("ReleasedHealthyPrisoner",Event.HumaneRelease),
            ("WitnessedDeathAlly",Event.Grief),("WitnessedDeathNonAlly",Event.Grief),("BondedAnimalReleased",Event.Grief),
            ("SleptOutside",Event.RoughRest),("SleptInBedroom",Event.Bedroom),("SleptInBarracks",Event.Bedroom),
            ("JoyActivityInImpressiveRecRoom",Event.Recreation),("Catharsis",Event.Relief),
            ("AttendedWedding",Event.Party),("GotMarried",Event.Party),
            ("BrokeUpWithMeMood",Event.RelationshipLoss),("RejectedMyProposalMood",Event.RelationshipLoss),
            ("DivorcedMeMood",Event.RelationshipLoss),("BondedAnimalDied",Event.Grief),
            ("BondedAnimalLost",Event.Grief),("KnowColonistDied",Event.Grief)})
            Register(DefDatabase<ThoughtDef>.GetNamedSilentFail(key.Item1),key.Item2);
        happyNude=DefDatabase<ThoughtDef>.GetNamedSilentFail("HappyNude");
        fineMeal=DefDatabase<ThoughtDef>.GetNamedSilentFail("AteFineMeal");
        lavishMeal=DefDatabase<ThoughtDef>.GetNamedSilentFail("AteLavishMeal");
        freshCorpse=DefDatabase<ThoughtDef>.GetNamedSilentFail("ObservedLayingCorpse");
        rottenCorpse=DefDatabase<ThoughtDef>.GetNamedSilentFail("ObservedLayingRottingCorpse");
    }
    internal static void Install(Harmony h){
        RegisterInstalled();
        h.Patch(AccessTools.DeclaredMethod(typeof(Thought_MemoryObservation),nameof(Thought_MemoryObservation.TryMergeWithExistingMemory)),
            postfix:new HarmonyMethod(typeof(PersonalOutcomes),nameof(OnObservation)));
        h.Patch(AccessTools.DeclaredMethod(typeof(Thought_Memory),nameof(Thought_Memory.TryMergeWithExistingMemory)),
            postfix:new HarmonyMethod(typeof(PersonalOutcomes),nameof(OnMemory)));
    }
    internal static bool Work(int reason)=>reason is 4 or 13 or 14;
    internal static int RemovalRow(Pawn pawn){
        if(TraitDefOf.Nudist==null || pawn.story?.traits?.HasTrait(TraitDefOf.Nudist)!=true)
            return ReactionTable.InnerRemoval;
        var def=happyNude;
        if(def?.Worker==null || pawn.needs?.mood==null)return -1;
        var actual=def.Worker.CurrentState(pawn);
        if(!actual.Active || (uint)actual.StageIndex>=(uint)def.stages.Count ||
           ThoughtUtility.ThoughtNullified(pawn,def) || def.effectMultiplyingStat!=null)return -1;
        return def.stages[actual.StageIndex].baseMoodEffect*def.Worker.MoodMultiplier(pawn)>0 ? 0 : -1;
    }
    static void OnObservation(Thought_MemoryObservation __instance,bool showBubble,int ___targetThingID){
        if(!showBubble || ___targetThingID<=0 || __instance.def==null || PlaybackMod.Preferences?.Emotes!=true || __instance.pawn?.def?.defName!="Ratkin")return;
        var type=__instance.def==freshCorpse?Event.FreshCorpse:__instance.def==rottenCorpse?Event.RottenCorpse:Event.None;
        if(type!=Event.None)FaceLive47.NoteMemory(__instance,type,___targetThingID);
    }
    static void OnMemory(Thought_Memory __instance,bool showBubble){
        if(!showBubble || __instance.def==null || PlaybackMod.Preferences?.Emotes!=true || __instance.pawn?.def?.defName!="Ratkin")return;
        var def=__instance.def;
        var type=def==ThoughtDefOf.Nuzzled?Event.Nuzzle:(def==fineMeal || def==lavishMeal)?Event.Meal:
            def==ThoughtDefOf.SleptOnGround?Event.RoughRest:def==ThoughtDefOf.AttendedParty?Event.Party:extra.TryGetValue(def,out var enrolled)?enrolled:Event.None;
        if(type!=Event.None)FaceLive47.NoteMemory(__instance,type,0);
    }
    internal static void Note(ref RatkinEmotes.Tracker t,Thought_Memory memory,Event kind,int source,int tick){
        if(kind==Event.Disturbed){
            var driver=memory.pawn.jobs?.curDriver;
            if(t.disturbedDriver==null && driver is {asleep:true} && !t.seriousInjury &&
               memory.MoodOffset()<0 && RatkinEmotes.DisturbanceInView(memory.pawn))
            {
                t.sleepViewGeneration=EmoteComposite.ViewGeneration;
                t.disturbedJob=memory.pawn.CurJob?.loadID??-1;
                t.disturbedUntil=tick+Math.Max(0,memory.DurationTicks-memory.age);
                t.disturbedDriver=driver;
            }
            return;
        }
        bool witness=source>0;
        if(witness && t.lastCorpse==source && tick<t.corpseUntil)return;
        if(t.outcome>=Event.InsultBreak || (!witness && (tick<t.repeat.Until(kind) || t.outcome>=Event.FreshCorpse)))return;
        if((t.playing || tick<t.next) && !(witness && t.playing && !t.socialPlaying && Work(t.reason)))return;
        if(t.seriousInjury || !SocialEmotes.Responsive(memory.pawn))return;
        float impact=memory.MoodOffset();
        if(kind==Event.Bedroom)kind=impact>0?Event.PleasantRest:Event.RoughRest;
        if(witness || kind is Event.RawMeal or Event.RottenMeal or Event.RoughRest or Event.NoTable or Event.Grief or Event.RelationshipLoss ? !(impact<0) : !(impact>0))return;
        if(witness){t.lastCorpse=source;t.corpseUntil=tick+600;}
        else t.repeat.Set(kind,tick+600);
        t.outcome=kind;
    }
    internal static void Present(ref RatkinEmotes.Tracker t,int tick,int cue,int pawnID){
        var kind=t.outcome;
        t.outcome=Event.None;
        bool witness=kind>=Event.FreshCorpse;
        bool interruptWork=witness && t.playing && !t.socialPlaying && Work(t.reason);
        bool endSleep=kind==Event.Disturbed && !t.socialPlaying && t.reason==1;
        if(t.seriousInjury || (cue&(7<<10))!=0 || (!interruptWork && !endSleep && (t.playing || tick<t.next)))return;
        // Discard a reservation from the previous episode even when both events fell in the same tick.
        if((interruptWork || endSleep) && t.ticket!=null){EmoteBudget.Leave(t.ticket);t.ticket.Start=-1;}
        t.row=kind switch { Event.FreshCorpse=>19, Event.RottenCorpse=>10, Event.InsultBreak=>ReactionTable.AwkwardSmile,
            Event.Tantrum=>6, Event.RoughRest or Event.Withdrawal=>17, Event.SadWander=>9, Event.Daze=>28, Event.FirePanic=>11,
            Event.RawMeal=>34, Event.RottenMeal=>10, Event.PleasantRest or Event.Relief or Event.Rescue=>26, Event.Recreation or Event.HumaneRelease=>0,
            Event.FireStarting=>32, Event.Meal=>16, Event.NoTable=>34, Event.Disturbed=>34, Event.Grief or Event.RelationshipLoss=>17,
            Event.NewPartners=>18, Event.Engaged or Event.Recruited=>22, Event.QuietMilestone or Event.Recruiting=>26, Event.Trained=>36, Event.Milestone=>25,
            Event.Party=>33, Event.Tamed=>36, Event.Nuzzle=>18, _=>0 };
        t.reason=kind==Event.Disturbed?DisturbedReason:kind==Event.FirePanic?11:witness?WitnessReason:kind is Event.RawMeal or Event.RottenMeal?16:t.row;
        if(kind==Event.Nuzzle)t.reason=PopupVariants.Affection;
        if(kind is Event.Meal or Event.Party or Event.Tamed or Event.Nuzzle)
            t.row=t.variants.Choose(t.reason,pawnID,tick);
        t.playingRemoval=false;t.transientCue=0;t.playing=true;t.socialPlaying=Social(kind);
        t.start=tick;t.next=tick+90;t.loops=Math.Clamp(PlaybackMod.Preferences.EmoteLoops,1,4);
    }
}
