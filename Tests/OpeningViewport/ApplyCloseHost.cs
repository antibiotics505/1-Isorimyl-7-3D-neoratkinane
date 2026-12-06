using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;
namespace RatkinSettingsEntryProof;

partial class DevelopmentHtmlSession {
    int lastReviewRevision;
    readonly Process browser;
    readonly Thread browserSta;
    bool cacheVisible;
    string lastCacheSnapshot,locale="en";
    float nextCachePoll;
    void WriteCloseDiagnostics() => WroteCloseDiagnostics=true;

    public readonly List<string> Stored=new();
    public void ObserveApplies(){
        // The installed setting-row writer is the observation boundary.
        applySettings=json=>{
            using var document=JsonDocument.Parse(json);
            Stored.Add(document.RootElement.GetProperty("hands").GetString());
            return JsonSerializer.Serialize(new {applied=true,restart=false,snapshot=new {hands=Stored.Last()}});
        };
    }
    public async Task RequestApply(int revision,string value){
        byte[] payload=JsonSerializer.SerializeToUtf8Bytes(new {request=new {revision,values=new {hands=value}}});
        byte[] header=new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(header,0x444e4d43);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4),payload.Length);
        await peer.WriteAsync(header);
        await peer.WriteAsync(payload);
    }
    public async Task AwaitAccepted(int count){
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while(incomingSettings.Reader.Count<count)await Task.Delay(1,limit.Token);
    }
    public async Task OrderlyClose(){
        byte[] header=new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(header,0x534f4c43);
        await peer.WriteAsync(header);
        await receiveFrames.WaitAsync(TimeSpan.FromSeconds(5));
    }
    public async Task Finish(){
        peer.Dispose();
        await receiveFrames.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
