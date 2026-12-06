using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;
int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
void Paint(){Time.frameCount++;Event.current.type=EventType.Repaint;Find.WindowStack.Current.WindowOnGUI();}
string Outcome(JsonElement p)=>p.GetProperty("progress").GetProperty("outcome").GetString();
string Kind(JsonElement p)=>p.GetProperty("type").GetString();
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
void Open(){
    Find.WindowStack.Current?.Close();UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
    GUIUtility.Skew=false;GUI.Draws.Clear();SettingsEntryRoute.TryOpen();
    page.DeliverOpening(41);Paint();
    if(page.Drain().Any(p=>Kind(p)=="openingActivate"))throw new InvalidOperationException("activated before first paint");
    Paint();var start=page.Drain();
    if(!start.Any(p=>Kind(p)=="openingProgress"&&Outcome(p)=="loading")||!start.Any(p=>Kind(p)=="openingActivate"))
        throw new InvalidOperationException("parked settings did not activate from the next frame");
}
int Ready()=>page.Drain().Count(p=>Kind(p)=="openingProgress"&&Outcome(p)=="ready");
Open();page.ReadyCapture(42);Paint();
Check("an exact ready capture completes the activated page",GUI.Draws.Last().Token==42&&Ready()==1);
Open();page.ReadyCapture(42);GUIUtility.Skew=true;Paint();Paint();
Check("an undrawn ready capture cannot finish opening",GUI.Draws.All(draw=>draw.Token!=42)&&Ready()==0);
GUIUtility.Skew=false;Paint();
Check("first exact draw of a waiting readiness frame completes opening without recapture",GUI.Draws.Last().Token==42&&Ready()==1);
Paint();Check("repainting a completed page sends no second readiness transition",Ready()==0);
Open();page.ReadyCapture(42);GUIUtility.Skew=true;Paint();
page.DeliverOpening(43);GUIUtility.Skew=false;Paint();Paint();
Check("a newer visible frame cannot borrow an undrawn predecessor's readiness",GUI.Draws.Last().Token==43&&Ready()==0);
page.ReadyCapture(44);Paint();
Check("a later matching receipt completes after its predecessor was superseded",GUI.Draws.Last().Token==44&&Ready()==1);
return failures==0?0:1;
