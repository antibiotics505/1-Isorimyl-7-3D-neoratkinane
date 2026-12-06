using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
void Paint(){
    Time.frameCount++;Event.current=new(){type=EventType.Repaint};
    Find.WindowStack.Current.WindowOnGUI();
}
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
SettingsEntryRoute.TryOpen();await page.ConnectPeer();
page.DeliverOpening(41);Paint();Paint();page.ReadyCapture(42);Paint();page.Drain();

var store=new SettingsResultStore(page);
List<JsonElement> Replies()=>page.Drain().Where(p=>p.GetProperty("type").GetString()=="settingsResult").ToList();
bool Is(JsonElement p,int revision,bool accepted,bool applied,bool restart,string hands)=>
    p.GetProperty("revision").GetInt32()==revision&&p.GetProperty("accepted").GetBoolean()==accepted&&
    p.GetProperty("applied").GetBoolean()==applied&&p.GetProperty("restart").GetBoolean()==restart&&
    p.GetProperty("state").GetProperty("hands").GetString()==hands;
string Choice(int r)=>r%2==1?"开":"关";
for(int i=1;i<=6;i++)await page.RequestApply(i,Choice(i));
await page.AwaitAccepted(6);Paint();
var first=Replies();
Check("one open-page pump consumes four revisions in order",first.Count==4&&
    first.Select((p,i)=>Is(p,i+1,true,true,true,Choice(i+1))).All(x=>x)&&store.Saves==4);
Paint();var rest=Replies();
Check("the next pump returns both remaining applied snapshots",rest.Count==2&&
    rest.Select((p,i)=>Is(p,i+5,true,true,true,Choice(i+5))).All(x=>x)&&store.Saves==6);
await page.RequestApply(5,"开");await page.AwaitAccepted(1);Paint();
Check("an older revision reports current live state and never writes again",Is(Replies().Single(),5,false,false,false,"关")&&store.Saves==6);
store.FailNext=true;await page.RequestApply(7,"开");await page.AwaitAccepted(1);Paint();
Check("save failure rolls the row back and returns a rejected snapshot",Is(Replies().Single(),7,false,false,false,"关")&&store.Saves==6);
await page.RequestApply(7,"开");await page.AwaitAccepted(1);Paint();
Check("retry after a failed save commits the same revision once",Is(Replies().Single(),7,true,true,true,"开")&&store.Saves==7);
await page.RequestApply(8,"开");await page.AwaitAccepted(1);Paint();
Check("a new revision with unchanged values acknowledges without a restart or write",Is(Replies().Single(),8,true,false,false,"开")&&store.Saves==7);
Find.WindowStack.Current.Close();await page.Finish();
return failures==0?0:1;
