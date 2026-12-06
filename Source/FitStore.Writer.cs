#nullable enable
namespace RatkinFacePlaybackTest.ClothingCache;

internal enum FitWriteAdmission { Accepted, Joined, Busy }
internal enum FitWriteOutcome { Saved, Cancelled, Unavailable, Busy, Locked, Retired }
internal readonly record struct FitWriterSnapshot(int PendingCount,long PendingBytes,int PeakCount,long PeakBytes,
    long Accepted,long Joined,long Rejected,long Saved,long Failed,long Cancelled,long Retries,long OversizeAccepted,long Locked,long MissingEpochWrites);

internal sealed class FitWriteQueue {
    readonly record struct Identity(string Address,string Key,long Epoch,int Format);
    sealed class Job(Identity id,long bytes,Func<CancellationToken,bool> persist,CancellationToken token,
            CancellationTokenSource generation,FitOutput? output) {
        internal readonly Identity Id=id;
        internal readonly long Bytes=bytes;
        internal readonly Func<CancellationToken,bool> Persist=persist;
        internal readonly CancellationToken Token=token;
        internal readonly CancellationTokenSource Generation=generation;
        internal readonly FitOutput? Output=output;
        internal readonly TaskCompletionSource<FitWriteOutcome> Completion=
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    readonly object gate=new();
    readonly Dictionary<string,Job> latest=new(StringComparer.Ordinal);
    readonly Queue<Job> jobs=new();
    readonly int countBudget;
    readonly long byteBudget;
    CancellationTokenSource generation=new();
    TaskCompletionSource<bool>? idle;
    int count,peakCount;
    long bytes,peakBytes,accepted,joined,rejected,saved,failed,cancelled,retries,oversizeAccepted,locked;
    readonly long busyWindowMs;
    long retryAfter,missingEpochWrites;
    internal Task<FitWriteOutcome> MissingEpoch(){
        Interlocked.Increment(ref missingEpochWrites);
        return Task.FromResult(FitWriteOutcome.Unavailable);
    }

    internal FitWriteQueue(int countBudget=24,long byteBudget=32L*1024*1024,long busyWindowMs=10000){
        if(countBudget<=0||byteBudget<=0||busyWindowMs<=0)throw new ArgumentOutOfRangeException();
        this.countBudget=countBudget;this.byteBudget=byteBudget;this.busyWindowMs=busyWindowMs;
    }
    // Includes the executing job. No file, native call, codec or user callback runs inside gate.
    internal FitWriteAdmission TryEnqueue(string address,string key,long epoch,long retainedBytes,
            Func<CancellationToken,bool> persist,out Task<FitWriteOutcome> completion,
            CancellationToken token=default,FitOutput? panel=null,int format=0){
        if(retainedBytes<0)throw new ArgumentOutOfRangeException(nameof(retainedBytes));
        var id=new Identity(address,key,epoch,format);
        bool launch=false;
        lock(gate){
            if(latest.TryGetValue(address,out var prior)&&prior.Id==id&&!prior.Token.IsCancellationRequested){
                joined++;completion=prior.Completion.Task;
                return FitWriteAdmission.Joined;
            }
            if(count==countBudget||retainedBytes>byteBudget-bytes)PruneCancelled();
            if(count!=0&&(count==countBudget||retainedBytes>byteBudget-bytes)){
                rejected++;completion=Task.FromResult(FitWriteOutcome.Busy);
                return FitWriteAdmission.Busy;
            }
            // A single already-rendered fit can exceed the queue's normal buffer. It runs
            // alone, and no second payload can join the backlog until that one is released.
            if(retainedBytes>byteBudget)oversizeAccepted++;
            var job=new Job(id,retainedBytes,persist,token,generation,panel);
            jobs.Enqueue(job);latest[address]=job;count++;bytes+=retainedBytes;accepted++;
            peakCount=Math.Max(peakCount,count);peakBytes=Math.Max(peakBytes,bytes);
            completion=job.Completion.Task;
            if(idle==null){idle=new(TaskCreationOptions.RunContinuationsAsynchronously);launch=true;}
        }
        if(launch)_=Task.Run(Drain);
        return FitWriteAdmission.Accepted;
    }
    // Called under gate on admission pressure. A cancelled menu job need not wait
    // for a different, busy writer to return before its reservation is released.
    void PruneCancelled(){
        for(int i=jobs.Count;i>0;i--){
            var job=jobs.Dequeue();
            if(!job.Token.IsCancellationRequested){jobs.Enqueue(job);continue;}
            if(latest.TryGetValue(job.Id.Address,out var entry)&&ReferenceEquals(entry,job))
                latest.Remove(job.Id.Address);
            count--;bytes-=job.Bytes;cancelled++;
            job.Completion.TrySetResult(FitWriteOutcome.Cancelled);
        }
    }
    internal bool TryPendingPanel(string address,string key,long epoch,out FitOutput? output,
            out Task<FitWriteOutcome>? completion,out bool differentKey,int format=5){
        lock(gate){
            differentKey=false;
            if(latest.TryGetValue(address,out var job)&&job.Id.Epoch==epoch&&!job.Token.IsCancellationRequested){
                differentKey=job.Id.Key!=key||job.Id.Format!=format;
                if(!differentKey&&job.Output!=null){
                    output=job.Output;completion=job.Completion.Task;return true;
                }
            }
        }
        output=null;completion=null;return false;
    }
    internal bool CanAdmit(long retainedBytes){
        lock(gate)return count==0||count<countBudget&&retainedBytes<=byteBudget-bytes;
    }
    internal Task WhenIdle(){lock(gate)return idle?.Task??Task.CompletedTask;}
    internal FitWriterSnapshot Snapshot(){
        lock(gate)return new(count,bytes,peakCount,peakBytes,accepted,joined,rejected,saved,failed,cancelled,Interlocked.Read(ref retries),oversizeAccepted,locked,Interlocked.Read(ref missingEpochWrites));
    }
    internal void CancelPending(){
        CancellationTokenSource previous;
        lock(gate){
            previous=generation;generation=new();latest.Clear();retryAfter=0;
            while(jobs.TryDequeue(out var job)){
                count--;bytes-=job.Bytes;cancelled++;
                job.Completion.TrySetResult(FitWriteOutcome.Cancelled);
            }
        }
        // Tokens are used by the commit publication barrier. Do not hold gate while cancelling.
        previous.Cancel();
    }
    async Task Drain(){
        while(true){
            Job job;
            lock(gate){
                if(!jobs.TryDequeue(out job!)){
                    idle!.TrySetResult(true);idle=null;return;
                }
            }
            FitWriteOutcome outcome;
            using(var scope=CancellationTokenSource.CreateLinkedTokenSource(job.Generation.Token,job.Token)){
                try{
                    // A busy SQLite writer can clear without any new outfit event. Retry
                    // only on its distinct lock/busy status; permanent failures finish visibly.
                    int delay=25;
                    long started=Environment.TickCount64;
                    for(;;){
                        scope.Token.ThrowIfCancellationRequested();
                        if(Environment.TickCount64<Interlocked.Read(ref retryAfter)){outcome=FitWriteOutcome.Locked;break;}
                        try{
                            outcome=job.Persist(scope.Token)?FitWriteOutcome.Saved:FitWriteOutcome.Unavailable;
                            break;
                        }catch(SharedFigureRuntime.Contracts.FitCacheBusyException){
                            scope.Token.ThrowIfCancellationRequested();
                            Interlocked.Increment(ref retries);
                            if(Environment.TickCount64-started>=busyWindowMs){
                                Interlocked.Exchange(ref retryAfter,Environment.TickCount64+1000);
                                outcome=FitWriteOutcome.Locked;break;
                            }
                            await Task.Delay(delay,scope.Token).ConfigureAwait(false);
                            delay=Math.Min(1000,delay*2);
                        }
                    }
                }catch(OperationCanceledException){outcome=FitWriteOutcome.Cancelled;}
                catch(Exception){outcome=FitWriteOutcome.Unavailable;}
            }
            lock(gate){
                count--;bytes-=job.Bytes;
                if(latest.TryGetValue(job.Id.Address,out var entry)&&ReferenceEquals(entry,job))
                    latest.Remove(job.Id.Address);
                if(outcome==FitWriteOutcome.Saved)saved++;
                else if(outcome==FitWriteOutcome.Cancelled)cancelled++;
                else {failed++;if(outcome==FitWriteOutcome.Locked)locked++;}
                job.Completion.TrySetResult(outcome);
            }
        }
    }
}

public sealed partial class FitStore {
    internal FitWriteQueue Writer {get;}=new();
    internal static string WriteAddress(FitSlot? slot,string key)=>slot==null?"k"+key:"s"+slot.Id;

    internal Task<FitWriteOutcome> QueuePanel(string address,string key,long epoch,FitReceipt? receipt,Geometry? source,
            int count,Func<FitOutput> recover,CancellationToken token,FitOutput? pending,OutfitKey[] history,long retained){
        Writer.TryEnqueue(address,key,epoch,retained,
            ct=>Write(key,recover(),count,epoch,ct,receipt,source,deferred:true,history:history),out var completion,token,pending,format:Panel);
        return completion;
    }
}
