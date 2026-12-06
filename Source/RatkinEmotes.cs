using UnityEngine;
using Verse;
using RimWorld;

namespace RatkinFacePlaybackTest;

public sealed class EmoteSession : GameComponent {
 internal static int epoch;
 public EmoteSession(Game game) {}
 public override void GameComponentUpdate() => RatkinEmotes.PrepareScreenResources();
 public override void FinalizeInit() { epoch++; SocialEmotes.ResetFights(); EmoteComposite.Reset(); }
}

static class RatkinEmotes {
 internal struct Tracker { internal Verse.AI.MentalState lastBreak; internal PersonalOutcomes.Event outcome; internal PersonalOutcomes.RepeatTimes repeat;
 internal Verse.AI.JobDriver disturbedDriver; internal int disturbedUntil,disturbedJob,sleepViewGeneration;
 internal int lastCorpse,corpseUntil,lastWorkExit;
 internal (int Frame,int View,int Row,bool NewView)? removalRequest; internal int removalView,removalBurstView,transientCue; internal bool playingRemoval; internal int innerRemovalUntil, fightQuietAt; internal int reason; internal PopupVariants variants; internal CombatPopupEpisode combat; internal Inspiration lastInspiration; internal int inspiredAt; internal EmoteBudget.Ticket ticket; internal Thing carriedItem; internal int loadStack; internal bool heavyLoad,socialPlaying; internal int pendingSocial,socialView; internal NativeChatReplacement.Episode pendingNativeChat,playingNativeChat; internal int epoch, frame, start, next; internal int previous,vomitJob,healthTick; internal bool poisoned,vomited,seriousInjury,coldStress,heatStress; internal int[] lastExit; internal int injuryHediffCount; internal int row,loops,side,sideStart; internal bool playing; internal int partnerJob,selfJob;  internal bool paired; internal bool initialized;

 internal void StartEpisode(int tick,bool reservationHeld=false) {
  if(!reservationHeld && ticket!=null) {
   EmoteBudget.Leave(ticket);
   ticket.Start=-1; // A new episode can start before the simulation tick advances.
  }
  playing=true;
  start=tick;
  next=tick+90;
  loops=Math.Clamp(PlaybackMod.Preferences.EmoteLoops,1,4);
 }
 }
 static Camera edgeCamera;
 static float leftEdge,rightEdge;
 internal static void BeginHead(FaceLive47.State face)
 {
  edgeCamera=face?.emote.playing==true && PlaybackMod.Preferences?.Emotes==true?Find.Camera:null;
  leftEdge=float.PositiveInfinity;rightEdge=float.NegativeInfinity;
 }
 internal static void IncludeHead(Mesh mesh,Matrix4x4 matrix)
 {
  if(edgeCamera==null)return;
  var b=mesh.bounds;var lo=b.min;var hi=b.max;
  for(int i=0;i<8;i++){
   var p=matrix.MultiplyPoint3x4(new Vector3((i&1)==0?lo.x:hi.x,(i&2)==0?lo.y:hi.y,(i&4)==0?lo.z:hi.z));
   float x=edgeCamera.WorldToScreenPoint(p).x;
   leftEdge=Math.Min(leftEdge,x);rightEdge=Math.Max(rightEdge,x);
  }
 }
 static Mesh frames;
 static Material material; static MaterialPropertyBlock atlasProperties;
 // Ordered from lowest to highest priority; transitions are tracked independently.
 static readonly string[] names=ReactionTable.Names;
 static int Signals(Pawn pawn,FaceLive47.State face,ref Tracker t,int tick) {
  var c=face.source.channels;
  var job=pawn.CurJobDef?.defName;
  if(!t.initialized || t.healthTick!=tick) {
   t.healthTick=tick;
   t.poisoned=pawn.health?.hediffSet.HasHediff(RimWorld.HediffDefOf.FoodPoisoning)==true;
   var hs=pawn.health?.hediffSet;
   float cold=hs?.GetFirstHediffOfDef(HediffDefOf.Hypothermia)?.Severity??0f;
   float heat=hs?.GetFirstHediffOfDef(HediffDefOf.Heatstroke)?.Severity??0f;
   t.coldStress=cold>=(t.coldStress?.08f:.12f);t.heatStress=heat>=(t.heatStress?.08f:.12f);
   float health=pawn.health?.summaryHealth.SummaryHealthPercent??1f;
   var count=pawn.health?.hediffSet.hediffs.Count??0;
   if(health>=.70f){t.seriousInjury=false;t.injuryHediffCount=-1;}
   else if(health<=.45f && !t.seriousInjury && count!=t.injuryHediffCount) {
    t.injuryHediffCount=count;
    var hediffs=pawn.health.hediffSet.hediffs;
    for(int i=0;i<hediffs.Count;i++) if(hediffs[i] is Hediff_Injury) {t.seriousInjury=true;break;}
   }
  }
  int flags=ReactionTable.JobFlag(job);
  if(job=="DoBill" && pawn.CurJob?.bill?.recipe?.workSkill?.defName is "Crafting" or "Artistic") flags|=1<<14;
  if(job=="Play_MusicalInstrument" && pawn.CurJob?.targetA.Thing is not Building_MusicalInstrument {IsBeingPlayed:true}) flags=0;
  if(job=="UseTelescope" && (pawn.pather.MovingNow || pawn.CurJob.targetB.Cell!=pawn.Position)) flags=0;
  if(job=="ViewArt" && (pawn.CurJob?.targetA.Thing is not {} art || !art.TryGetQuality(out var quality) || quality<QualityCategory.Masterwork)) flags=0;
  if(job=="Rescue" && pawn.CurJob?.targetA.Pawn?.Downed!=true) flags=0;
  if(c[5].shape=="cheerful") flags|=1<<0;
  if(pawn.jobs?.curDriver?.asleep==true) flags|=1<<1;
  if(c[0].shape=="blush" && job!="Lovin") flags|=1<<2;
  if(pawn.MentalStateDef?.defName=="WanderConfused" || c[5].shape=="confused" || face.mouthShape=="confused") flags|=1<<3;
  var carried=pawn.carryTracker?.CarriedThing;
  int stack=carried?.stackCount??0;
  if(carried!=t.carriedItem || stack!=t.loadStack){t.carriedItem=carried;t.loadStack=stack;t.heavyLoad=carried!=null && carried.GetStatValue(StatDefOf.Mass)*stack>=15f;}
  if(t.heavyLoad && job is "HaulToCell" or "HaulToContainer")flags|=1<<4;
  var inspiration=pawn.mindState?.inspirationHandler?.CurState;
  if(t.lastInspiration!=inspiration){if(t.initialized && inspiration!=null)t.inspiredAt=tick;t.lastInspiration=inspiration;}
  if(t.seriousInjury || (t.inspiredAt!=0 && t.inspiredAt==tick) || c[5].shape=="surprise" || face.mouthShape=="surprise")flags|=1<<5;
  var weapon=pawn.equipment?.Primary;
  bool observed=WeaponEquipment59.TryReadPopupWeapon(pawn,out bool held,out bool reloading);
  bool attacking=(job=="AttackMelee" || job=="AttackStatic") && pawn.CurJob.targetA.IsValid;
  if(t.combat.Observe(weapon?.thingIDNumber??-1,observed,held,reloading,pawn.Drafted,attacking))flags|=1<<6;
  if(t.coldStress || c[0].shape=="cold") flags|=1<<7;
  if(t.heatStress || c[0].shape=="hot") flags|=1<<8;
  if(c[6].shape=="tear") flags|=1<<9;
  if(t.poisoned) flags|=1<<10;
  if(job=="FleeAndCower") flags|=1<<11;
  return flags;
 }
 internal static Mesh Frames() {
  if(frames!=null) return frames;
  var mesh=new Mesh();
  mesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
  mesh.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
  mesh.triangles=new[]{0,2,1,0,3,2};
  mesh.RecalculateBounds();frames=mesh;return frames;
 }
 static Texture2D highAtlas, standardAtlas, activeAtlas;
 static bool? attemptedHigh;
 static int atlasVersion, appliedVersion;

 internal static void InstallAtlasReload(HarmonyLib.Harmony harmony) {
  // ReloadContent queues the actual content load. Invalidate after its worker has finished.
  harmony.Patch(HarmonyLib.AccessTools.Method(typeof(ModContentPack),"ReloadContentInt"),
   postfix:new HarmonyLib.HarmonyMethod(typeof(RatkinEmotes),nameof(InvalidateAtlases)));
 }
 static void InvalidateAtlases() => Interlocked.Increment(ref atlasVersion);

 static Texture2D LoadAtlas(bool high) {
  ref var cached=ref (high ? ref highAtlas : ref standardAtlas);
  if(cached==null)
   cached=ContentFinder<Texture2D>.Get(high ? "RatkinEmotes/Reactions" : "RatkinEmotes/ReactionsStandard",false);
  return cached;
 }
 static bool LostActiveAtlas => activeAtlas is not null && activeAtlas==null;
 internal static void ApplyQuality() {
  if(material==null)return;
  bool high=PlaybackMod.Preferences?.HighQualityEmoji ?? true;
  int version=Volatile.Read(ref atlasVersion);
  if(version!=appliedVersion){
   highAtlas=standardAtlas=null;
   appliedVersion=version;
  }else if(attemptedHigh==high && !LostActiveAtlas)return;

  attemptedHigh=high;
  NativeEmotePages.Select(high,PlaybackMod.Pack.RootDir);
  // In native mode the original atlas is only needed for fallback. Prefer the smaller standard sheet.
  var next=NativeEmotePages.Enabled ? (LoadAtlas(false) ?? LoadAtlas(true)) : LoadAtlas(high);
  if(next==null && !NativeEmotePages.Enabled){
   if(activeAtlas!=null)next=activeAtlas;
   else next=LoadAtlas(!high);
   string quality=high ? "high" : "standard";
   Log.Warning(next!=null
    ? $"[Ratkin3D] Missing {quality} emote atlas. Using the available atlas."
    : $"[Ratkin3D] Missing {quality} and fallback emote atlases. Overhead emotes are unavailable.");
  }
  if(next==null){activeAtlas=null;material.mainTexture=null;return;}
  if(ReferenceEquals(activeAtlas,next) && material.mainTexture==next)return;
  next.filterMode=FilterMode.Bilinear;
  material.mainTexture=next;
  activeAtlas=next;
 }
 internal static void PrepareScreenResources(){
  if(material==null)return;
  if(appliedVersion!=Volatile.Read(ref atlasVersion) || LostActiveAtlas)ApplyQuality();
  EmoteComposite.Prepare(activeAtlas!=null || NativeEmotePages.Enabled ? Find.CurrentMap : null,material);
 }
 internal static void Prepare() {
  if(material!=null) return;
  Frames();
  atlasProperties=new MaterialPropertyBlock();
  material=new Material(DefDatabase<ShaderDef>.GetNamed("RatkinEmoteBillboard").Shader);
  var contour=ContentFinder<Texture2D>.Get("RatkinEmotes/Contour",true);contour.filterMode=FilterMode.Bilinear;material.SetTexture("_Contour",contour);
  attemptedHigh=null;
  ApplyQuality();

 }
 internal static Vector4 AtlasTile(int tile)=>new(tile%39*62f/2432f,tile/39*62f/4096f,62f/2432f,62f/4096f);
 internal static int FrameAt(int row,int ticks,int loops) {
  int phase=PhaseAt(row,ticks,loops);
  return phase<0 ? -1 : ReactionTable.Tiles[ReactionTable.Start[row]+phase];
 }
 internal static int PhaseAt(int row,int ticks,int loops) {
  var ends=ReactionTable.Ends[row]; long elapsed=(long)ticks*1000000/60;
  if(ticks<0 || elapsed>=(long)ends[^1]*loops) return -1;
  int phase=(int)(elapsed%ends[^1]);
  int index=Array.BinarySearch(ends,phase);
  return index>=0?index+1:~index;
 }
 internal static bool DisturbanceInView(Pawn pawn){
  if(!pawn.Spawned || pawn.Map!=Find.CurrentMap || pawn.Position.Fogged(pawn.Map))return false;
  var camera=Find.Camera;
  if(camera==null)return false;
  var point=camera.WorldToViewportPoint(pawn.DrawPos);
  return point.z>0f && point.x>=0f && point.x<=1f && point.y>=0f && point.y<=1f;
 }
    internal static void StageRemovalRequest(ref (int Frame,int View,int Row,bool NewView)? pending, ref int burstView, ref int burstUntil,
                                            int view, int tick, int frame, int clip)
    {
        bool newView = burstView != view;
        if (pending is {} old)
        {
            int viewAge = unchecked(view - old.View);
            if (viewAge < 0 || (viewAge == 0 && unchecked(frame - old.Frame) <= 1))
                return;
        }
        else if (!newView && tick < burstUntil)
        {
            // Extend only a burst that a valid Draw already consumed.
            burstUntil = tick + 120;
            return;
        }

        burstView = view;
        pending = (frame, view, clip, newView);
        // A staged request must not start the cue or the cooldown before Draw.
        burstUntil = 0;
    }

    internal static bool TakeRemovalRequest(ref (int Frame,int View,int Row,bool NewView)? pending, out (int Frame,int View,int Row,bool NewView)? snapshot, ref int burstUntil,
                                            int view, int frame, int tick, bool visible, bool enabled)
    {
        snapshot = pending;
        if (snapshot is not {} request)
            return false;

        int viewAge = unchecked(view - request.View);
        int frameAge = unchecked(frame - request.Frame);
        if (viewAge < 0 || (viewAge == 0 && frameAge < 0))
            return false; // A late caller cannot take a newer request.

        if (viewAge != 0 || frameAge > 1 || !enabled)
        {
            pending = null;
            return false;
        }
        if (!visible)
            return false;

        pending = null;
        burstUntil = tick + 120;
        return true;
    }
 static bool CanPresentRemoval(ref Tracker t,int tick,int cue,int removalRow){
  if(t.seriousInjury||(cue & ((7<<10)|(1<<6)))!=0)return false;
  if(!t.playing)return tick>=t.next;
  // Ordinary blush is transient. Paired affection does not set this cue.
  int transient=t.transientCue;
  return transient!=0&&((cue&transient)==0 ||
      (removalRow==ReactionTable.InnerRemoval && transient==(1<<2)));
 }
 internal static void Draw(Pawn pawn, FaceLive47.State face,Vector3 anchor,bool hidden) {
  if(face==null) return;
  int view=EmoteComposite.ViewGeneration;
  ref var t=ref face.emote;
  if((activeAtlas==null && !NativeEmotePages.Enabled) || PlaybackMod.Preferences?.Emotes!=true || hidden || !pawn.Spawned || pawn.Map!=Find.CurrentMap ||
     pawn.Position.Fogged(pawn.Map)) {
   EmoteBudget.Leave(t.ticket);
   t=default;return;
  }
  if(t.playing&&t.socialPlaying&&t.socialView!=view){
   EmoteBudget.Leave(t.ticket);
   t.playing=false;
   t.socialPlaying=false;
  }
  var camera=Find.Camera;
  var point=camera.WorldToScreenPoint(anchor);
  if(point.z<=0f){
   t.disturbedDriver=null;
   TakeRemovalRequest(ref t.removalRequest,out _,ref t.innerRemovalUntil,view,UnityEngine.Time.frameCount,0,false,PlaybackMod.Preferences.NonSocialFaces);
   if(t.playing&&(t.reason==PersonalOutcomes.DisturbedReason||t.playingRemoval))t.playing=false;
   t.playingRemoval=false;
   EmoteBudget.Leave(t.ticket);
   return;
  }
  int frame=UnityEngine.Time.frameCount, tick=Find.TickManager.TicksGame;
  int cue=Signals(pawn,face,ref t,tick);
  var partner=PairedAffection.Partner(pawn);
  bool trackSleep=t.disturbedDriver!=null || (t.playing && t.reason==PersonalOutcomes.DisturbedReason);
  bool sleepInView=trackSleep && camera.pixelRect.Contains(new Vector2(point.x,point.y));
  int selfJob=pawn.CurJob?.loadID??-1, partnerJob=partner?.CurJob?.loadID??-1;
  bool newPair=partner!=null && (t.selfJob!=selfJob || t.partnerJob!=partnerJob);
  if(!t.initialized || t.epoch!=EmoteSession.epoch) {
   t=new Tracker{initialized=true,combat=t.combat,lastInspiration=t.lastInspiration,epoch=EmoteSession.epoch,frame=frame,previous=cue,paired=partner!=null,selfJob=selfJob,partnerJob=partnerJob,healthTick=tick,poisoned=t.poisoned,coldStress=t.coldStress,heatStress=t.heatStress,seriousInjury=t.seriousInjury,vomitJob=pawn.CurJobDef?.defName=="Vomit"?pawn.CurJob.loadID:-1};return;
  }
  bool frameGap=frame-t.frame>2;
  if(t.disturbedDriver!=null){
   bool sameSleep=t.disturbedDriver==pawn.jobs?.curDriver && t.disturbedJob==selfJob && t.sleepViewGeneration==EmoteComposite.ViewGeneration;
   if(!sameSleep || frameGap || !sleepInView || tick>=t.disturbedUntil || !PlaybackMod.Preferences.NonSocialFaces)
    t.disturbedDriver=null;
   else if(!t.disturbedDriver.asleep){
    t.disturbedDriver=null;
    if(t.outcome==PersonalOutcomes.Event.None && pawn.CurJob is {forceSleep:false} &&
       SocialEmotes.Responsive(pawn) && RestUtility.ShouldWakeUp(pawn))
     t.outcome=PersonalOutcomes.Event.Disturbed;
   }
  }
  if(t.playing && t.reason==PersonalOutcomes.DisturbedReason && (!sleepInView || frameGap || t.sleepViewGeneration!=EmoteComposite.ViewGeneration)){
   t.playing=false;EmoteBudget.Leave(t.ticket);
  }
  if(frameGap){t.previous=cue;t.vomited=false;t.pendingSocial=0;t.pendingNativeChat=null;t.selfJob=selfJob;t.partnerJob=partnerJob;newPair=false;}
  bool removalInView=(t.removalRequest.HasValue||t.playingRemoval)&&camera.pixelRect.Contains(new Vector2(point.x,point.y));
  bool tookRemoval=TakeRemovalRequest(ref t.removalRequest,out var removal,ref t.innerRemovalUntil,view,frame,tick,removalInView,PlaybackMod.Preferences.NonSocialFaces);
  if(t.playingRemoval&&(frameGap||!removalInView||t.removalView!=view)){
   t.playing=false;
   t.playingRemoval=false;
   EmoteBudget.Leave(t.ticket);
  }
  if(t.removalBurstView!=view||(frameGap&&!tookRemoval)||!PlaybackMod.Preferences.NonSocialFaces)t.innerRemovalUntil=0;
  if(tookRemoval&&removal.Value.NewView){
   t.previous&=~(1<<ReactionTable.InnerRemoval);
   if(t.lastExit!=null)t.lastExit[ReactionTable.InnerRemoval]=0;
  }
  if(tick<t.innerRemovalUntil) {
   cue|=1<<ReactionTable.InnerRemoval;
   // A queued native clothing change can spend several seconds in its equip-delay toil.
   var change=pawn.CurJobDef;
   if(change!=null && (change==JobDefOf.Wear || change==JobDefOf.RemoveApparel))
    t.innerRemovalUntil=tick+120;
  }
  t.frame=frame;t.paired=partner!=null;
  if(newPair){t.selfJob=selfJob;t.partnerJob=partnerJob;}
  int entered=cue & ~t.previous;
  int exited=t.previous & ~cue;
  while(exited!=0) {
   int bit=System.Numerics.BitOperations.TrailingZeroCount((uint)exited);
   t.lastExit??=new int[32]; t.lastExit[bit]=tick+1;exited &= exited-1;
  }
  int checking=entered;
  while(checking!=0 && t.lastExit!=null) {
   int bit=System.Numerics.BitOperations.TrailingZeroCount((uint)checking);
   if(t.lastExit[bit]!=0 && tick+1-t.lastExit[bit]<120)entered &= ~(1<<bit);
   checking &= checking-1;
  }
  if((t.previous & PersonalOutcomes.WorkMask)!=0 && (cue & PersonalOutcomes.WorkMask)==0)t.lastWorkExit=tick+1;
  if((entered & PersonalOutcomes.WorkMask)!=0 && ((t.previous & PersonalOutcomes.WorkMask)!=0 ||
      (t.lastWorkExit!=0 && tick+1-t.lastWorkExit<120)))entered &= ~PersonalOutcomes.WorkMask;
  t.previous=cue;
  if(t.vomited) {entered|=1<<12;t.vomited=false;}
  if(!PlaybackMod.Preferences.NonSocialFaces){entered=0;newPair=false;if(!t.socialPlaying)t.playing=false;}
  if(!PlaybackMod.Preferences.SocialFaces && t.socialPlaying)t.playing=false;
  bool requestedRemoval=tookRemoval&&(entered & (1<<ReactionTable.InnerRemoval))!=0;
  entered&=~(1<<ReactionTable.InnerRemoval);
  if(newPair && (entered & (7<<10))==0) {
   t.playingRemoval=false;t.transientCue=0;t.socialPlaying=false;t.reason=t.row=2;t.StartEpisode(tick);
  } else if(entered!=0) {
   int facial=entered & ((1<<13)-1);
   int rank=System.Numerics.BitOperations.Log2((uint)(facial!=0?facial:entered));
   int previousRank=t.playing?t.reason:-1;
   if((tick>=t.next && !t.playing) || ((rank>=10 && rank<=12 && (previousRank>12 || rank>previousRank)) || (rank==5 && t.seriousInjury && !(previousRank is 10 or 11 or 12)))) {
    t.playingRemoval=false;t.transientCue=rank==2||PersonalOutcomes.Work(rank)?1<<rank:0;t.socialPlaying=false;t.reason=rank==5 && t.seriousInjury?19:rank;t.row=t.variants.Choose(t.reason,pawn.thingIDNumber,tick);t.StartEpisode(tick);
    // A shorter alternate must not create extra opportunities in the original clip's time window.
    if(ReactionTable.Ends[t.row][^1]<ReactionTable.Ends[t.reason][^1]){
     long micros=(long)ReactionTable.Ends[t.reason][^1]*t.loops;
     t.next=Math.Max(t.next,tick+(int)((micros*60+999999)/1000000)+1);
    }
   }
  }
  if(frameGap || !PlaybackMod.Preferences.SocialFaces)t.fightQuietAt=0;
  if(t.fightQuietAt!=0 && tick>=t.fightQuietAt){
   t.fightQuietAt=0;
   if(t.pendingSocial==0 && pawn.MentalState is not Verse.AI.MentalState_SocialFighting)
    t.pendingSocial=ReactionTable.AwkwardSmile+1;
  }
  if(t.outcome!=PersonalOutcomes.Event.None){
   bool allowed=PersonalOutcomes.Social(t.outcome)?PlaybackMod.Preferences.SocialFaces:PlaybackMod.Preferences.NonSocialFaces;
   if(!frameGap && allowed && SocialEmotes.Responsive(pawn))PersonalOutcomes.Present(ref t,tick,cue,pawn.thingIDNumber);
   else t.outcome=PersonalOutcomes.Event.None;
  }
  if(t.pendingSocial>0){
   if(PlaybackMod.Preferences.SocialFaces && !t.playing && tick>=t.next &&
      (t.pendingSocial!=ReactionTable.AwkwardSmile+1 || (!t.seriousInjury && (cue & (7<<10))==0 && SocialEmotes.Responsive(pawn) && pawn.MentalState is not Verse.AI.MentalState_SocialFighting))){t.playingRemoval=false;t.transientCue=0;t.socialPlaying=true;t.reason=t.row=t.pendingSocial-1;t.playingNativeChat=t.pendingNativeChat;t.StartEpisode(tick);}
   t.pendingSocial=0;t.pendingNativeChat=null;
  }
  if(t.playing&&t.socialPlaying)t.socialView=view;
  if(!t.playing || !t.socialPlaying || t.row!=0)t.playingNativeChat=null;
  int age=tick-t.start;
  int phase=t.playing?PhaseAt(t.row,age,t.loops):-1;
  if(phase<0){if(t.playingNativeChat!=null)t.playingNativeChat.Retired=true;t.playingNativeChat=null;t.playing=false;t.playingRemoval=false;}
  bool showRemoval=requestedRemoval&&CanPresentRemoval(ref t,tick,cue,removal.Value.Row)&&SocialEmotes.Responsive(pawn);
  if((!t.playing&&!showRemoval)||material==null||frames==null){
   EmoteBudget.Leave(t.ticket);return;
  }
  float size=76f*Prefs.UIScale;
  if(t.sideStart!=t.start || t.side==0){t.sideStart=t.start;var facing=pawn.Rotation.FacingCell;t.side=Vector3.Dot(camera.worldToCameraMatrix.inverse.MultiplyVector(Vector3.right),new Vector3(facing.x,0,facing.z))>=0?1:-1;if(partner!=null){float dx=camera.WorldToScreenPoint(pawn.DrawPos).x-camera.WorldToScreenPoint(partner.DrawPos).x;t.side=Mathf.Abs(dx)>1?(dx>0?1:-1):(pawn.thingIDNumber>partner.thingIDNumber?1:-1);}}
  float extent=edgeCamera!=null && rightEdge>=leftEdge?Mathf.Max(0,t.side>0?rightEdge-point.x:point.x-leftEdge):size*.22f;
  // The ellipse starts 56/248 across the cell. Reserve one quarter of its width outside the hair.
  float center=extent+size*((124f-56f+45f)/248f);
  var offset=new Vector2(t.side*center,-size*.22f);

  var bounds=new Rect(point.x+offset.x-size*.5f,point.y-offset.y-size*.4125f,size,size*.825f);
  if(!camera.pixelRect.Overlaps(bounds)){EmoteBudget.Leave(t.ticket);return;}
  if(!EmoteComposite.IsCurrentView(view))return;
  if(showRemoval&&EmoteBudget.TryAdmitRemoval(ref t.ticket,pawn.thingIDNumber,t.start,tick,bounds.center)){
   t.playingRemoval=true;t.removalView=view;t.transientCue=0;t.socialPlaying=false;
   t.reason=2;t.row=removal.Value.Row;t.StartEpisode(tick,reservationHeld:true);age=phase=0;
   if(ReactionTable.Ends[t.row][^1]<ReactionTable.Ends[t.reason][^1]){
    long micros=(long)ReactionTable.Ends[t.reason][^1]*t.loops;
    t.next=Math.Max(t.next,tick+(int)((micros*60+999999)/1000000)+1);
   }
  }
  if(!t.playing)return;
  int tile=ReactionTable.Tiles[ReactionTable.Start[t.row]+phase];
  long totalMicros=(long)ReactionTable.Ends[t.row][^1]*t.loops;
  int totalTicks=(int)((totalMicros*60+999999)/1000000);
  float edge=Mathf.Clamp01(Math.Min(age+1,totalTicks-age)/8f);
  atlasProperties.SetFloat("_Opacity",edge*edge*(3f-2f*edge));
  if(!EmoteBudget.Admit(ref t.ticket,pawn.thingIDNumber,t.start,t.reason,t.seriousInjury,bounds.center)){t.playing=false;t.playingRemoval=false;return;}
  var matrix=Matrix4x4.Translate(anchor);
  atlasProperties.SetVector("_ScreenScale",new Vector4(size*2/Screen.width,size*1.65f/Screen.height,offset.x*2/Screen.width,offset.y*2/Screen.height));
  atlasProperties.SetVector("_Tile",AtlasTile(tile));
  EmoteComposite.Queue(pawn,face,frames,matrix,material,atlasProperties,phase,activeAtlas,view);
 }
}




