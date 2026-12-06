using RimWorld;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;
static class PairedAffection {
 internal static Pawn Partner(Pawn p) {
  if(PlaybackMod.Preferences?.Emotes!=true || p.CurJob?.def!=JobDefOf.Lovin ||
     p.jobs.curDriver?.GetType()!=typeof(JobDriver_Lovin) || p.jobs.curDriver.CurToilIndex!=3) return null;
  var partner=p.CurJob.targetA.Thing as Pawn;
  if(partner==null || !partner.Spawned || partner.Map!=p.Map || partner.def!=p.def ||
     !Clothing59.Scoped(partner) || !p.DevelopmentalStage.Adult() || !partner.DevelopmentalStage.Adult() ||
     p.ageTracker.AgeBiologicalYears<18 || partner.ageTracker.AgeBiologicalYears<18 ||
     p.Downed || partner.Downed || p.Dead || partner.Dead ||
     !LovePartnerRelationUtility.LovePartnerRelationExists(p,partner)) return null;
  var bed=p.CurrentBed();
  return bed!=null && bed==p.CurJob.targetB.Thing && partner.CurrentBed()==bed &&
    partner.CurJob?.def==JobDefOf.Lovin && partner.CurJob.targetA.Thing==p && partner.CurJob.targetB.Thing==bed &&
    partner.jobs.curDriver?.GetType()==typeof(JobDriver_Lovin) && partner.jobs.curDriver.CurToilIndex==3 ? partner:null;
 }
}
