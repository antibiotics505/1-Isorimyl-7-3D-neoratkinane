using System.Reflection;
using System.Text.Json;
using RatkinSettingsEntryProof;
using SettingsPresentation;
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

// Supply row storage and its save callback; use the real V107 schema, draft and serializer.
var schema=typeof(V107SettingsData).GetField("Bindings",BindingFlags.Static|BindingFlags.NonPublic);
var bindings=((string Key,string Id,string[] Choices)[])schema.GetValue(null);
var cells=bindings.ToDictionary(b=>b.Id,b=>0f);
var rows=bindings.Select(b=>new SettingRow(b.Id,b.Key,b.Choices==null?ControlKind.Step:ControlKind.Choice,
    ()=>cells[b.Id],v=>cells[b.Id]=v,Restart:b.Key=="hands")).ToArray();
bool failNext=false;
int saves=0;
void Save(){
    if(failNext){failNext=false;throw new IOException("Fixture save interrupted");}
    saves++;
}
SettingChapter[] chapters={new("Fixture rows",rows)};
var data=new V107SettingsData(()=>(chapters,Save),()=>{},()=>false);
page.BindResultObserver(data.Snapshot,data.Apply);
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
    first.Select((p,i)=>Is(p,i+1,true,true,true,Choice(i+1))).All(x=>x)&&saves==4);
Paint();var rest=Replies();
Check("the next pump returns both remaining applied snapshots",rest.Count==2&&
    rest.Select((p,i)=>Is(p,i+5,true,true,true,Choice(i+5))).All(x=>x)&&saves==6);
await page.RequestApply(5,"开");await page.AwaitAccepted(1);Paint();
Check("an older revision reports current live state and never writes again",Is(Replies().Single(),5,false,false,false,"关")&&saves==6);
failNext=true;await page.RequestApply(7,"开");await page.AwaitAccepted(1);Paint();
Check("save failure rolls the row back and returns a rejected snapshot",Is(Replies().Single(),7,false,false,false,"关")&&saves==6);
await page.RequestApply(7,"开");await page.AwaitAccepted(1);Paint();
Check("retry after a failed save commits the same revision once",Is(Replies().Single(),7,true,true,true,"开")&&saves==7);
await page.RequestApply(8,"开");await page.AwaitAccepted(1);Paint();
Check("a new revision with unchanged values acknowledges without a restart or write",Is(Replies().Single(),8,true,false,false,"开")&&saves==7);
Find.WindowStack.Current.Close();await page.Finish();
return failures==0?0:1;

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        internal void BindResultObserver(Func<string> read,Func<string,string> apply){
            readSettings=read;applySettings=apply;
        }
    }
}
