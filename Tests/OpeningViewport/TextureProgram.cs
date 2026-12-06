using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures=0;
void Check(string name,bool ok){Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");if(!ok)failures++;}
void Host(int w,int h,float scale){UI.screenWidth=w;UI.screenHeight=h;Prefs.UIScale=scale;}
void Paint(double at){Event.current.type=EventType.Repaint;Time.realtimeSinceStartupAsDouble=at;Find.WindowStack.Current.WindowOnGUI();}
DevelopmentHtmlSession page=null;
SettingsEntryRoute.Configure(()=>page=new());
void Open(){
    Find.WindowStack.Current?.Close();
    GUI.Draws.Clear();Texture2D.Uploads.Clear();Host(1200,900,1);SettingsEntryRoute.TryOpen();
    page.DeliverOpening(41);Paint(1);
}
Open();
page.DeliverOpening(42);page.UnevenProjection=true;Paint(1.02);
Check("same-size candidate fails exact mount after a complete page",page.DrawCount==1&&GUI.Draws.All(draw=>draw.Token==41));
Host(700,500,1);Paint(1.05);
Check("narrow retains the drawn pixels after a failed same-size mount",GUI.Draws.Last() is (41,ScaleMode.ScaleToFit,_,true));
Host(1200,900,1);page.UnevenProjection=false;Paint(1.07);
Check("exact original geometry can present a waiting candidate without a second capture",GUI.Draws.Last() is (42,ScaleMode.StretchToFill,_,true));
Open();
Host(700,500,1);Paint(2);Paint(2.2);
page.DeliverResized(1,664,464,1,51);page.UnevenProjection=true;Paint(2.22);
Check("failed successor mount retains the preceding complete texture",GUI.Draws.Last() is (41,ScaleMode.ScaleToFit,_,true));
Host(1200,900,1);Paint(2.24);
Check("reverse resize before first exact successor still fits the preceding texture",GUI.Draws.Last() is (41,ScaleMode.ScaleToFit,_,true));
Host(700,500,1);page.UnevenProjection=false;Paint(2.26);
Check("resized candidate becomes visible on its first exact draw without recapture",GUI.Draws.Last() is (51,ScaleMode.StretchToFill,_,true));
Host(700,500,1.5f);Paint(2.28);
Check("subsequent DPI transition retains the last successfully presented successor",GUI.Draws.Last() is (51,ScaleMode.ScaleToFit,_,true));
return failures==0?0:1;
