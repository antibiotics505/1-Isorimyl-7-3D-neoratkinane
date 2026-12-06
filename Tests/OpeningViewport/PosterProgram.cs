using RatkinSettingsEntryProof;
using UnityEngine;
using Verse;

int failures = 0;
DevelopmentHtmlSession page = null;
SettingsEntryRoute.Configure(() => {
    page = new();
    page.Claim();
    page.SupplyPoster(81);
    return page;
});
void Check(string name, bool ok) {
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
    if (!ok) failures++;
}
void Paint() {
    Time.frameCount++;
    Event.current = new() { type = EventType.Repaint };
    Find.WindowStack.Current.WindowOnGUI();
}
void Click(EventType kind, Vector2 point) {
    Event.current = new() { type = kind, mousePosition = point, button = 0 };
    Find.WindowStack.Current.WindowOnGUI();
}
Vector2 ClosePoint() {
    var rect = V107OpeningPoster.CloseBounds(GUI.Draws.Last().Slot);
    return new(rect.x + rect.width / 2, rect.y + rect.height / 2);
}
void Open() {
    Find.WindowStack.Current?.Close();
    UI.screenWidth = 1200;
    UI.screenHeight = 900;
    Prefs.UIScale = 1;
    GUI.Draws.Clear();
    SettingsEntryRoute.TryOpen();
    Paint();
    if (GUI.Draws.Last().Token != 81) throw new Exception("The opening poster was never displayed");
}

Open();
Click(EventType.MouseDown, ClosePoint());
Click(EventType.MouseUp, ClosePoint());
Check("a complete click on the drawn poster closes the settings window", Find.WindowStack.Current == null);
Open();
Click(EventType.MouseDown, ClosePoint());
Click(EventType.MouseUp, new(12,12));
Check("a poster press released outside leaves the window open", Find.WindowStack.Current != null);
foreach (bool webFrame in new[]{false,true}) {
    string phase = webFrame ? "live page" : "opening poster";
    Open();
    var window = Find.WindowStack.Current;
    Click(EventType.MouseDown, ClosePoint());
    if (webFrame) { page.DeliverOpening(42); Paint(); }
    UI.screenWidth = 700;
    Click(EventType.MouseUp, new(12,12));
    Check(phase + " consumes the physical release during the short resize",
        Event.current.type == EventType.Used && Find.WindowStack.Current == window);
    UI.screenWidth = 1200;
    Paint();
    Time.realtimeSinceStartupAsDouble += .3;
    Paint();
    Check(phase + " resumes the original window with its visible frame",
        Find.WindowStack.Current == window && GUI.Draws.Last().Token == (webFrame ? 42 : 81));
    var close = ClosePoint();
    Click(EventType.MouseDown, new(window.windowRect.x+10,window.windowRect.y+12));
    Click(EventType.MouseUp, close);
    Check(phase + " a later drag from outside cannot complete the released poster click",
        Find.WindowStack.Current == window);
}
return failures == 0 ? 0 : 1;

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        // Stand in only for the packaged raster read by the production constructor.
        internal void SupplyPoster(byte token) {
            openingPoster = new byte[initial.Width * initial.Height * 4];
            openingPoster[0] = token;
        }
    }
}
