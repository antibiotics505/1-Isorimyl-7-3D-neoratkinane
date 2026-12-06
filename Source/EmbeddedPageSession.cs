using System;
using System.IO;
using System.Text.Json;
using GameUi.Embedded;
using SettingsPresentation;
using UnityEngine;
using Verse;
namespace RatkinSettingsEntryProof;

// Packaged-candidate adapter: the game provides a rectangle, input, and the domain model.
// The authored page owns its layouts, visual states, animation, and hit targets.
internal sealed class EmbeddedPageSession : ISettingsPageSession {
    static HtmlEngine sharedEngine;
    readonly string root,lang;
    readonly EmbeddedSettingsData data;
    readonly string mediaAdapter,domBridge;
    HtmlEngine engine;
    readonly string presentPath=Environment.GetEnvironmentVariable("RATKIN_PRESENT_QA");
    WaylithPresentProof presentProof; PhysicalWordmarkAtlasProof titleAtlas,photoAtlas; bool photoProofActive; ReusablePhotoMeshProof photoMesh; CachedMaskPhotoProof cachedPhoto; NativePhotoCatalogProof catalogPhoto; (int width,int height,double scale) catalogProfile; (int width,int height,double scale) titleProfile;
    Texture2D texture;
    byte[] pixels;
    bool mustUploadFullFrame=true;
    readonly long[,] qaFrameSamples=Environment.GetEnvironmentVariable("RATKIN_FRAME_TIMING")=="1"
        &&GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal)?new long[3600,14]:null;
    int qaSampleCount,qaWarmup;
    bool QaForceFull=>qaFrameSamples!=null&&Environment.GetEnvironmentVariable("RATKIN_TIMING_BASELINE")=="1";
    long qaPrevious;
    static long Stamp()=>System.Diagnostics.Stopwatch.GetTimestamp();
    bool ready,pointerCaptured,probeInput,lastFocused,needsRead,disposed;
    readonly bool holdPhotoQA=Environment.GetEnvironmentVariable("RATKIN_LIVE_CATALOG_HOLD_QA")=="1"; bool liveCatalogInstalled; int liveCatalogEpoch=-1; readonly bool liveCatalogQA=Environment.GetEnvironmentVariable("RATKIN_LIVE_CATALOG_QA")=="1"; int loadFrames; float nextCachePoll; bool cacheVisible;
    Vector2 lastPointer=new(float.NaN,float.NaN);
    internal EmbeddedPageSession(string root,EmbeddedSettingsData settings){
        this.root=root;
        data=settings;
        var code=LanguageDatabase.activeLanguage?.folderName??"English";
        lang=RatkinNativeSettingsInstall.LocaleFor(code);
        mediaAdapter=File.ReadAllText(Path.Combine(root,"embedded-spike","PrimaryInputMedia.js"));
        domBridge=File.ReadAllText(Path.Combine(root,"embedded-spike","SettingsDomBridge.js"));
    }
    public Vector2 Size=>new(Math.Min(1040,UI.screenWidth),Math.Min(780,UI.screenHeight));
    static string Options(EmbeddedSettingsData data){
        var avail=data.Availability();
        return (Current.ProgramState==ProgramState.Entry?"":"?context=game")+
            (Current.ProgramState==ProgramState.Entry?"?":"&")+"face="+(avail.Face?1:0)+"&grip="+(avail.Grip?1:0)+"&weapons="+(avail.Effects?1:0);
    }
    void Viewport(Rect r){
        var a=GUIUtility.GUIToScreenPoint(r.min);var b=GUIUtility.GUIToScreenPoint(r.max);
        int w=Math.Clamp((int)MathF.Round(b.x)-(int)MathF.Round(a.x),1,4096),h=Math.Clamp((int)MathF.Round(b.y)-(int)MathF.Round(a.y),1,3072);
        double scale=(b.x-a.x)/r.width;
        if(engine==null){
            const string sdk="embedded-spike/sdk-2.0.0-beta.3";
            engine=sharedEngine??=new HtmlEngine(Path.Combine(root,sdk),root,sdk+"/resources/",Path.Combine(GenFilePaths.SaveDataFolderPath,"RatkinUiCache"),w,h);
            engine.Resize(w,h,scale);engine.Focus(true);
            engine.Load("file:///web-v63/"+lang+".html"+Options(data));
        }else engine.Resize(w,h,scale);
        if(texture!=null&&texture.width==w&&texture.height==h)return;
        if(texture!=null)UnityEngine.Object.Destroy(texture);
        texture=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        pixels=new byte[checked(w*h*4)];
        mustUploadFullFrame=true;
    }
    (int X,int Y) Local(Rect r,Vector2 point)=>
        ((int)MathF.Floor((point.x-r.x)*engine.Width/(r.width*(float)engine.Scale)),(int)MathF.Floor((point.y-r.y)*engine.Height/(r.height*(float)engine.Scale)));
    void Pointer(HtmlEngine.PointerEvent type,Rect r,Vector2 point,bool primary=false){
        var (x,y)=Local(r,point);engine.Pointer(type,x,y,primary);
    }
    void HandleInput(Rect content, Event e){
        if(!ready||engine==null)return;
        if(e.type==EventType.MouseDown && e.button==0 && content.Contains(e.mousePosition)){
            pointerCaptured=true;Pointer(HtmlEngine.PointerEvent.Down,content,e.mousePosition,true);needsRead=true;e.Use();
        }else if(e.type==EventType.MouseUp && e.button==0 && pointerCaptured){
            pointerCaptured=false;Pointer(HtmlEngine.PointerEvent.Up,content,e.mousePosition,true);needsRead=true;e.Use();
        }else if(e.type==EventType.MouseDrag && pointerCaptured){
            Pointer(HtmlEngine.PointerEvent.Move,content,e.mousePosition,true);e.Use();
        }else if(e.type==EventType.ScrollWheel && content.Contains(e.mousePosition)){
            var(x,y)=Local(content,e.mousePosition);
            engine.Scroll((int)(-e.delta.x*29),(int)(-e.delta.y*29),x,y);e.Use();
        }else if(e.type is EventType.KeyDown or EventType.KeyUp){
            uint mods=(e.alt?1u:0u)|(e.control?2u:0u)|(e.command?4u:0u)|(e.shift?8u:0u);
            int key=Key(e.keyCode);
            if(key!=0)engine.Key(e.type==EventType.KeyDown,key,mods);
            if(e.type==EventType.KeyDown&&!char.IsControl(e.character)&&!(e.control||e.command))
                engine.Text(e.character.ToString(),mods);
            needsRead=true;e.Use();
        }
    }
    readonly bool automaticCatalogQA=Environment.GetEnvironmentVariable("RATKIN_AUTO_CATALOG_QA")=="1";
    AutomaticPhotoCatalogBake photoBaker;
    readonly bool normalizedWordmarkQA=Environment.GetEnvironmentVariable("RATKIN_NORMALIZED_WORDMARK_QA")=="1";
    NormalizedWordmarkProof normalizedWordmark;
    Rect normalizedWordmarkBox;
    bool wordmarkHidden,wordmarkLoadFailed;
    void PrepareNormalizedWordmark(){
        if(!normalizedWordmarkQA||!ready||wordmarkLoadFailed||lang!="zh-CN"||
           !GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal))return;
        var box=JsonSerializer.Deserialize<float[]>(engine.Eval(
          "JSON.stringify((()=>{if(matchMedia('(prefers-reduced-motion: reduce)').matches)return null;const i=document.querySelector('.cover-wordmark img');if(!i?.complete||!i.naturalWidth)return null;const r=i.getBoundingClientRect();return [r.x,r.y,r.width,r.height]})())"));
        bool active=box is {Length:4}&&box[0]>=0&&box[1]>=0&&box[2]>0&&box[3]>0&&
            box[0]+box[2]<=engine.Width/engine.Scale+.01&&box[1]+box[3]<=engine.Height/engine.Scale+.01;
        if(active&&normalizedWordmark==null){
            try{
                int frame=int.TryParse(Environment.GetEnvironmentVariable("RATKIN_ATLAS_FRAME_QA"),out var n)?n:-1;
                normalizedWordmark=new NormalizedWordmarkProof(Path.Combine(root,"embedded-spike","bin","wordmark-normalized-assets"),frame);
            }catch(Exception ex)when(ex is IOException or InvalidDataException or JsonException){
                Log.Warning("[Ratkin normalized title QA] "+ex.Message);wordmarkLoadFailed=true;active=false;
            }
        }
        if(active)normalizedWordmarkBox=new Rect(box[0],box[1],box[2],box[3]);
        if(active!=wordmarkHidden){
            wordmarkHidden=active;
            engine.Eval("(()=>{document.getElementById('qa-normal-title')?.remove();if("+(active?"true":"false")+"){const s=document.createElement('style');s.id='qa-normal-title';s.textContent='.cover-wordmark img{visibility:hidden!important}';document.head.append(s);}return true})()");
        }
    }
    void PrepareLiveCatalog(){
        if(!ready||!liveCatalogQA||!GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal))return;
        var profile=(engine.Width,engine.Height,engine.Scale);
        if(!liveCatalogInstalled){
            engine.Eval(File.ReadAllText(Path.Combine(root,"embedded-spike","NativePhotoPresenter.qa.js")));
            liveCatalogInstalled=true;
        }else if(catalogProfile==profile){
            if(photoBaker!=null){
                try{
                    catalogPhoto=photoBaker.Step(holdPhotoQA);
                    if(catalogPhoto!=null){
                        engine.Eval("window.__ratkinPhotoPresenter.configure("+photoBaker.Settings+");window.__autoPhotoReady=true;true");
                                                Log.Message("[Ratkin automatic preview] ready "+profile+" "+JsonSerializer.Serialize(new{
                            maxJobMs=photoBaker.LongestStepMs, item=photoBaker.LongestItem,
                            maxEvalMs=photoBaker.LongestEvalMs,maxDecodeMs=photoBaker.LongestDecodeMs, cacheHit=photoBaker.CacheHit, workerJobs=photoBaker.WorkerJobs, workerFallback=photoBaker.WorkerFallback
                        }));
                        photoBaker=null;
                    }
                }catch(Exception ex)when(ex is IOException or InvalidDataException or ArgumentException or JsonException or FormatException){
                    photoBaker=null;
                    Log.Warning("[Ratkin automatic preview] "+ex.Message);
                }
            }
            return;
        }
        engine.Eval("window.__ratkinPhotoPresenter.configure(null);true");
        catalogProfile=profile;liveCatalogEpoch=-1;photoProofActive=false;
        catalogPhoto?.Dispose();catalogPhoto=null;
        photoBaker=null;
        if(automaticCatalogQA){
            engine.Eval("window.__autoPhotoReady=false;true");
            engine.Eval(File.ReadAllText(Path.Combine(root,"embedded-spike","bin","preview-bake.generated.js")));
            photoBaker=new AutomaticPhotoCatalogBake(engine);
            return;
        }
        if(lang!="zh-CN")return;
        var percent=(int)Math.Round(profile.Scale*100);
        string bin=Path.Combine(root,"embedded-spike","bin"),
            folder=Path.Combine(bin,$"photo-catalog-{percent}"),
            mask=Path.Combine(bin,$"shared-preview-mask-{percent}");
        if(!File.Exists(Path.Combine(folder,"photo-catalog.json")))return;
        try{
            using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"photo-catalog.json")));
            using var atlas=JsonDocument.Parse(File.ReadAllText(Path.Combine(mask,"sweep-atlas.json")));
            var d=doc.RootElement;
            var indices=d.GetProperty("indices").Deserialize<int[]>();
            catalogPhoto=new NativePhotoCatalogProof(folder,mask,profile.Width,profile.Height,profile.Scale,indices[0]);
            var settings=JsonSerializer.Serialize(new{indices,hold=holdPhotoQA,dpr=profile.Scale,clip=d.GetProperty("clip").Deserialize<int[]>(),count=atlas.RootElement.GetProperty("count").GetInt32()});
            engine.Eval("window.__ratkinPhotoPresenter.configure("+settings+");true");
        }catch(Exception e)when(e is IOException or ArgumentException or JsonException){
            catalogPhoto?.Dispose();catalogPhoto=null;
            Log.Warning("[Ratkin live catalog QA] "+e.Message);
        }
    }
    readonly bool photoPresentQA=Environment.GetEnvironmentVariable("RATKIN_CATALOG_PRESENT_QA")=="1";
    int[] capturedPhotoState;
    void UpdateLiveCatalog(){
        capturedPhotoState=null;
        photoProofActive=false;
        if(catalogPhoto==null)return;
        var sample=engine.Eval("JSON.stringify(window.__ratkinPhotoPresenter.sample())");
        if(sample=="null")return;
        var s=JsonSerializer.Deserialize<int[]>(sample);
        if(s is not {Length:4})throw new InvalidDataException("Malformed photo sample");
        if(s[0]!=liveCatalogEpoch){
            if(s[1]>=0&&!catalogPhoto.Reset(s[1]))throw new InvalidDataException("Unknown source photo");
            if(s[1]==-2){
                if(!catalogPhoto.Reset(s[2]))throw new InvalidDataException("Unknown settled photo");
            }else if(!catalogPhoto.Begin(s[2]))throw new InvalidDataException("Unknown target photo");
            liveCatalogEpoch=s[0];
        }
        catalogPhoto.Present(s[3]);photoProofActive=true;if(photoPresentQA)capturedPhotoState=s;
    }
    public bool Draw(Rect content){
        if(disposed||content.width<2||content.height<2)return false;
        var e=Event.current;
        if(e.type!=EventType.Repaint){HandleInput(content,e);return false;}
        Viewport(content);
        // Some host GUI versions don't provide MouseMove. Poll the same local pointer at repaint.
        var point=content.Contains(e.mousePosition)?e.mousePosition:content.position-new Vector2(16,16);
        if(!probeInput&&point!=lastPointer){lastPointer=point;Pointer(HtmlEngine.PointerEvent.Move,content,point,pointerCaptured);}
        if(Application.isFocused!=lastFocused){lastFocused=Application.isFocused;engine.Focus(lastFocused);}
        long prepStart=qaFrameSamples==null?0:Stamp();
        if(liveCatalogQA)PrepareLiveCatalog();
        if(normalizedWordmarkQA)PrepareNormalizedWordmark();
        long sampleStart=prepStart==0?0:Stamp();
        if(ready && lang=="zh-CN" && Environment.GetEnvironmentVariable("RATKIN_TITLE_ATLAS_QA")=="1" &&
           GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal) &&
           titleProfile!=(engine.Width,engine.Height,engine.Scale)){
            titleProfile=(engine.Width,engine.Height,engine.Scale);
            titleAtlas?.Dispose();titleAtlas=null;
            int percent=(int)Math.Round(engine.Scale*100);
            string folder=Path.Combine(root,"embedded-spike","bin",$"site-sweep-atlas-{percent}");
            if(File.Exists(Path.Combine(folder,"sweep-atlas.json"))){
                int phase=int.TryParse(Environment.GetEnvironmentVariable("RATKIN_ATLAS_FRAME_QA"),out var n)?n:-1;
                try{titleAtlas=new PhysicalWordmarkAtlasProof(folder,phase,engine.Width,engine.Height,engine.Scale);}
                catch(InvalidDataException){ /* No exact profile: leave the original author layer visible. */ }
            }
            engine.Eval("(()=>{document.getElementById('qa-reuse-title')?.remove(); if("+(titleAtlas!=null?"true":"false")+"){const s=document.createElement('style');s.id='qa-reuse-title';s.textContent='.cover-wordmark img{visibility:hidden!important}';document.head.append(s);}return true})()");
        }
        if(ready && Environment.GetEnvironmentVariable("RATKIN_NATIVE_CATALOG_QA")=="1" &&
           GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal)){
            bool wanted=engine.Eval("String(Boolean(window.__nativePhotoProof))")=="true";
            var profile=(engine.Width,engine.Height,engine.Scale);
            if(wanted&&catalogProfile!=profile){
                catalogProfile=profile;
                catalogPhoto?.Dispose();catalogPhoto=null;
                string bin=Path.Combine(root,"embedded-spike","bin");
                string folder=Path.Combine(bin,"photo-catalog-125");
                if(lang=="zh-CN"){
                    try {
                        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"photo-catalog.json")));
                        var plan=doc.RootElement.GetProperty("retarget").Deserialize<int[]>();
                        catalogPhoto=new NativePhotoCatalogProof(folder,Path.Combine(bin,"shared-preview-mask-125"),profile.Width,profile.Height,profile.Scale,plan[0]);
                        if(!catalogPhoto.Begin(plan[1]))throw new InvalidDataException("Missing first target");
                        catalogPhoto.Present(plan[3]);
                        if(!catalogPhoto.Begin(plan[2]))throw new InvalidDataException("Missing retarget");
                        catalogPhoto.Present(plan[3]);
                    } catch (Exception ex) when(ex is IOException or ArgumentException or JsonException){
                        catalogPhoto?.Dispose();catalogPhoto=null;
                        Log.Warning("[Ratkin catalog QA] "+ex.Message);
                    }
                }
            }
            bool active=wanted&&catalogPhoto!=null;
            if(active!=photoProofActive){
                photoProofActive=active;
                engine.Eval("(()=>{document.getElementById('qa-game-photo-only')?.remove();if("+ (active?"true":"false") +"){const s=document.createElement('style');s.id='qa-game-photo-only';s.textContent='.frame img,.frame canvas{visibility:hidden!important}';document.head.append(s);}return true})()");
            }
        }else if(ready && Environment.GetEnvironmentVariable("RATKIN_PHYSICAL_PHOTO_QA")=="1" &&
           GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal)){
            bool active=engine.Eval("String(Boolean(window.__nativePhotoProof))")=="true";
            bool pairedPhoto=Environment.GetEnvironmentVariable("RATKIN_PAIRED_NATIVE_PHOTO")=="1"; bool cachedPath=Environment.GetEnvironmentVariable("RATKIN_NATIVE_PHOTO_CPU_QA")=="1";
            // Load once before timing; hiding the underlying artwork is just a paint-state change.
            if(pairedPhoto && !cachedPath && photoAtlas==null)
                photoAtlas=new PhysicalWordmarkAtlasProof(Path.Combine(root,"embedded-spike","bin","preview-atlas-qa"),0,engine.Width,engine.Height,engine.Scale);
            if(pairedPhoto && cachedPath && cachedPhoto==null)cachedPhoto=new CachedMaskPhotoProof(Path.Combine(root,"embedded-spike","bin","preview-atlas-qa"),Path.Combine(root,"embedded-spike","bin","shared-preview-mask-125"),0);
            if(active && pairedPhoto && int.TryParse(engine.Eval("String(window.__nativePhotoPhase)"),out var tile)){if(cachedPath)cachedPhoto.SetPhase(tile);else photoAtlas.SetPhase(tile);}
            if(active!=photoProofActive){
                photoProofActive=active;
                if(active){
                    int phase=int.TryParse(Environment.GetEnvironmentVariable("RATKIN_PHOTO_FRAME_QA"),out var n)?n:12;
                    if(cachedPath&&!pairedPhoto)cachedPhoto=new CachedMaskPhotoProof(Path.Combine(root,"embedded-spike","bin","preview-atlas-qa"),Path.Combine(root,"embedded-spike","bin","shared-preview-mask-125"),phase);
                    else if(Environment.GetEnvironmentVariable("RATKIN_NATIVE_PHOTO_SHADER_QA")=="1")
                        photoMesh=new ReusablePhotoMeshProof(Path.Combine(root,"embedded-spike","bin","preview-atlas-qa"),Path.Combine(root,"embedded-spike","bin","shared-preview-mask-125"),phase);
                    else if(!pairedPhoto&&!cachedPath)photoAtlas=new PhysicalWordmarkAtlasProof(Path.Combine(root,"embedded-spike","bin","preview-atlas-qa"),phase,engine.Width,engine.Height,engine.Scale);
                    engine.Eval("(()=>{const s=document.createElement('style');s.id='qa-game-photo-only';s.textContent='.frame img,.frame canvas{visibility:hidden!important}';document.head.append(s);return true})()");
                }else{
                    if(!pairedPhoto){photoAtlas?.Dispose();photoAtlas=null;photoMesh?.Dispose();photoMesh=null;cachedPhoto?.Dispose();cachedPhoto=null;}
                    engine.Eval("document.getElementById('qa-game-photo-only')?.remove();true");
                }
            }
        }
        (long update,long refresh,long raster) phases=default;
        if(sampleStart==0)engine.Frame();else phases=engine.FrameProfile();
        long sampleRendered=sampleStart==0?0:Stamp();
        if(liveCatalogQA&&catalogPhoto!=null)UpdateLiveCatalog();
        long sampleOverlay=sampleStart==0?0:Stamp();
        if(!ready && !engine.IsLoading && ++loadFrames>8 && engine.Eval("document.readyState")=="complete"){
            if(engine.Eval("String(Boolean(assets[shown]?.complete && assets[shown].naturalWidth && frame.clientWidth>1 && frame.clientHeight>1))")!="true")return false;
            engine.Eval(mediaAdapter+"('hover','fine')");
            engine.Eval(domBridge);
            engine.Eval("JSON.stringify(__gameSettings.initialize("+data.Snapshot()+"))");
            if(Environment.GetEnvironmentVariable("RATKIN_LOGICAL_BORDER_QA")=="1"&&GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal))
                engine.Eval(File.ReadAllText(Path.Combine(root,"embedded-spike","AuthorBorderLayout.qa.js")));
            if(Environment.GetEnvironmentVariable("RATKIN_PHOTO_WORKER_PROBE_QA")=="1"&&GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal))
                engine.Eval(File.ReadAllText(Path.Combine(root,"embedded-spike","ProbePreviewWorker.qa.js")));
            engine.Eval("commitPhoto(shown); ''");ready=true;
        }
        if(ready&&needsRead){
            needsRead=false;
            string request=engine.Eval("JSON.stringify(__gameSettings.takeApply())");
            if(request!="null"){
                var values=JsonDocument.Parse(request).RootElement.GetProperty("values").GetRawText();
                var applied=JsonDocument.Parse(data.Apply(values));
                string current=applied.RootElement.GetProperty("snapshot").GetRawText();
                engine.Eval("JSON.stringify(__gameSettings.initialize("+current+"))");
            }
            var command=JsonDocument.Parse(engine.Eval("JSON.stringify(__gameSettings.takeCommand())")).RootElement;
            if(command.ValueKind==JsonValueKind.String)data.Command(command.GetString());
            if(engine.Eval("String(settingsShell.hidden)")=="true")return true;
            cacheVisible=engine.Eval("String(__gameSettings.cacheOpen())")=="true";nextCachePoll=0;
        }
        if(ready&&cacheVisible&&Time.realtimeSinceStartup>=nextCachePoll){
            nextCachePoll=Time.realtimeSinceStartup+.2f;
            engine.Eval("__gameSettings.renderCache("+data.CacheState()+"); ''");
        }
        long sampleCopyStart=sampleStart==0?0:Stamp(),sampleCopied=sampleCopyStart,sampleUploaded=sampleCopyStart;
        int movedPixels=0;
        if(presentProof==null && ready && !string.IsNullOrWhiteSpace(presentPath)
            && qaFrameSamples==null && GenFilePaths.SaveDataFolderPath.Contains("ratkin-entry-probe",StringComparison.Ordinal)
            && engine.Eval("String(Boolean(window.__motionGameQA))")=="true"){
            string basePath=Path.GetFullPath(Path.Combine(root,"embedded-spike","bin","present-qa"));
            string directory=Path.GetFullPath(presentPath);
            if(!string.Equals(Path.GetDirectoryName(directory),basePath,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("QA output must be inside the workspace proof folder.");
            presentProof=new WaylithPresentProof(directory);
        }
        if(engine.TryReadChangedPixels(mustUploadFullFrame||QaForceFull,out var region)){
            BrowserPaintPixels.CopyRegionBgraTopDownToRgbaBottomUp(engine.ChangedPixelBuffer,pixels,
                engine.Width,engine.Height,true,region.Left,region.Top,region.Right,region.Bottom);
            // The CPU staging pixels persist across draws; the game API still uploads the full texture.
            if(sampleStart!=0){
                sampleCopied=Stamp();
                movedPixels=(region.Right-region.Left)*(region.Bottom-region.Top);
            }
            presentProof?.Stage(content,pixels,engine.Width,engine.Height,true,ready,photoPresentQA&&photoProofActive?catalogPhoto:null,capturedPhotoState,photoPresentQA);
            texture.SetPixelData(pixels,0,0);texture.Apply(false,false);
            if(sampleStart!=0)sampleUploaded=Stamp();
            engine.CommitPixels();
            mustUploadFullFrame=false;
        }
        var past=GUI.color;try{GUI.color=Color.white;GUI.DrawTexture(content,texture,ScaleMode.StretchToFill);titleAtlas?.Draw(content);if(wordmarkHidden&&normalizedWordmark!=null){var b=normalizedWordmarkBox;normalizedWordmark.Draw(new Rect(content.x+b.x,content.y+b.y,b.width,b.height));}if(photoProofActive){if(catalogPhoto!=null)catalogPhoto.Draw(content);else if(cachedPhoto!=null)cachedPhoto.Draw(content);else if(photoMesh!=null)photoMesh.Draw(content);else photoAtlas?.Draw(content);}}
        finally{GUI.color=past;}
        presentProof?.RequestAfterDraw();
        if(ready&&sampleStart!=0)RecordTiming(sampleStart,sampleRendered,sampleCopyStart,sampleCopied,sampleUploaded,movedPixels,phases,sampleStart-prepStart,sampleOverlay-sampleRendered);
        return false;
    }
    void RecordTiming(long started,long endRender,long copyStart,long endCopy,long endUpload,int dirty,(long update,long refresh,long raster) phases,long preparation,long composition){
        var prev=qaPrevious;qaPrevious=started;
        if(qaWarmup++<12||qaSampleCount>=qaFrameSamples.GetLength(0))return;
        int i=qaSampleCount++;
        qaFrameSamples[i,0]=started-prev;qaFrameSamples[i,1]=endRender-started;
        qaFrameSamples[i,2]=endCopy-copyStart;qaFrameSamples[i,3]=endUpload-endCopy;
        qaFrameSamples[i,4]=Stamp()-started;qaFrameSamples[i,5]=dirty;qaFrameSamples[i,6]=engine.Width*engine.Height;qaFrameSamples[i,7]=Time.frameCount; qaFrameSamples[i,8]=phases.update; qaFrameSamples[i,9]=phases.refresh; qaFrameSamples[i,10]=phases.raster;qaFrameSamples[i,11]=photoProofActive?1:0;qaFrameSamples[i,12]=preparation;qaFrameSamples[i,13]=composition;
    }
    internal string ProofTimings(){
        if(qaFrameSamples==null)return "null";
        var data=new long[qaSampleCount][];
        for(int i=0;i<data.Length;i++){
            data[i]=new long[14]; for(int j=0;j<14;j++)data[i][j]=qaFrameSamples[i,j];
        }
        return JsonSerializer.Serialize(new{frequency=System.Diagnostics.Stopwatch.Frequency,columns=new[]{"interval","render","cpuCopy","uploadCall","uiTotal","dirtyPixels","surfacePixels","hostFrameCount","htmlUpdate","htmlRefresh","htmlRaster","nativePhotoVisible","layerPrepare","photoPhase"},data});
    }
    static int Key(KeyCode k){
        int i=(int)k;
        if(i is >=97 and <=122)return i-32;
        if(i is >=48 and <=57)return i;
        return k switch {KeyCode.Escape=>27,KeyCode.Return=>13,KeyCode.KeypadEnter=>13,KeyCode.Backspace=>8,KeyCode.Delete=>46,KeyCode.Tab=>9,
            KeyCode.Space=>32,KeyCode.LeftArrow=>37,KeyCode.UpArrow=>38,KeyCode.RightArrow=>39,KeyCode.DownArrow=>40,
            KeyCode.Home=>36,KeyCode.End=>35,KeyCode.PageUp=>33,KeyCode.PageDown=>34,KeyCode.Minus=>189,KeyCode.Period=>190,_=>0};
    }
    public void DiscardUnappliedAndDispose(){
        if(disposed)return;
        disposed=true;
        if(texture!=null)UnityEngine.Object.Destroy(texture);
        normalizedWordmark?.Dispose();normalizedWordmark=null;
        if(automaticCatalogQA&&ready)engine?.Eval("window.__previewBake?.cancelWorker();true");
        catalogPhoto?.Dispose();catalogPhoto=null;cachedPhoto?.Dispose();cachedPhoto=null;photoMesh?.Dispose();photoMesh=null;photoAtlas?.Dispose();photoAtlas=null;titleAtlas?.Dispose();titleAtlas=null;engine?.Focus(false);
    }
    // Isolated scripted validation calls the same native pointer backend as a player's click.
    internal bool ProofReady=>ready;
    internal bool ProofInput(Event e) {
        // Isolated fixture sends Unity events through the same translation used by Draw.
        if (!ready||engine==null) return false;
        engine.Focus(true);
        HandleInput(new Rect(0,0,engine.Width/(float)engine.Scale,engine.Height/(float)engine.Scale), e);
        return e.type==EventType.Used;
    }
    internal string ProofEval(string js)=>engine.Eval(js);
    internal void ProofClick(string selector){
        probeInput=true;
        string expression="JSON.stringify((()=>{let e=document.querySelector("+JsonSerializer.Serialize(selector)+");if(!e)return null;let r=e.getBoundingClientRect();return [Math.round(r.x+r.width/2),Math.round(r.y+r.height/2)]})())";
        var a=JsonSerializer.Deserialize<int[]>(engine.Eval(expression));
        if(a==null)throw new InvalidOperationException("Could not click "+selector+"; "+engine.Eval("JSON.stringify({active,scrollY,chapter:document.querySelector('.index[data-d=\"1\"]')?.getAttribute('aria-expanded')})"));
        if(a[0]<0||a[1]<0||a[0]>=engine.Width/engine.Scale||a[1]>=engine.Height/engine.Scale){
            engine.Eval("document.querySelector("+JsonSerializer.Serialize(selector)+").scrollIntoView({block:'nearest'}); ''");
            a=JsonSerializer.Deserialize<int[]>(engine.Eval(expression));
        }
        engine.Pointer(HtmlEngine.PointerEvent.Move,a[0],a[1]);engine.Pointer(HtmlEngine.PointerEvent.Down,a[0],a[1],true);
        engine.Pointer(HtmlEngine.PointerEvent.Up,a[0],a[1],true);needsRead=true;
    }
}