// The production reader and sender share a real local pipe. The client sends no
// Close command when it goes away. The normal EOF must reach the reader.
using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Threading.Channels;
using SettingsPresentation;

namespace RatkinSettingsEntryProof;

partial class DevelopmentHtmlSession {
    readonly CancellationTokenSource shuttingDown=new();
    readonly TaskCompletionSource connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Channel<byte[]> incomingSettings=Channel.CreateBounded<byte[]>(8);
    readonly ConcurrentQueue<(uint,int,long)> rxTrace=new();
    readonly ConcurrentQueue<(int,int,long,bool,long)> photoTrace=new();
    readonly (long,long)[] qaReceive;
    WebPhotoAperture latestPhoto;
    int photoControlIntent;
    internal sealed partial class SurfaceEpoch {
        internal void End()=>Frames.End(Owner);
        internal void RememberDirectoryFrame(uint seq,int token){} // No directory frames in these inputs.
    }

    // Anonymous pipes exercise the same PipeStream.ReadExactlyAsync EOF boundary
    // without requiring an OS socket or a Windows WGC renderer.
    sealed partial class ReaderPipe() : IDisposable {
        readonly AnonymousPipeServerStream stream=new(PipeDirection.In);
        internal AnonymousPipeClientStream Writer()=>new(PipeDirection.Out,stream.ClientSafePipeHandle);
        internal bool IsConnected=>stream.IsConnected;
        internal Task WaitForConnectionAsync(CancellationToken token)=>Task.CompletedTask;
        internal ValueTask ReadExactlyAsync(byte[] buffer,CancellationToken token)=>stream.ReadExactlyAsync(buffer,token);
        internal void Write(byte[] value)=>throw new InvalidOperationException("Owned Chromium sends to its mailbox");
        public void Dispose(){
            stream.Dispose();
#if RESULT_STALL
            output.Dispose();
#endif
        }
    }
    ReaderPipe pipe;
    AnonymousPipeClientStream peer;
    Task receiveFrames;

    internal async Task ConnectPeer(){
        pipe=new();
        peer=pipe.Writer();
        receiveFrames=ReadFrames();
        await connected.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    internal async Task DropPeer(){
        peer.Dispose();
        await receiveFrames.WaitAsync(TimeSpan.FromSeconds(5));
        if(lastFault==null||!lastFault.Contains(nameof(EndOfStreamException)))
            throw new InvalidOperationException("Expected production ReadFrames to observe pipe EOF: "+lastFault);
    }

    internal void DisposeTransport(){
        pipe.Dispose();
        shuttingDown.Dispose();
    }
}
