using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool pass){
    Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
    if(!pass)failures++;
}
void Input(EventType type,KeyCode key=default){
    Event.current=new(){type=type,keyCode=key,button=0,mousePosition=new(65,72)};
    if(type==EventType.Repaint)Time.frameCount++;
    Find.WindowStack.Current.WindowOnGUI();
}
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
SettingsEntryRoute.TryOpen();await page.ConnectPeer();
using var client=page.ReadResultStream();
using var reader=new StreamReader(client);
var writing=page.RunWriter();
async Task<JsonElement> Next(){
    var line=await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
    if(line==null)throw new EndOfStreamException();
    using var doc=JsonDocument.Parse(line);
    return doc.RootElement.Clone();
}
string Kind(JsonElement p)=>p.GetProperty("type").GetString();

try{
    page.DeliverOpening(41);Input(EventType.Repaint);Input(EventType.Repaint);
    page.ReadyCapture(42);Input(EventType.Repaint);Input(EventType.MouseDown);
    while(Kind(await Next())!="mouseDown"){}
    var store=new SettingsResultStore(page);
    var start=Stopwatch.GetTimestamp();
    while(true){
        for(int i=0;i<256;i++)Input(EventType.MouseDrag);
        if(page.OutputStalled){
            int sent=page.Sent;
            await Task.Delay(30);
            if(page.OutputStalled&&page.Sent==sent&&page.RejectedDrag(()=>Input(EventType.MouseDrag)))break;
        }
        if(Stopwatch.GetElapsedTime(start)>TimeSpan.FromSeconds(12))throw new TimeoutException("Guest never stalled");
        await Task.Yield();
    }
    Check("guest read stall leaves a real outstanding write and a full game mailbox",page.OutputStalled);

    // A new edit, its already-applied duplicate, then another edit. The peer keeps
    // sending ordinary framed requests while temporarily leaving results unread.
    await page.RequestApply(1,"开");await page.RequestApply(1,"开");await page.RequestApply(2,"关");
    await page.AwaitAccepted(3);Input(EventType.Repaint);
    Check("both changed revisions save once while their replies cannot yet reach the reader",
          store.Saves==2);
    Input(EventType.MouseUp);
    var outcomes=new List<JsonElement>();
    while(true){
        var p=await Next();
        if(Kind(p)=="settingsResult")outcomes.Add(p);
        if(Kind(p)=="mouseUp")break;
    }
    bool Reply(JsonElement p,int revision,bool changed,string value)=>
        p.GetProperty("revision").GetInt32()==revision&&p.GetProperty("accepted").GetBoolean()==changed
        &&p.GetProperty("applied").GetBoolean()==changed&&p.GetProperty("restart").GetBoolean()==changed
        &&p.GetProperty("state").GetProperty("hands").GetString()==value;
    Check("the peer receives all three Apply outcomes exactly once before the later release",outcomes.Count==3);
    Check("the first edit duplicate and second edit retain their revision status and snapshot order",
        outcomes.Count==3&&Reply(outcomes[0],1,true,"开")&&Reply(outcomes[1],1,false,"开")&&Reply(outcomes[2],2,true,"关"));
    await page.RequestApply(3,"开");await page.AwaitAccepted(1);Input(EventType.Repaint);
    JsonElement last;
    do{last=await Next();}while(Kind(last)!="settingsResult");
    Check("a normal Apply after recovery still saves and reaches the same open guest",
          Reply(last,3,true,"开")&&store.Saves==3&&Find.WindowStack.Current!=null);
}finally{
    Find.WindowStack.Current?.Close();await page.Finish();await writing.WaitAsync(TimeSpan.FromSeconds(5));
}
return failures==0?0:1;

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        sealed partial class ReaderPipe {
            readonly AnonymousPipeServerStream output=new(PipeDirection.Out);
            internal Stream Reader()=>new AnonymousPipeClientStream(PipeDirection.In,output.ClientSafePipeHandle);
            internal Task Pending;
            internal int Sent;
            internal async ValueTask WriteAsync(byte[] data,CancellationToken token){
                var write=output.WriteAsync(data.AsMemory(),token).AsTask();
                Volatile.Write(ref Pending,write);await write.ConfigureAwait(false);
                Interlocked.Increment(ref Sent);
            }
        }
        internal bool OutputStalled=>Volatile.Read(ref pipe.Pending) is {IsCompleted:false}&&lastFault=="Chromium input mailbox full"&&outgoing.Reader.Count>0;
        internal int Sent=>Volatile.Read(ref pipe.Sent);
        internal Task RunWriter()=>WriteInput();
        internal Stream ReadResultStream()=>pipe.Reader();
        internal bool RejectedDrag(Action move){
            Interlocked.Exchange(ref lastFault,null);move();return OutputStalled;
        }
    }
}
