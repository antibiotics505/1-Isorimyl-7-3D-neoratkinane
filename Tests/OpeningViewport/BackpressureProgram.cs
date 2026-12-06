using RatkinSettingsEntryProof;
using System.Text.Json;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
void Input(EventType type,KeyCode key=default){
    Event.current=new(){type=type,keyCode=key,mousePosition=new(65,72),delta=new(0,1)};
    if(type==EventType.Repaint)Time.frameCount++;
    Find.WindowStack.Current.WindowOnGUI();
}
string Kind(JsonElement p)=>p.GetProperty("type").GetString();
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>{page=new();page.Claim();return page;});
UI.screenWidth=1200;UI.screenHeight=900;Prefs.UIScale=1;
SettingsEntryRoute.TryOpen();page.DeliverOpening(41);
Input(EventType.Repaint);Input(EventType.Repaint);page.ReadyCapture(42);Input(EventType.Repaint);
Check("settings are interactive before the press",page.Drain().Any(p=>Kind(p)=="openingProgress"&&p.GetProperty("progress").GetProperty("outcome").GetString()=="ready"));
Input(EventType.KeyDown,KeyCode.A);Input(EventType.MouseDown);
Check("the guest receives both initial presses",page.Drain().Select(Kind).SequenceEqual(new[]{"keyDown","mouseDown"}));
// Hold the reader at a fixed viewport while normal game-window events arrive.
int FillWithDrags(){
    int before;
    do{before=page.MailboxDepth;Input(EventType.MouseDrag);}while(page.MailboxDepth>before);
    return before;
}
int queued=FillWithDrags();
Input(EventType.KeyUp,KeyCode.A);Input(EventType.MouseUp);
Input(EventType.MouseUp);Input(EventType.KeyUp,KeyCode.A);
Input(EventType.KeyDown,KeyCode.B);Input(EventType.KeyUp,KeyCode.B);
var flushed=page.Drain();
Check("the pointer backlog is delivered ahead of the physical releases",
    queued>0&&flushed.Take(queued).Count(p=>Kind(p)=="mouseMove")==queued);
var tail=flushed.Skip(queued).ToList();
Check("an accepted key receives its release once when the reader resumes",
    tail.Count(p=>Kind(p)=="keyUp"&&p.GetProperty("vk").GetInt32()==65)==1);
Check("an accepted pointer receives its original inside release once when the reader resumes",
    tail.Count(p=>Kind(p)=="mouseUp"&&p.GetProperty("x").GetSingle()==65)==1);
Check("delayed releases keep their physical order",tail.Select(Kind).SequenceEqual(new[]{"keyUp","mouseUp"}));
Check("a press rejected during congestion produces no phantom key release",
    !flushed.Any(p=>p.TryGetProperty("vk",out var vk)&&vk.GetInt32()==66));
Input(EventType.MouseDown);Input(EventType.MouseUp);Input(EventType.KeyDown,KeyCode.A);Input(EventType.KeyUp,KeyCode.A);
Check("a fresh gesture after draining is delivered in order",
    page.Drain().Select(Kind).SequenceEqual(new[]{"mouseDown","mouseUp","keyDown","keyUp"}));
Input(EventType.MouseDown);page.Drain();FillWithDrags();
UI.screenWidth=700;UI.screenHeight=500;
Input(EventType.MouseUp);Input(EventType.MouseUp);
var frozen=page.Drain().Where(p=>Kind(p)=="mouseUp").ToList();
Check("a resize retires the old hit but still delivers its release once after congestion",
    frozen.Count==1&&frozen[0].GetProperty("directory").GetInt32()==0&&frozen[0].GetProperty("x").GetSingle()<0);
return failures==0?0:1;

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        public int MailboxDepth=>outgoing.Reader.Count;
    }
}
