using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using RatkinFacePlaybackTest;
using Verse;

namespace SettingsPresentation;

internal sealed record WebPhotoAperture(long Layout,int ViewportRevision,int ScreenWidth,int ScreenHeight,int Width,int Height,string Scene,float Value) {
    internal static WebPhotoAperture Read(byte[] raw) {
        using var document=JsonDocument.Parse(raw);
        var data=document.RootElement;
        if(data.ValueKind==JsonValueKind.Null)return null;
        long layout=data.GetProperty("layout").GetInt64();
        int revision=data.GetProperty("viewportRevision").GetInt32();
        int screenWidth=data.GetProperty("screenWidth").GetInt32(),screenHeight=data.GetProperty("screenHeight").GetInt32();
        int width=data.GetProperty("width").GetInt32(),height=data.GetProperty("height").GetInt32();
        string scene=data.TryGetProperty("scene",out var target)?target.GetString():"overview";
        float value=data.TryGetProperty("value",out var spec)?spec.GetSingle():1;
        return layout>0&&revision>=0&&width>=2&&height>=2&&width<=screenWidth&&height<=screenHeight&&
            scene!=null&&scene.Length is >0 and <=48&&float.IsFinite(value)
            ? new(layout,revision,screenWidth,screenHeight,width,height,scene,value) : null;
    }
}

internal sealed class V107NativePhotoMount : IDisposable {
    readonly record struct SceneTarget(BookFraming View,float EyeEffect,BookSceneContent Content);
    static SceneTarget Solo(BookFraming view,float eye=0)=>new(view,eye,BookSceneContent.Solo);
    static SceneTarget Bubbles(int cast,int visible,int loops,bool high)=>
        new(BookFraming.RearBubbles,0,new BookSceneContent(cast,visible,loops,high));
    static readonly IReadOnlyDictionary<string,Func<float,SceneTarget>> directedScenes=
        new Dictionary<string,Func<float,SceneTarget>>(StringComparer.Ordinal) {
            ["overview"]=_=>Solo(BookFraming.Overview),
            ["jelly"]=value=>Solo(BookFraming.Eyes,Math.Clamp(value,0,1)),
            ["jellyAmount"]=value=>Solo(BookFraming.Eyes,Math.Clamp(value/100,0,1))
        };
    static readonly IReadOnlyDictionary<string,Func<float,SceneTarget>> contentScenes=
        new Dictionary<string,Func<float,SceneTarget>>(StringComparer.Ordinal) {
            ["emotes"]=value=>Bubbles(1,value>=.5f?1:0,2,true),
            ["quality"]=value=>Bubbles(1,1,2,value>=.5f),
            ["loops"]=value=>Bubbles(1,1,Math.Clamp((int)value,1,4),true),
            ["limit"]=value=>Bubbles(5,Math.Clamp((int)value,1,12),2,true)
        };
    static readonly string[] directedKeys=directedScenes.Keys.Where(key=>key!="overview").ToArray();
    static readonly string[] sceneKeys=directedKeys.Concat(contentScenes.Keys).ToArray();
    readonly IBookActorSource source;
    internal string[] SceneKeys=>source is IBookRasterSceneCatalog catalog?catalog.SceneKeys.ToArray():
        source is IBookSceneActor?sceneKeys:source is IBookDirectedActor?directedKeys:Array.Empty<string>();
    readonly IBookRasterSource raster;
    readonly record struct Portrait(long Layout,long Selection,long Sequence,int Width,int Height,byte[] Pixels);
    Portrait? published;
    readonly object gate=new();
    WebPhotoAperture current;
    long selection,sequence,lastSample;
    bool unavailable;
    V107NativePhotoMount(IBookActorSource source,IBookRasterSource raster) {
        this.source=source;
        this.raster=raster;
    }

    internal static V107NativePhotoMount Open(IBookActorFactory owner) {
        var source=owner.OpenActorSource();
        if(source is IBookRasterSource raster)return new(source,raster);
        source?.Dispose();
        return null;
    }

    internal (long Layout,long Selection,long Sequence,int Width,int Height,byte[] Pixels)? TakePublished() {
        lock(gate){
            if(published is not {} frame)return null;
            published=null;
            return (frame.Layout,frame.Selection,frame.Sequence,frame.Width,frame.Height,frame.Pixels);
        }
    }

    bool SelectScene(string key,float value,long ticket) {
        if(source is IBookRasterSceneCatalog catalog)return catalog.SelectRasterScene(key,value,ticket);
        if(source is IBookSceneActor performer&&contentScenes.TryGetValue(key,out var makeContent)){
            var target=makeContent(value);
            return performer.Select(target.View,target.EyeEffect,target.Content,ticket);
        }
        if(source is IBookDirectedActor directed&&directedScenes.TryGetValue(key,out var makeDirected)){
            var target=makeDirected(value);
            return directed.Select(target.View,target.EyeEffect,ticket);
        }
        return source.Select(key,value,ticket);
    }

    internal void Update(WebPhotoAperture aperture,int epoch,int backingWidth,int backingHeight) {
        if(aperture==null||aperture.ViewportRevision!=epoch||aperture.ScreenWidth!=backingWidth||aperture.ScreenHeight!=backingHeight){
            Hide();return;
        }
        try{
            if(current!=aperture){
                bool changed=current==null||current.Scene!=aperture.Scene||current.Value!=aperture.Value;
                current=aperture;
                lastSample=0;
                lock(gate)published=null;
                if(changed){
                    sequence=0;
                    unavailable=!SelectScene(aperture.Scene,aperture.Value,++selection);
                }
            }
            if(unavailable)return;
            var now=Stopwatch.GetTimestamp();
            if(lastSample!=0&&Stopwatch.GetElapsedTime(lastSample,now).TotalMilliseconds<40)return;
            lastSample=now;
            using var frame=raster.TakeForPage(aperture.Width,aperture.Height,selection);
            if(frame is not IReadableActorFrame readable||frame.Selection!=selection||frame.Sequence<=sequence)return;
            byte[] bytes=readable.ReadRgba(out int width,out int height);
            if(bytes==null||width<2||height<2||width>1536||height>1024||
                bytes.LongLength!=(long)width*height*4)return;
            sequence=frame.Sequence;
            lock(gate)published=new Portrait(aperture.Layout,selection,sequence,width,height,bytes);
        }catch(Exception error){
            unavailable=true;
            Log.Warning("[Ratkin settings] Photo preview failed: "+error.Message);
        }
    }

    internal void Hide() {
        if(current==null)return;
        current=null;
        lock(gate)published=null;
        source.Hide();
    }

    public void Dispose() {
        try { Hide(); }
        finally { source.Dispose(); }
    }
}
