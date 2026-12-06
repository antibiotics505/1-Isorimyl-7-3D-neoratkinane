using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using RatkinFacePlaybackTest;
using SettingsPresentation;
using UnityEngine;

int failures=0;
void Check(string label,bool ok){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;}
// The Python runner owns this temporary project and removes it after the process exits.
string folder=Path.Combine(AppContext.BaseDirectory,"media");
Directory.CreateDirectory(folder);
{
    byte[] pixels=Enumerable.Range(0,24).Select(i=>(byte)(i+17)).ToArray();
    var manifest=Path.Combine(folder,"shots.json");
    File.WriteAllText(manifest,JsonSerializer.Serialize(new Dictionary<string,string>{{"dailyHandActions.1","sample.zip"}}));
    using(var zip=ZipFile.Open(Path.Combine(folder,"sample.zip"),ZipArchiveMode.Create)){
        using(var timeline=zip.CreateEntry("timeline.json").Open())
            JsonSerializer.Serialize(timeline,new{Width=3,Height=2,Milliseconds=new[]{250}});
        using var rgba=zip.CreateEntry("0000.rgba").Open();rgba.Write(pixels);
    }
    foreach(var (model,assets,mode) in new[]{(false,true,"figure unavailable"),(true,false,"portrait unavailable"),(true,true,"live portrait ready")}){
        PlaybackMod.Ready=model;FaceLive47.Ready=assets;GUI.Shown=null;SettingsActor.Draws=0;
        using var view=new BookView(manifest);
        Check(mode+" selects the native motion setting",view.SelectFromDirectory("dailyHandActions"));
        bool ready=model&&assets;
        Check(mode+" gives ownership to the available preview",view.Live==ready);
        var watch=Stopwatch.StartNew();
        do{
            Time.realtimeSinceStartup=(float)watch.Elapsed.TotalSeconds;
            view.DrawPhoto();
            if(GUI.Shown!=null||SettingsActor.Draws>0||view.Live||view.Missing)break;
            Thread.Sleep(1);
        }while(watch.ElapsedMilliseconds<3000);
        Check(mode+" draws through the selected source",ready?
            SettingsActor.Draws==1&&GUI.Shown==null:
            SettingsActor.Draws==0&&GUI.Shown!=null&&GUI.Shown.SequenceEqual(pixels));
    }
    string absent=Path.Combine(folder,"missing.json");
    File.WriteAllText(absent,JsonSerializer.Serialize(new Dictionary<string,string>{{"dailyHandActions.1","absent.zip"}}));
    PlaybackMod.Ready=false;FaceLive47.Ready=true;GUI.Shown=null;SettingsActor.Draws=0;
    using(var view=new BookView(absent)){
        view.SelectFromDirectory("dailyHandActions");
        var watch=Stopwatch.StartNew();
        do{view.DrawPhoto();if(view.Live||view.Missing)break;Thread.Sleep(1);}while(watch.ElapsedMilliseconds<3000);
        Check("missing recorded media leaves the native card without a false live owner",!view.Live&&view.Missing&&GUI.Shown==null);
    }
}
return failures==0?0:1;
