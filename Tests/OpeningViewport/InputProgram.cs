using System.Text.Json;
using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
void Host(int w,int h){UI.screenWidth=w;UI.screenHeight=h;Prefs.UIScale=1;}
void Paint(double at){Event.current.type=EventType.Repaint;Time.realtimeSinceStartupAsDouble=at;Find.WindowStack.Current.WindowOnGUI();}
void Input(EventType type,KeyCode key=default){
    Event.current=new(){type=type,keyCode=key,mousePosition=new(60,70)};
    Find.WindowStack.Current.WindowOnGUI();
}
string Kind(JsonElement packet)=>packet.GetProperty("type").GetString();
bool CancelledUp(JsonElement p)=>Kind(p)=="mouseUp"&&p.GetProperty("x").GetSingle()<0&&p.GetProperty("y").GetSingle()<0&&p.GetProperty("directory").GetInt32()==0;
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>page=new());
void Open(){
    Find.WindowStack.Current?.Close();Host(1200,900);SettingsEntryRoute.TryOpen();
    page.DeliverOpening(41);Paint(1);page.Drain();
}
Open();
Input(EventType.MouseDown);Input(EventType.MouseUp);
var normal=page.Drain();
Check("normal current hit delivers an inside release with the displayed directory",normal.Select(Kind).SequenceEqual(new[]{"mouseDown","mouseUp"})&&normal[1].GetProperty("x").GetSingle()==60&&normal[1].GetProperty("directory").GetInt32()==17);
foreach(bool delayed in new[]{false,true}){
    Open();Input(EventType.MouseDown);
    var down=page.Drain();
    Check($"guest owns the initiating button for delayed={delayed}",down.Count==1&&Kind(down[0])=="mouseDown");
    Host(700,500);Paint(2);Input(EventType.MouseDrag);
    if(delayed){Host(1200,900);Paint(2.03);}
    Input(EventType.MouseUp);
    if(!delayed){Host(1200,900);Paint(2.03);}
    Paint(2.22);Input(EventType.MouseUp);
    var packets=page.Drain();
    Check($"short shrink sends one outside release without a stale hit for delayed={delayed}",
        packets.Count(CancelledUp)==1&&packets.All(p=>Kind(p)=="mouseMove"||CancelledUp(p)));
}
Open();Input(EventType.MouseDown);page.Drain();Host(700,500);Paint(3);Paint(3.2);
Input(EventType.MouseUp);var resized=page.Drain();
Check("an issued resize preserves ownership until physical mouse up",resized.Count(p=>Kind(p)=="resize")==1&&resized.Count(CancelledUp)==1);
Open();Host(700,500);Input(EventType.MouseDown);Input(EventType.MouseUp);
Check("frozen area without guest capture emits no release or new hit",page.Drain().Count==0);
Open();
Input(EventType.KeyDown,KeyCode.A);var keyDown=page.Drain();
Host(700,500);Input(EventType.KeyDown,KeyCode.B);Input(EventType.KeyUp,KeyCode.B);Input(EventType.KeyUp,KeyCode.A);Input(EventType.KeyUp,KeyCode.A);
Host(1200,900);Paint(4);Paint(4.2);
var keys=page.Drain().Where(p=>Kind(p)=="keyDown"||Kind(p)=="keyUp").ToList();
Check("a held guest key is released once during the freeze without sending the blocked key",
    keyDown.Count==1&&Kind(keyDown[0])=="keyDown"&&keys.Count==1&&Kind(keys[0])=="keyUp"&&keys[0].GetProperty("vk").GetInt32()==65);
Open();Input(EventType.KeyDown,KeyCode.A);page.Drain();Host(700,500);Paint(5);Host(1200,900);Paint(5.02);
Input(EventType.KeyUp,KeyCode.A);
Check("a real key release during restored-size settling reaches the guest",page.Drain().Any(p=>Kind(p)=="keyUp"&&p.GetProperty("vk").GetInt32()==65));
Open();Input(EventType.MouseDown);page.Drain();Host(700,500);Paint(6);Host(1200,900);Paint(6.02);Paint(6.2);
bool noEarlyRelease=page.Drain().All(p=>Kind(p)!="mouseUp");
Input(EventType.MouseDrag);Input(EventType.MouseUp);Input(EventType.MouseUp);var held=page.Drain();
Check("capture held through recovery ends only on physical release outside the obsolete hit",
    noEarlyRelease&&held.Count==1&&CancelledUp(held[0]));
Input(EventType.MouseDown);Input(EventType.MouseUp);
var recovered=page.Drain();
Check("a new post-recovery press still activates a current hit",recovered.Select(Kind).SequenceEqual(new[]{"mouseDown","mouseUp"})&&!CancelledUp(recovered[1]));
Open();Input(EventType.KeyDown,KeyCode.A);Input(EventType.KeyDown,KeyCode.A);Input(EventType.KeyUp,KeyCode.A);
Check("normal key repeat keeps both downs and its one physical release",page.Drain().Select(Kind).SequenceEqual(new[]{"keyDown","keyDown","keyUp"}));
return failures==0?0:1;
