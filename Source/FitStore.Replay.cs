#nullable enable
namespace RatkinFacePlaybackTest.ClothingCache;

// A declined reservation remembers how to find already-owned coordinates, not the coordinates themselves.
internal sealed class PanelWriteReplay {
    readonly WeakReference<FitOutput> output;
    readonly WeakReference<Geometry> source;
    readonly string address,key;
    readonly long epoch;
    readonly FitReceipt? receipt;
    readonly OutfitKey[] history;
    readonly int count;
    readonly CancellationToken token;
    readonly TaskCompletionSource<FitWriteOutcome> notice=new(TaskCreationOptions.RunContinuationsAsynchronously);
    // The game attaches a factory backed by a weak reference to the installed Part.
    internal Func<Func<FitOutput>?>? Installed;
    internal long DescriptorBytes {get;}
    internal long RetainedBytes {get;}
    internal string Address=>address;
    internal string Key=>key;
    internal long Epoch=>epoch;
    internal Task<FitWriteOutcome> Completion=>notice.Task;

    internal PanelWriteReplay(FitStore disk,string address,string key,long epoch,FitReceipt? receipt,
            Geometry source,FitOutput output,CancellationToken token){
        this.address=address;this.key=key;this.epoch=epoch;this.receipt=receipt==null?null:receipt with {Recent=[]};
        this.source=new(source);this.output=new(output);count=output.Positions.Length;this.token=token;
        history=receipt==null?[]:disk.ReceiptHistory();
        long charge=512L+2L*(key.Length+address.Length);
        if(receipt is {Slot:var slot})charge+=2L*(receipt.Signature.Length+slot.Outfit.Shape.Length+
            slot.Outfit.OrderedDefs.Length+slot.Target.Length+slot.Context.Length);
        foreach(var prior in history)charge+=32L+2L*(prior.Shape.Length+prior.OrderedDefs.Length);
        DescriptorBytes=charge;
        RetainedBytes=charge+512L+24L*(count+(long)source.Positions.Length)+4L*source.Indices.Length+2L*source.Fingerprint.Length;
    }

    internal bool Try(FitStore disk){
        if(token.IsCancellationRequested){End(FitWriteOutcome.Cancelled);return true;}
        if(!output.TryGetTarget(out var fit)&&Installed==null){End(FitWriteOutcome.Retired);return true;}
        Func<FitOutput>? recover=fit!=null?()=>fit:Installed!();
        if(recover==null){End(FitWriteOutcome.Retired);return true;}
        source.TryGetTarget(out var basis);
        var actual=disk.QueuePanel(address,key,epoch,receipt,basis,count,recover,token,fit,history,RetainedBytes);
        if(actual.IsCompletedSuccessfully&&actual.Result==FitWriteOutcome.Busy)return false;
        _=Relay(actual);return true;
    }
    async Task Relay(Task<FitWriteOutcome> actual)=>End(await actual.ConfigureAwait(false));
    internal void End(FitWriteOutcome outcome)=>notice.TrySetResult(outcome);
}
