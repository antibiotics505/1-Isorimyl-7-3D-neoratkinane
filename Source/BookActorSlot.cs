using UnityEngine;
namespace SettingsPresentation;
internal abstract class ActorPhotoFrame : IDisposable {
    internal abstract long Selection {get;}
    internal abstract long Sequence {get;}
    // Return false without painting when no sample is available.
    internal abstract bool Paint(Rect aperture);
    public abstract void Dispose();
}
internal interface IBookRasterSource {
    ActorPhotoFrame TakeForPage(int physicalWidth,int physicalHeight,long selection);
}
internal interface IReadableActorFrame {
    byte[] ReadRgba(out int width,out int height);
}
internal interface IBookRasterSceneCatalog {
    IReadOnlyList<string> SceneKeys {get;}
    string InitialRasterScene {get;}
    bool SelectRasterScene(string id,float value,long revision);
}
internal interface IBookActorFactory { IBookActorSource OpenActorSource(); }
internal interface IBookActorSource : IDisposable {
    bool Select(string id,float value,long revision);
    void DrawPlate(Rect aperture);
    ActorPhotoFrame TakeNew(Rect aperture,long revision);
    void Hide();
}
internal sealed class BookActorSlot : IDisposable {
    IBookActorSource source;
    ActorPhotoFrame held;
    (int Width,int Height) heldSize;
    string key;float value;long revision;
    bool active,initialized,closed;
    long failedRevision=-1;
    void Fault(Exception e){if(failedRevision!=revision)Verse.Log.Warning("[Ratkin settings] Live preview: "+e.Message);failedRevision=revision;}
    internal (long Selection,long Sequence)? Drawn {get;private set;}
    internal bool Active=>active;
    internal BookActorSlot(IBookActorSource source){this.source=source;}
    internal bool Select(string id,float next) {
        if(closed)return false;
        if(initialized && key==id && value.Equals(next))return active;
        initialized=true;key=id;value=next;
        revision++;
        try{
            active=source is IBookRasterSceneCatalog catalog
                ? catalog.SelectRasterScene(id,next,revision) : source.Select(id,next,revision);
        }
        catch(Exception e){active=true;Fault(e);}
        if(!active)Hide();
        return active;
    }
    internal static (int Width,int Height) PhysicalSize(Rect aperture){
        var origin=GUIUtility.GUIToScreenPoint(aperture.position);
        var right=GUIUtility.GUIToScreenPoint(new(aperture.xMax,aperture.yMin));
        var bottom=GUIUtility.GUIToScreenPoint(new(aperture.xMin,aperture.yMax));
        float scale=Verse.Prefs.UIScale;
        return (Mathf.RoundToInt(Vector2.Distance(origin,right)*scale),
                Mathf.RoundToInt(Vector2.Distance(origin,bottom)*scale));
    }
    internal void Paint(Rect aperture) {
        Drawn=null;
        if(!active||closed||aperture.width<=0||aperture.height<=0)return;
        var size=PhysicalSize(aperture);
        if(size.Width<2||size.Height<2)return;
        if(held!=null&&heldSize!=size){var previous=held;held=null;Release(previous);}
        ActorPhotoFrame next=null;
        if(failedRevision!=revision){
            try{source.DrawPlate(aperture);next=source.TakeNew(aperture,revision);}
            catch(Exception e){Fault(e);}
        }
        if(ReferenceEquals(next,held))next=null;
        try {
            bool valid=next!=null && next.Selection==revision && next.Sequence>0 &&
                (held==null || held.Selection!=revision || next.Sequence>held.Sequence);
            if(valid && next.Paint(aperture)){
                var old=held;held=next;heldSize=size;next=null;
                Drawn=(held.Selection,held.Sequence);
                Release(old);return;
            }
            if(held!=null && held.Paint(aperture))Drawn=(held.Selection,held.Sequence);
        } catch(Exception e){Fault(e);Drawn=null;} finally {Release(next);}
    }
    void Release(ActorPhotoFrame f){
        try{f?.Dispose();}catch(Exception e){Verse.Log.Error("[Ratkin settings] Retire actor frame: "+e);}
    }
    internal void ClearDraw()=>Drawn=null;
    internal void Hide(){Drawn=null;var old=held;held=null;Release(old);try{source.Hide();}catch(Exception e){Fault(e);}}
    public void Dispose(){
        if(closed)return;
        closed=true;active=false;
        try{Hide();}
        finally{
            var session=source;source=null;
            try{session.Dispose();}catch(Exception e){Fault(e);}
        }
    }
}
