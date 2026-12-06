using System;
using UnityEngine;
namespace SettingsPresentation;

internal sealed class HtmlFramePresenter : IDisposable {
    readonly int maxWidth,maxHeight;
    // DrawRetained must only see pixels that Draw successfully submitted.
    // Alternate the two textures so an upload can wait for an exact mount.
    Texture2D presented,staging;
    bool pending;
    long version=-1;
    internal HtmlFramePresenter(int maxWidth=2048,int maxHeight=1536) {
        if(maxWidth<1 || maxHeight<1 || maxWidth>4096 || maxHeight>4096) throw new ArgumentOutOfRangeException();
        this.maxWidth=maxWidth;this.maxHeight=maxHeight;
    }
    internal bool Present(long sequence,int width,int height,byte[] straightRgbaBottomUp) {
        if(sequence<=version)return false;
        UpdatePixels(width,height,straightRgbaBottomUp);version=sequence;return true;
    }
    internal void UpdatePixels(int width,int height,byte[] straightRgbaBottomUp){
        if(width<1 || width>maxWidth || height<1 || height>maxHeight
           || straightRgbaBottomUp==null || straightRgbaBottomUp.Length!=width*height*4)
            throw new ArgumentException("Invalid browser frame");
        var reuse=staging!=null && staging.width==width && staging.height==height;
        var next=reuse?staging:new Texture2D(width,height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        try {next.SetPixelData(straightRgbaBottomUp,0,0);next.Apply(false,false);}
        catch {if(!reuse)UnityEngine.Object.Destroy(next);throw;}
        if(!reuse && staging!=null)UnityEngine.Object.Destroy(staging);
        staging=next;
        pending=true;
    }
    internal bool Draw(Rect slot,PixelQuad targetPixels) {
        var surface=pending?staging:presented;
        if(surface==null || Event.current.type!=EventType.Repaint)return false;
        if(!PixelMount.IsExact(targetPixels,surface.width,surface.height))return false;
        var old=GUI.color;
        try {
            GUI.color=Color.white;GUI.DrawTexture(slot,surface,ScaleMode.StretchToFill,true);
            if(pending){(presented,staging)=(staging,presented);pending=false;}
            return true;
        }
        finally {GUI.color=old;}
    }
    // A frozen opening poster has no live hit targets. Fit its complete texture
    // while a replacement renderer prepares the first exact-size frame.
    internal void DrawRetained(Rect slot){
        if(presented==null||Event.current?.type!=EventType.Repaint)return;
        var old=GUI.color;
        try{GUI.color=Color.white;GUI.DrawTexture(slot,presented,ScaleMode.ScaleToFit,true);}
        finally{GUI.color=old;}
    }
    public void Dispose(){
        if(presented!=null)UnityEngine.Object.Destroy(presented);
        if(staging!=null)UnityEngine.Object.Destroy(staging);
        presented=staging=null;pending=false;version=-1;
    }
}