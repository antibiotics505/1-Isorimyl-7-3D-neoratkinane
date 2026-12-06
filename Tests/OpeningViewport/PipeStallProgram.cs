// Hold only the guest reader. The selected production WriteInput task keeps running.
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;
}
void Input(EventType type,KeyCode key=default,Vector2? pointer=null){
    Event.current=new(){type=type,keyCode=key,mousePosition=pointer??new(65,72)};
    if(type==EventType.Repaint)Time.frameCount++;
    Find.WindowStack.Current.WindowOnGUI();
}
DevelopmentHtmlSession page=null;
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
SettingsEntryRoute.TryOpen();
using var peer=await page.OpenTransport();
using var reader=new StreamReader(peer,Encoding.UTF8);
async Task<JsonElement> Next(){
    var line=await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
    if(line==null)throw new IOException("Unexpected EOF");
    using var doc=JsonDocument.Parse(line);return doc.RootElement.Clone();
}
string Kind(JsonElement p)=>p.GetProperty("type").GetString();
try{
    page.DeliverOpening(41);Input(EventType.Repaint);Input(EventType.Repaint);page.ReadyCapture(42);Input(EventType.Repaint);
    bool hover=args.Contains("hover"),ready=false;
    if(hover){
        var a=new Vector2(92,83);
        var b=new Vector2(120,117);
        Input(EventType.Repaint,pointer:a);
        Input(EventType.MouseDown,pointer:a);
        Input(EventType.MouseDrag,pointer:b);
        Input(EventType.MouseUp,pointer:b);
        Input(EventType.Repaint,pointer:a);
        Input(EventType.Repaint,pointer:a);
        Input(EventType.KeyDown,KeyCode.B);
        bool dragSeen=false,upSeen=false;
        var afterUp=new List<(float,float)>();
        while(true){
            var p=await Next();
            string kind=Kind(p);
            if(kind=="keyDown")break;
            if(kind=="openingProgress"&&p.GetProperty("progress").GetProperty("outcome").GetString()=="ready")ready=true;
            if(kind=="mouseMove"){
                var q=(p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle());
                if(upSeen)afterUp.Add(q);else if(q==page.GuestPoint(b))dragSeen=true;
            }
            if(kind=="mouseUp")upSeen=true;
        }
        Input(EventType.KeyUp,KeyCode.B);
        Check("uncongested guest receives the original drag and release",ready&&dragSeen&&upSeen);
        Console.WriteLine($"normal drag return: {string.Join(", ",afterUp)}; expected {page.GuestPoint(a)}");
        Check("returning to the pre-drag hover before repaint moves the peer back once",
              afterUp.SequenceEqual(new[]{page.GuestPoint(a)}));
    }
    Input(EventType.KeyDown,KeyCode.A);Input(EventType.MouseDown);
    bool hasKey=false;
    while(true){
        var p=await Next();
        if(Kind(p)=="openingProgress"&&p.GetProperty("progress").GetProperty("outcome").GetString()=="ready")ready=true;
        if(Kind(p)=="keyDown")hasKey=p.GetProperty("vk").GetInt32()==65;
        if(Kind(p)=="mouseDown")break;
    }
    Check("the real pipe peer received ready and both initiating presses",ready&&hasKey);
    // Stop reading; allow the OS buffer to fill. Probe the real outstanding write
    // and a saturated game mailbox instead of assuming any particular buffer size.
    long start=Stopwatch.GetTimestamp();
    while(true){
        for(int i=0;i<64;i++)Input(EventType.MouseDrag);
        if(page.GameMailboxFull&&page.WriteInFlight){
            int before=page.CompletedWrites;
            await Task.Delay(35);
            if(page.WriteInFlight&&page.CompletedWrites==before&&page.RefusesMove(()=>Input(EventType.MouseDrag)))break;
        }
        if(Stopwatch.GetElapsedTime(start)>TimeSpan.FromSeconds(10))throw new TimeoutException("No stalled OS write");
        await Task.Yield();
    }
    Check("an outstanding OS write and a full game mailbox coincide",true);
    Input(EventType.KeyUp,KeyCode.A);Input(EventType.MouseUp);
    var skipped=new Vector2(140,75);
    var parked=new Vector2(183,91);
    if(hover){
        Input(EventType.Repaint,pointer:skipped);
        Check("the final parked hover is refused while the reader is stalled",
            page.RefusesMove(()=>Input(EventType.Repaint,pointer:parked)));
    }
    var hoverPackets=new List<(float x,float y)>();
    int keys=0,buttons=0;var releases=new List<string>();
    async Task ReadUntilNextPress(){
        while(true){
            var p=await Next();
            if(Kind(p)=="keyDown"&&p.GetProperty("vk").GetInt32()==66)break;
            if(Kind(p)=="keyUp"&&p.GetProperty("vk").GetInt32()==65){keys++;releases.Add("keyUp");}
            if(Kind(p)=="mouseUp"){buttons++;releases.Add("mouseUp");}
            if(hover&&buttons>0&&Kind(p)=="mouseMove")
                hoverPackets.Add((p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle()));
        }
    }
    // The next physical keydown is a same-pipe ordering marker. A missing release
    // before it is observable even on a baseline that would otherwise wait forever.
    var drained=ReadUntilNextPress();
    using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));
    while(page.QueuedPackets!=0)await Task.Delay(1,deadline.Token);
    if(hover){
        Input(EventType.Repaint,pointer:parked);
        Input(EventType.Repaint,pointer:parked);
    }
    Input(EventType.KeyDown,KeyCode.B);
    await drained;
    Check("the pipe receives the owed key release exactly once before the next press",keys==1);
    Check("the pipe receives the owed button release exactly once before the next press",buttons==1);
    Check("the client reads the two releases in their physical order",releases.SequenceEqual(new[]{"keyUp","mouseUp"}));
    if(hover){
        var local=page.GuestPoint(parked);
        Console.WriteLine($"hover packets read after release: {string.Join(", ",hoverPackets)}; expected {local}");
        Check("the stationary cursor reaches the same peer once at the final point after recovery",
            hoverPackets.SequenceEqual(new[]{local}));
        Input(EventType.Repaint,pointer:new Vector2(-100,-100));
        Input(EventType.Repaint,pointer:new Vector2(-150,-150));
        Input(EventType.KeyDown,KeyCode.B);
        var leaves=new List<(float,float)>();
        while(true){
            var p=await Next();
            if(Kind(p)=="keyDown")break;
            if(Kind(p)=="mouseMove")leaves.Add((p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle()));
        }
        Check("a later physical exit sends exactly one normal leave",
            leaves.SequenceEqual(new[]{(-12f,-12f)}));
        // A temporary shrink cancels the hit. Observe the local coordinates of
        // the last displayed surface after the window finishes repositioning.
        var a=new Vector2(450,330);
        Input(EventType.MouseDown,pointer:a);
        UI.screenWidth=700;UI.screenHeight=500;
        Input(EventType.MouseUp,pointer:a);
        UI.screenWidth=1200;UI.screenHeight=900;
        Time.realtimeSinceStartupAsDouble=2;
        Input(EventType.Repaint,pointer:a);
        Time.realtimeSinceStartupAsDouble=2.25;
        Input(EventType.Repaint,pointer:a);
        Input(EventType.Repaint,pointer:a);
        Input(EventType.KeyDown,KeyCode.B);
        var resumed=new List<(float,float)>();int cancelled=0;
        while(true){
            var p=await Next();string kind=Kind(p);
            if(kind=="keyDown")break;
            if(kind=="mouseUp"&&p.GetProperty("x").GetSingle()==-12&&p.GetProperty("y").GetSingle()==-12
                &&p.GetProperty("directory").GetInt32()==0)cancelled++;
            if(cancelled>0&&kind=="mouseMove")resumed.Add((p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle()));
        }
        Input(EventType.KeyUp,KeyCode.B);
        Console.WriteLine($"after viewport resume: {string.Join(", ",resumed)}; final guest point {page.GuestPoint(a)}");
        Check("a viewport-cancelled release uses the outside position once",
              cancelled==1);
        Check("restoring the viewport republishes the stationary inside hover once",
              resumed.Count>0&&resumed[^1]==page.GuestPoint(a)&&resumed.Count(q=>q==page.GuestPoint(a))==1);
    }
}finally{await page.StopTransport();}
return failures==0?0:1;

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        sealed class ObservedPipe : IDisposable {
            internal readonly PipeStream Server;
            internal int Completed;
            internal Task Pending;
            internal ObservedPipe(PipeStream server){Server=server;}
            internal bool IsConnected=>Server.IsConnected;
            internal void Write(byte[] value)=>Server.Write(value);
            internal async ValueTask WriteAsync(byte[] value,CancellationToken token){
                var write=Server.WriteAsync(value.AsMemory(),token).AsTask();
                Volatile.Write(ref Pending,write);
                await write.ConfigureAwait(false);
                Interlocked.Increment(ref Completed);
            }
            public void Dispose()=>Server.Dispose();
        }
        readonly Task receiveFrames=new TaskCompletionSource().Task;
        readonly TaskCompletionSource connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly CancellationTokenSource shuttingDown=new();
        ObservedPipe pipe;
        Task writer;
        internal (float,float) GuestPoint(Vector2 point)=>(point.x-paintedRect.x,point.y-paintedRect.y);
        internal int QueuedPackets=>outgoing.Reader.Count;
        internal bool GameMailboxFull=>lastFault=="Chromium input mailbox full"&&QueuedPackets>0;
        // Observe whether this particular ordinary move was refused at the stalled pipe.
        internal bool RefusesMove(Action move){
            Interlocked.Exchange(ref lastFault,null);move();return GameMailboxFull;
        }
        internal bool WriteInFlight=>Volatile.Read(ref pipe.Pending) is {IsCompleted:false};
        internal int CompletedWrites=>Volatile.Read(ref pipe.Completed);
        internal async Task<PipeStream> OpenTransport(){
            PipeStream peer;
            if(OperatingSystem.IsWindows()){
                string name="ratkin-ix10-"+Guid.NewGuid().ToString("N");
                var server=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,4096,4096);
                var client=new NamedPipeClientStream(".",name,PipeDirection.In,PipeOptions.Asynchronous);
                var listening=server.WaitForConnectionAsync();
                await client.ConnectAsync(5000);await listening;
                pipe=new(server);peer=client;
            }else{
                var server=new AnonymousPipeServerStream(PipeDirection.Out);
                peer=new AnonymousPipeClientStream(PipeDirection.In,server.ClientSafePipeHandle);
                pipe=new(server);
            }
            connected.SetResult();writer=WriteInput();return peer;
        }
        internal async Task StopTransport(){
            outgoing.Writer.TryComplete();shuttingDown.Cancel();
            try{await writer.WaitAsync(TimeSpan.FromSeconds(5));}
            finally{pipe.Dispose();shuttingDown.Dispose();}
        }
    }
}
