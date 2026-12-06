using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace SettingsPresentation;

/// <summary>A provider's own scene IDs and a factory for one preview session per book.</summary>
public sealed class BookPreviewProvider {
    readonly Func<IBookPreviewSession> open;

    public IReadOnlyList<string> SceneIds { get; }
    public string InitialScene { get; }

    public BookPreviewProvider(IEnumerable<string> sceneIds, Func<IBookPreviewSession> open, string initialScene = null) {
        ArgumentNullException.ThrowIfNull(sceneIds);
        ArgumentNullException.ThrowIfNull(open);
        var ids=sceneIds.ToArray();
        var declared=new HashSet<string>(StringComparer.Ordinal);
        foreach(var id in ids) {
            if(string.IsNullOrWhiteSpace(id)||id.Length>48||!declared.Add(id))
                throw new ArgumentException("Preview scene IDs must be distinct and 1–48 characters.",nameof(sceneIds));
        }
        if(initialScene!=null&&!declared.Contains(initialScene))
            throw new ArgumentException("The initial scene must be declared by the provider.",nameof(initialScene));
        SceneIds=Array.AsReadOnly(ids);
        InitialScene=initialScene;
        this.open=open;
    }

    internal IBookActorSource OpenSource()=>new ProviderActorSource(open()??
        throw new InvalidOperationException("The preview provider returned no session."),this);
}

/// <summary>Game-thread calls for one settings preview. Return null while rendering is pending.</summary>
public interface IBookPreviewSession : IDisposable {
    bool Select(string sceneId,float value,long selection);
    BookPreviewFrame TakeFrame(BookPreviewRequest request);
    void Hide();
}

/// <summary>Echo this request when publishing a frame. Viewport identifies a request across sessions.</summary>
public readonly record struct BookPreviewRequest(long Selection,long Viewport,int PhysicalWidth,int PhysicalHeight);

/// <summary>An owned, tightly packed, top-down RGBA8 frame. The host disposes it after use.</summary>
public sealed class BookPreviewFrame : IDisposable {
    readonly ReadOnlyMemory<byte> rgba;
    Action release;
    int disposed;

    public BookPreviewRequest Request { get; }
    /// <summary>Increasing sequence within this frame's request.</summary>
    public long Sequence { get; }
    public int Width { get; }
    public int Height { get; }
    public ReadOnlyMemory<byte> Rgba {
        get {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
            return rgba;
        }
    }

    public BookPreviewFrame(BookPreviewRequest request,long sequence,int width,int height,
                            ReadOnlyMemory<byte> rgba,Action release = null) {
        if(sequence<=0)throw new ArgumentOutOfRangeException(nameof(sequence));
        if(width<2||width>1536)throw new ArgumentOutOfRangeException(nameof(width));
        if(height<2||height>1024)throw new ArgumentOutOfRangeException(nameof(height));
        if(rgba.Length!=width*height*4)throw new ArgumentException("Expected tightly packed RGBA8 pixels.",nameof(rgba));
        Request=request;Sequence=sequence;Width=width;Height=height;
        this.rgba=rgba;this.release=release;
    }

    public void Dispose() {
        if(Interlocked.Exchange(ref disposed,1)==0)
            Interlocked.Exchange(ref release,null)?.Invoke();
    }
}

internal sealed class ProviderActorSource(IBookPreviewSession session,BookPreviewProvider provider)
    : IBookActorSource,IBookRasterSource,IBookRasterSceneCatalog {
    static long nextViewport;
    long selection,lastProviderSequence,publishedSequence;
    BookPreviewRequest? request,paintedRequest;
    long paintedSequence;
    Texture2D texture;
    bool active,closed;

    public IReadOnlyList<string> SceneKeys=>provider.SceneIds;
    public string InitialRasterScene=>provider.InitialScene;

    public bool Select(string scene,float value,long revision) {
        if(closed)return false;
        request=null;selection=revision;lastProviderSequence=publishedSequence=0;
        if(!float.IsFinite(value)||!SceneKeys.Contains(scene,StringComparer.Ordinal)){
            Hide();
            return false;
        }
        bool previous=active;
        active=session.Select(scene,value,revision);
        if(previous&&!active){try{RetireTexture();}finally{session.Hide();}}
        return active;
    }
    public bool SelectRasterScene(string scene,float value,long revision)=>Select(scene,value,revision);
    internal void InvalidateViewport()=>request=null;
    public void DrawPlate(Rect aperture) {}

    bool IsCurrent(BookPreviewRequest current)=>!closed&&active&&request==current;

    public ActorPhotoFrame TakeNew(Rect aperture,long revision) {
        var (width,height)=BookActorSlot.PhysicalSize(aperture);
        return TakeForPage(width,height,revision);
    }
    public ActorPhotoFrame TakeForPage(int width,int height,long revision) {
        if(closed||!active||revision!=selection||width<2||height<2)return null;
        if(request is not {} current||current.PhysicalWidth!=width||current.PhysicalHeight!=height) {
            current=new(revision,Interlocked.Increment(ref nextViewport),width,height);
            request=current;
            lastProviderSequence=0;
        }
        var frame=session.TakeFrame(current);
        if(frame==null)return null;
        if(!IsCurrent(current)||frame.Request!=current||frame.Sequence<=lastProviderSequence) {
            frame.Dispose();
            return null;
        }
        lastProviderSequence=frame.Sequence;
        // The host compares sequences across viewports within the same selection.
        return new ProviderPhotoFrame(this,frame,++publishedSequence);
    }

    public void Hide() {
        if(closed||!active)return;
        active=false;request=null;
        try{RetireTexture();}finally{session.Hide();}
    }
    public void Dispose() {
        if(closed)return;
        closed=true;active=false;request=null;
        var owned=session;session=null;
        try{RetireTexture();}finally{owned.Dispose();}
    }

    void RetireTexture() {
        if(texture==null)return;
        UnityEngine.Object.Destroy(texture);
        texture=null;
        paintedRequest=null;
    }

    internal static bool CanKeepPresentedFrame(BookPreviewRequest active,BookPreviewRequest held,
        BookPreviewRequest? painted,long heldSequence,long paintedSequence)
        =>painted==held&&heldSequence==paintedSequence&&active.Selection!=held.Selection&&
            active.PhysicalWidth==held.PhysicalWidth&&active.PhysicalHeight==held.PhysicalHeight;

    bool Paint(BookPreviewFrame frame,Rect aperture) {
        if(closed||!active||request is not {} current)return false;
        if(current!=frame.Request){
            // Reuse the uploaded image while the newly selected view is rendering.
            // A lease that never reached the screen cannot replace these pixels.
            if(texture==null||!CanKeepPresentedFrame(current,frame.Request,paintedRequest,frame.Sequence,paintedSequence))
                return false;
            GUI.DrawTexture(aperture,texture,ScaleMode.ScaleToFit,true);
            return true;
        }
        if(paintedRequest!=frame.Request||paintedSequence!=frame.Sequence) {
            bool replace=texture==null||texture.width!=frame.Width||texture.height!=frame.Height;
            var target=replace?new Texture2D(frame.Width,frame.Height,TextureFormat.RGBA32,false) {
                filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            }:texture;
            try {
                int stride=frame.Width*4;
                var topDown=frame.Rgba.Span;
                var bottomUp=new byte[topDown.Length];
                for(int row=0;row<frame.Height;row++)
                    topDown.Slice(row*stride,stride).CopyTo(bottomUp.AsSpan((frame.Height-1-row)*stride,stride));
                target.SetPixelData(bottomUp,0,0);
                target.Apply(false,false);
            } catch {
                if(replace)UnityEngine.Object.Destroy(target);
                throw;
            }
            if(replace) {
                RetireTexture();
                texture=target;
            }
            paintedRequest=frame.Request;paintedSequence=frame.Sequence;
        }
        GUI.DrawTexture(aperture,texture,ScaleMode.ScaleToFit,true);
        return true;
    }

    sealed class ProviderPhotoFrame(ProviderActorSource source,BookPreviewFrame frame,long sequence)
        : ActorPhotoFrame,IReadableActorFrame {
        internal override long Selection=>frame.Request.Selection;
        internal override long Sequence=>sequence;

        public byte[] ReadRgba(out int width,out int height) {
            width=height=0;
            if(!source.IsCurrent(frame.Request)||sequence!=source.publishedSequence)return null;
            width=frame.Width;height=frame.Height;
            return frame.Rgba.ToArray();
        }

        internal override bool Paint(Rect aperture)=>source.Paint(frame,aperture);
        public override void Dispose()=>frame.Dispose();
    }
}
