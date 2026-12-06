using UnityEngine;
namespace RatkinSettingsEntryProof;

internal sealed class StartupClosePress {
    internal bool Held { get; private set; }
    internal bool Handle(Rect hit){
        var e=Event.current;
        if(e.button!=0)return false;
        if(e.type==EventType.MouseDown&&hit.Contains(e.mousePosition)){Held=true;e.Use();}
        if(e.type!=EventType.MouseUp||!Held)return false;
        Held=false;e.Use();return hit.Contains(e.mousePosition);
    }
}