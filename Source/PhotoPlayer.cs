using UnityEngine;
namespace SettingsPresentation;

internal interface IBookTitle : IDisposable { Texture2D FrameAt(float now); }
public readonly record struct PhotoShot(string Clip,string PhaseGroup=null,int CutInMs=-1);
internal sealed class PhotoPlayer : IDisposable {
    internal static int OwnedTextures;
    readonly string manifest;
    readonly PrintDissolve print=new();
    readonly float revealSeconds; readonly bool still,allowPlate;
    IFilmStream stream;
    readonly Func<string,string,double,IFilmStream> open;
    readonly FilmCatalog catalog;
    byte[] rentedPublished, rentedNegative;
    PhotoShot requested, shown;
    float nextAt, revealAt; int displayedPosition;
    bool matched, waiting, visibleTexture;
    byte[] negative, surface, published, next, bufferA, bufferB;
    int publishedW,publishedH;
    int width,height,oldWidth,oldHeight;
    Texture2D texture;
    PhotoPlayer plate;
    string plateKey;
    bool usesPlate;
    internal Texture2D Underlay=>usesPlate?plate?.Texture:null;
    internal Texture2D Texture=>visibleTexture && (!usesPlate || Underlay!=null)?texture:null;
    internal bool Missing {get;private set;}
    internal PhotoPlayer(string manifest,float revealSeconds,Func<string,string,double,IFilmStream> open=null,bool still=false,bool allowPlate=true) { this.allowPlate=allowPlate;this.manifest=manifest; this.revealSeconds=revealSeconds;this.still=still;if(open==null){catalog=new FilmCatalog(manifest);this.open=(m,s,p)=>new FilmStream(catalog,s,p);}else this.open=open; }
    // Stop playback at the pixels currently drawn, including a partial print reveal.
    internal void Fold() {
        stream?.Dispose();stream=null;
        Freeze();requested=default;waiting=false;
    }
    internal void Folded() {
        if(stream==null)ReleaseSurface();
    }
    internal void Select(PhotoShot target,float now) {
        if(target==requested)return;
        bool stable=!waiting && negative==null && shown.Clip!=null && visibleTexture;
        matched=stable && target.PhaseGroup!=null && target.PhaseGroup==shown.PhaseGroup;
        requested=target;
        stream?.Dispose(); stream=null;
        Freeze();
        waiting=true; Missing=false;
        if(target.Clip==null || manifest==null){ReleaseSurface();Missing=true;return;}
        bool interrupted=negative!=null || visibleTexture;
        stream=open(manifest,target.Clip,matched?displayedPosition:interrupted||still?target.CutInMs:0);
        nextAt=now;
    }
    void Freeze() {
        FilmStream.Return(next);next=null;
        if(visibleTexture && published!=null){
            if(!ReferenceEquals(negative,published)){FilmStream.Return(rentedNegative);rentedNegative=null;}
            negative=published;oldWidth=publishedW;oldHeight=publishedH;surface=null;
            if(rentedPublished!=null){rentedNegative=rentedPublished;rentedPublished=null;}
        }
    }
    internal void Update(float now) {
        if(stream==null){if(requested.Clip!=null && !waiting && usesPlate)plate?.Update(now);return;}
        if(now>=nextAt && stream.Take(out var frame)){
            FilmStream.Return(next);next=null;
            bool first=waiting;waiting=false;
            if(first){
                shown=requested;revealAt=now;usesPlate=allowPlate && frame.Plate!=null;
                if(usesPlate && plateKey!=frame.Plate){
                    plate?.Dispose();plate=new PhotoPlayer(manifest,0,open,still,allowPlate:false);
                    plateKey=frame.Plate;plate.Select(new PhotoShot(plateKey),now);
                }else if(!usesPlate){plate?.Dispose();plate=null;plateKey=null;}
            }
            displayedPosition=frame.Position;width=frame.Width;height=frame.Height;
            if(matched || revealSeconds<=0)negative=null;
            next=frame.Pixels;
            nextAt=(first || now-nextAt>.1f?now:nextAt)+frame.Duration/1000f;
        }
        if(!waiting && usesPlate)plate.Update(now);
        if(next!=null){
            float phase=negative==null?1:Math.Clamp((now-revealAt)/revealSeconds,0,1);
            if(phase==0)return;
            if(phase==1){
                Upload(next);
                FilmStream.Return(rentedPublished);FilmStream.Return(rentedNegative);
                rentedNegative=null;rentedPublished=next;next=null;negative=null;
                if(still){stream.Dispose();stream=null;}
            }else{
            int bytes=width*height*4;
            if(negative==null || !ReferenceEquals(negative,bufferA)){
                if(bufferA?.Length!=bytes)bufferA=new byte[bytes];
                surface=bufferA;
            }else{
                if(bufferB?.Length!=bytes)bufferB=new byte[bytes];
                surface=bufferB;
            }
                print.Blend(negative,oldWidth,oldHeight,next,width,height,surface,phase);
                Upload(surface);
            }
        }else if(waiting && stream.Failed){stream.Dispose();stream=null;Missing=true;waiting=false;}
    }
    void Upload(byte[] pixels){
        if(texture==null||texture.width!=width||texture.height!=height){
            if(texture!=null){UnityEngine.Object.Destroy(texture);OwnedTextures--;}
            texture=new Texture2D(width,height,TextureFormat.RGBA32,false);OwnedTextures++;
            texture.filterMode=FilterMode.Bilinear;
        }
        texture.SetPixelData(pixels,0,0);texture.Apply(false,false);visibleTexture=true;
        published=pixels;publishedW=width;publishedH=height;
    }
    void ReleaseSurface(){
        FilmStream.Return(rentedPublished);FilmStream.Return(rentedNegative);rentedPublished=rentedNegative=null;
        plate?.Dispose();plate=null;plateKey=null;usesPlate=false;
        visibleTexture=false;published=surface=negative=null;shown=default;
        FilmStream.Return(next);next=null;
    }
    public void Dispose(){stream?.Dispose();stream=null;catalog?.Dispose();ReleaseSurface();bufferA=bufferB=null;print.Dispose();
        if(texture!=null){UnityEngine.Object.Destroy(texture);texture=null;OwnedTextures--;}
    }
}
