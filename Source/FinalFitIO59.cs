using RimWorld;
using RatkinFacePlaybackTest.ClothingCache;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
    sealed record FinalReadResult(FinalGeometry Geometry,long Generation,long DiskEpoch=-1):IFitInstallData;
    sealed record FinalWriteResult(bool Durable,bool DiskHit):IFitInstallData;
    sealed record ResidentOutfit(string Key,long Generation,FinalGeometry Geometry);
    static readonly ResidentOutfit[] finalResidents=new ResidentOutfit[8];
    static int nextResident;
    internal static long FinalWorkerReads,FinalDirectReads,FinalOwnerReuses;

    internal static long FinalHintReads;
    internal static void BindFinalReadAhead(FitStore store){
        store.AdmitFinalHint=(key,generation)=>{
            if(generation!=store.ContactGeneration||ResidentFinal(key,generation)!=null)return;
            Interlocked.Increment(ref FinalHintReads);
            FetchFinal(key,generation,CancellationToken.None);
        };
    }

    // Recipes schedule reads only. The live renderer independently hashes its complete sources and rules.
    static string OutfitHint(string shape,string bodyName,IEnumerable<string> ordered,string hair=null){
        // Both menu and live jobs supply loaded Def/mesh names, never a native Thing or process ID.
        return FitStore.FinalHintPrefix+CacheCompatibility59.ReadAheadHintScope+"/"+(shape??"")+"/"+(bodyName??"")+"\n"+string.Join("\n",ordered)+(hair==null?"":"\n:hair:\n"+hair);
    }
    static void HintFinalInventory(List<Apparel> visible,string shape=null,Part body=null,string hair=null){
        if(visible.Count==0||visible.Any(a=>!assets.ContainsKey(a.def.defName)))return;
        if(hair!=null&&!visible.Any(a=>HeadwearRuntime59.NeedsHairForFinal(a.def.defName)))hair=null;
        var hint=OutfitHint(shape,body?.mesh.name,visible.Select(a=>a.def.defName),hair);
        ClothingFitCache59.Store.HintContacts(new("",hint));
    }
    static Func<CancellationToken,IFitInstallData> PrepareMenuFinal(string address,FinalGeometry graph,string broad,string exact,long expectedEpoch){
        var store=ClothingFitCache59.Store;
        long generation=store.ContactGeneration;
        var perform=graph==null?PrepareFinalRead(address,verifyDisk:true):PrepareFinalWrite(address,graph,expectedEpoch);
        return token=>{
            var result=perform(token);
            if(result is FinalReadResult {Geometry:not null} or FinalWriteResult {Durable:true}){
                store.RememberFinalHint(broad,address,generation,token);
                store.RememberFinalHint(exact,address,generation,token);
            }
            return result;
        };
    }

    static FinalGeometry ResidentFinal(string key,long generation){
        for(int i=0;i<finalResidents.Length;i++){
            var entry=Volatile.Read(ref finalResidents[i]);
            if(entry?.Key==key&&entry.Generation==generation)return entry.Geometry;
        }
        return null;
    }

    static FinalGeometry DecodeFinal(byte[] bytes){
        if(bytes==null)return null;
        try{return FinalGeometry.Decode(bytes);}
        catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or OverflowException or FormatException){return null;}
    }

    static FinalGeometry FetchFinal(string key,long generation,CancellationToken token)=>FetchFinal(key,generation,token,out _);

    static FinalGeometry FetchFinal(string key,long generation,CancellationToken token,out long diskEpoch){
        var store=ClothingFitCache59.Store;
        var graph=DecodeFinal(store.ReadFinal(key,out diskEpoch,token));
        token.ThrowIfCancellationRequested();
        if(store.ContactGeneration!=generation)return null;
        if(graph!=null){
            int slot=(int)((uint)Interlocked.Increment(ref nextResident)%(uint)finalResidents.Length);
            Volatile.Write(ref finalResidents[slot],new ResidentOutfit(key,generation,graph));
        }
        return graph;
    }

    static FinalGeometry ReadFinalOutfit(string key,bool lastChance,out bool direct){
        direct=false;
        var store=ClothingFitCache59.Store;
        long generation=store.ContactGeneration;
        var resident=ResidentFinal(key,generation);
        if(resident!=null||!lastChance)return resident;
        direct=true;
        Interlocked.Increment(ref FinalDirectReads);
        return FetchFinal(key,generation,CancellationToken.None);
    }

    static Func<CancellationToken,IFitInstallData> PrepareFinalRead(string key,bool verifyDisk=false){
        long generation=ClothingFitCache59.Store.ContactGeneration;
        return token=>{
            token.ThrowIfCancellationRequested();
            long diskEpoch=-1;
            var graph=verifyDisk?null:ResidentFinal(key,generation);
            if(graph==null){
                Interlocked.Increment(ref FinalWorkerReads);
                graph=FetchFinal(key,generation,token,out diskEpoch);
            }
            return new FinalReadResult(graph,generation,diskEpoch);
        };
    }

    static Func<CancellationToken,IFitInstallData> PrepareFinalWrite(string key,FinalGeometry graph,long expectedEpoch){
        var store=ClothingFitCache59.Store;
        long generation=store.ContactGeneration;
        return token=>{
            token.ThrowIfCancellationRequested();
            var prior=store.ReadFinal(key,out long epoch,token);
            if(epoch<0||epoch!=expectedEpoch||store.ContactGeneration!=generation)return new FinalWriteResult(false,false);
            var payload=graph.Encode(token);
            token.ThrowIfCancellationRequested();
            bool same=prior!=null&&prior.AsSpan().SequenceEqual(payload);
            bool saved=same||store.WriteFinal(key,epoch,payload,token);
            return new FinalWriteResult(saved&&store.ContactGeneration==generation,same);
        };
    }
}
