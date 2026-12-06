using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
void Paint(){
    Time.frameCount++;
    Event.current=new(){type=EventType.Repaint};
    Find.WindowStack.Current.WindowOnGUI();
}
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
async Task Open(){
    if(!SettingsEntryRoute.TryOpen())throw new Exception("Settings failed to open");
    await page.ConnectPeer();
    page.DeliverOpening(41);Paint();Paint();page.ReadyCapture(42);Paint();
    if(!page.Drain().Any(p=>p.GetProperty("type").GetString()=="openingProgress" &&
        p.GetProperty("progress").GetProperty("outcome").GetString()=="ready"))throw new Exception("Page never reached ready");
    page.ObserveApplies();
}
foreach(var route in new[]{"page close","native close","EOF then Escape"}){
    await Open();
    await page.RequestApply(1,"关");await page.RequestApply(2,"开");await page.RequestApply(2,"开");
    await page.AwaitAccepted(3);
    Check(route+" starts with complete requests waiting for the game thread",page.Stored.Count==0);
    if(route=="page close"){
        await page.OrderlyClose();Paint();
    }else if(route=="native close"){
        Find.WindowStack.Current.Close();
    }else{
        await page.DropPeer();
        Event.current=new(){type=EventType.KeyDown,keyCode=KeyCode.Escape};
        Find.WindowStack.Current.OnCancelKeyPressed();
    }
    Check(route+" completes the window teardown",Find.WindowStack.Current==null&&page.WroteCloseDiagnostics);
    Check(route+" commits the two accepted revisions in order exactly once",page.Stored.SequenceEqual(new[]{"关","开"}));
    await page.Finish();
}
await Open();
await page.RequestApply(1,"关");await page.AwaitAccepted(1);Paint();
Find.WindowStack.Current.Close();
Check("an already processed Apply is not repeated at native close",page.Stored.SequenceEqual(new[]{"关"}));
await page.Finish();
await Open();Find.WindowStack.Current.Close();
Check("closing without an Apply leaves the saved settings alone",page.Stored.Count==0);
await page.Finish();
return failures==0?0:1;
