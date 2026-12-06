using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
void Paint(){Time.frameCount++;Event.current=new(){type=EventType.Repaint};Find.WindowStack.Current.WindowOnGUI();}
void Escape(bool viaWindowBinding){
    Event.current=new(){type=EventType.KeyDown,keyCode=KeyCode.Escape};
    if(viaWindowBinding)Find.WindowStack.Current.OnCancelKeyPressed();
    else Find.WindowStack.Current.WindowOnGUI();
}
string Kind(JsonElement p)=>p.GetProperty("type").GetString();
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;

foreach(bool viaWindowBinding in new[]{false,true}){
    if(!SettingsEntryRoute.TryOpen())throw new InvalidOperationException("Window failed to open");
    await page.ConnectPeer();
    page.DeliverOpening(41);Paint();Paint();page.ReadyCapture(42);Paint();
    var ready=page.Drain();
    if(!ready.Any(p=>Kind(p)=="openingProgress"&&p.GetProperty("progress").GetProperty("outcome").GetString()=="ready"))
        throw new InvalidOperationException("Page never reached ready before losing its renderer");

    string route=viaWindowBinding?"window cancel binding":"IMGUI key event";
    Escape(viaWindowBinding);
    var sent=page.Drain();
    Check($"connected guest receives one Escape and keeps its window through {route}",
        SettingsEntryRoute.IsOpen&&sent.Count(p=>Kind(p)=="keyDown"&&p.GetProperty("vk").GetInt32()==27)==1);
    Event.current=new(){type=EventType.KeyUp,keyCode=KeyCode.Escape};
    Find.WindowStack.Current.WindowOnGUI();
    Check($"connected guest receives its matching release through {route}",
        page.Drain().Count(p=>Kind(p)=="keyUp"&&p.GetProperty("vk").GetInt32()==27)==1);

    await page.DropPeer();
    Escape(viaWindowBinding);
    Check($"EOF after ready lets Escape dismiss the modal through {route}",
        !SettingsEntryRoute.IsOpen&&page.Disposed&&Event.current.type==EventType.Used&&
        page.Drain().All(p=>Kind(p)!="keyDown"));
    Find.WindowStack.Current?.Close();
    page.DisposeTransport();
}
return failures==0?0:1;
