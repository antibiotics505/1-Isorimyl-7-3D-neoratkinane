using RatkinFacePlaybackTest.ClothingCache;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
    // Every Unity mesh stays private to this Wear until the native appearance owner claims it.
    sealed class PendingFinal(Pawn pawn,StrapPreparation owner,string key,Item[] expected,FinalGeometry.Installation stage) {
        internal readonly Game Game=Current.Game;
        internal readonly Map Map=pawn.Map;
        internal readonly long Generation=ClothingFitCache59.Store.ContactGeneration;
        internal readonly string Key=key;
        internal bool AdditionalHeadFit;
        internal readonly Item[] Expected=expected;
        internal readonly FinalGeometry.Installation Stage=stage;
        internal StrapPreparation Owner=owner;
        internal int ExpireFrame;
    }

    static readonly Dictionary<Pawn,PendingFinal> pendingFinals=new();

    static void DiscardFinal(Pawn pawn,PendingFinal entry){
        pendingFinals.Remove(pawn);
        entry.Stage.Dispose();
    }

    static PendingFinal PrepareFinalStage(Pawn pawn,StrapPreparation owner,string key,Item[] items,
        FinalGeometry graph,FitSelection selection,string shape,Part baseBody){
        var stage=graph.BeginInstall(selection,shape,baseBody);
        if(stage==null)return null;
        if(pendingFinals.TryGetValue(pawn,out var prior))DiscardFinal(pawn,prior);
        var result=new PendingFinal(pawn,owner,key,items,stage){AdditionalHeadFit=graph.NeedsHeadPlacementOrHair};
        pendingFinals.Add(pawn,result);
        return result;
    }

    static void EndFinalPreparation(Pawn pawn,StrapPreparation owner,bool nativeTransition){
        if(!pendingFinals.TryGetValue(pawn,out var entry)||!ReferenceEquals(entry.Owner,owner))return;
        if(!nativeTransition){DiscardFinal(pawn,entry);return;}
        // RimWorld can finish the delay one frame before its instantaneous Wear / first draw.
        entry.Owner=null;
        entry.ExpireFrame=UnityEngine.Time.frameCount+2;
    }

    static void SweepFinalPreparations(){
        if(pendingFinals.Count==0)return;
        foreach(var pair in pendingFinals.ToArray()){
            var entry=pair.Value;
            if(!ReferenceEquals(entry.Game,Current.Game)||!ReferenceEquals(pair.Key.Map,entry.Map)||
               entry.Generation!=ClothingFitCache59.Store.ContactGeneration||
               (entry.Owner!=null?!entry.Owner.NativeCurrent:UnityEngine.Time.frameCount>entry.ExpireFrame))
                DiscardFinal(pair.Key,entry);
        }
    }

    static bool TryTakePreparedFinal(Pawn pawn,string key,Item[] current,GarmentEnvelope59[] envelopes,out HandPlacement.Result hands){
        hands=null;
        if(!pendingFinals.TryGetValue(pawn,out var entry))return false;
        if(!ReferenceEquals(entry.Game,Current.Game)||!ReferenceEquals(entry.Map,pawn.Map)||
           entry.Generation!=ClothingFitCache59.Store.ContactGeneration||
           (entry.Owner!=null?!entry.Owner.NativeCurrent:UnityEngine.Time.frameCount>entry.ExpireFrame)){
            DiscardFinal(pawn,entry);
            return false;
        }
        if(entry.Key!=key||entry.Expected.Length!=current.Length)return false;
        for(int i=0;i<current.Length;i++)
            if(!ReferenceEquals(entry.Expected[i].Apparel,current[i].Apparel)||
               !ReferenceEquals(entry.Expected[i].Asset,current[i].Asset))return false;
        pendingFinals.Remove(pawn);
        using var stage=entry.Stage;
        while(!stage.Complete&&!stage.Failed)stage.Advance();
        if(!stage.Commit(current,envelopes,out hands))return false;
        Interlocked.Increment(ref FinalOwnerReuses);
        return true;
    }
}
