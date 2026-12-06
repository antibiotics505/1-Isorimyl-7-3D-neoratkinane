using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using SettingsPresentation;
using UnityEngine;
using Verse;

namespace RatkinSettingsEntryProof;

// Development-only in-game test renderer. The route has no dependency on it.
internal sealed class DevelopmentHtmlSession : ISettingsPageSession,IAdaptivePageViewport,ISettingsCancelHandler,ISettingsOpeningViewport {
    readonly NamedPipeServerStream pipe;
    readonly Task receiveFrames;
    readonly Process browser; readonly Thread browserSta;
    readonly CancellationTokenSource shuttingDown=new();
    readonly bool ownedChromium;
    readonly bool settingsV107;
    V107NativePhotoMount nativePhoto;
    readonly bool parkedOpening;
    bool openingClaimed,openingActivated,openingProgressClosed;
    (int Width,int Height,float Scale)? replacementViewport;
    double replacementObservedAt;
    const float ViewportSettleSeconds=.12f;
    int openingPaintFrame=-1,openingRevision,openingReported=-1;
    long menuPaintAt,openingUploadedAt,openingActivatedAt;
    string openingToken;
    V107StartupGate openingGate;
    Func<(V107SettingsData Data,string Query,V107NativePhotoMount Photo)> openPreparedData;
    sealed record OpeningCommit(uint Sequence,V107StartupSignal Flags);
    OpeningCommit openingCommit;
    WebPhotoAperture latestPhoto;
    sealed record PhotoControl(int Revision,WebPhotoAperture Aperture);
    PhotoControl receivedPhotoControl;
    int photoControlIntent;
    readonly string frameTraceRoot=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"
        ?Environment.GetEnvironmentVariable("RATKIN_V107_EVIDENCE"):null;
    readonly string pipeName;
    readonly System.Collections.Concurrent.ConcurrentQueue<(uint seq,int revision,long at)> rxTrace=new();
    readonly System.Collections.Generic.List<(long seq,long at,int frame,bool uploaded)> takeTrace=new();
    readonly System.Collections.Generic.List<(long seq,long at,int frame)> drawTrace=new();
    readonly System.Collections.Concurrent.ConcurrentQueue<(int revision,int intent,long at,bool accepted,long layout)> photoTrace=new();
    readonly System.Collections.Generic.List<(long layout,int revision,long at,int frame)> mountTrace=new();
    long drawnTextureSequence,openingRevealDrawnSequence;
    int openingRevealDrawAck;
    int nextDirectoryFrame, paintedDirectoryFrame;
    // The stamp shares the markup's actual captured frame and lies entirely in the rounded mask.
    internal static int DirectoryFrameStamp(byte[] bgra,int width,int height,float scale){
        int first=(int)scale, second=(int)(3*scale);
        if(second>=width||first>=height)return 0;
        int magic=(first*width+first)*4, data=(first*width+second)*4;
        if(bgra[magic]!=0xb9||bgra[magic+1]!=0x27||bgra[magic+2]!=0xf3||bgra[magic+3]!=255||bgra[data+3]!=255)return 0;
        return (bgra[data+2]<<16)|(bgra[data+1]<<8)|bgra[data];
    }
    long traceMountedLayout=-1;
    int traceMountedRevision=-1;
    internal static bool PhotoControlIsCurrent(int revision,int epoch,int intent,int previous,bool apertureMatches)
        =>revision==epoch&&intent>previous&&apertureMatches;
    readonly Channel<byte[]> outgoing=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(128){SingleReader=true});
    Func<string> readSettings;
    Func<string,string> applySettings;
    Action<string> settingsCommand;
    Func<string> readCacheState;
    readonly Func<Rect,int,bool> startupCover;
    bool coverPainted;
    readonly Action releaseCover; readonly bool reducedMotion; readonly Func<bool> coverHoldingPointer;
    double coverReady=-1;byte[] openingSource,openingMask;
    readonly long[] coverDurations=Environment.GetEnvironmentVariable("RATKIN_STARTUP_TIMING_QA")=="1"?new long[480]:null;
    int coverSamples;
    bool cacheVisible;
    float nextCachePoll;
    string lastCacheSnapshot;
    readonly Channel<byte[]> incomingSettings=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(8){SingleReader=true,SingleWriter=true});
    int lastReviewRevision;
    readonly TaskCompletionSource connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly System.Collections.Generic.HashSet<KeyCode> heldGuestKeys=new();
    bool pointerReleaseOutside;
    Rect paintedRect;bool hasPaintedRect,pointerDown,probePointer;
    sealed class SurfaceEpoch {
        internal readonly int Revision,Width,Height; internal readonly float Scale;
        internal readonly ExactFrameBufferPool Pool;
        internal readonly LatestHtmlFrameQueue Frames;
        internal readonly long Owner;
        readonly long[] directoryFrames=new long[128];
        internal void RememberDirectoryFrame(uint sequence,int token){
            Volatile.Write(ref directoryFrames[sequence%128],((long)sequence<<24)|(uint)token);
        }
        internal int DirectoryFrame(long sequence){
            long entry=Volatile.Read(ref directoryFrames[sequence%128]);
            return entry>>24==sequence?(int)(entry&0xffffff):0;
        }
        internal SurfaceEpoch(int revision,int width,int height,float scale){
            Revision=revision;Width=width;Height=height;Scale=scale;
            Pool=new ExactFrameBufferPool(checked(width*height*4));
            Frames=new LatestHtmlFrameQueue(retire:Pool.Return);Owner=Frames.Begin();
        }
        internal void End()=>Frames.End(Owner);
    }
    SurfaceEpoch receiveEpoch,displayEpoch;
    sealed record ViewportRequest(int Revision,int Width,int Height,float Scale);
    ViewportRequest inFlight;
    int nextViewportRevision;
    bool viewportChanging,hostSettling,adaptiveViewportBounds,retainingViewport; int observedW,observedH; float observedScale,measureChangedAt;
    readonly HtmlFramePresenter presenter=new();
    readonly byte[] openingPoster, openingPosterAlternate;
    bool alternatePosterDrawn;
    HtmlFramePresenter openingPosterPresenter,retainedPoster;
    long firstPosterPresent;
    PosterFocusPress posterPress;
    bool resizeProof; int hostW,hostH; float hostScale;
    readonly string output,locale;
    readonly int width,height;
    readonly float scale;
    bool disposed, reported, closeRequested;
    int uploaded, painted, browserClose;
    readonly long[] qaPresentTicks=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"?new long[1200]:null;
    readonly double[] qaUploadMs=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"?new double[1200]:null;
    int qaPresented;
    Action<Rect,byte[],int,int,int> stageProof;
    Action afterDrawProof;
    bool pixelProofActive;
    readonly (long rx,long ready)[] qaReceive=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"?new (long,long)[1201]:null;
    readonly (long seq,long take,long draw)[] qaStages=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"?new (long,long,long)[1200]:null;
    Vector2 lastPointer=new(float.NaN,float.NaN);
    string lastFault;
    readonly long startupBegun=Stopwatch.GetTimestamp();
    long openRequest=SettingsEntryRoute.OpenRequestTicks;
    static int processOpens;
    readonly int openOrdinal=Interlocked.Increment(ref processOpens);
    long firstRepaint,pipeConnected,firstTexture,firstPresent,inputAvailable;
    static readonly TimeSpan FirstFrameDeadline=TimeSpan.FromSeconds(12);

    // A v107 renderer connects after building its WGC capture session. A peer that
    // reached that stage before the deadline can finish delivering its first frame.
    // A stalled or missing renderer keeps the original deadline.
    internal static bool FirstOpeningFrameExpired(long start,long connected,long now,bool havePoster){
        if(Stopwatch.GetElapsedTime(start,now)<=FirstFrameDeadline)return false;
        if(!havePoster||connected==0||connected>now||
           (connected>=start&&Stopwatch.GetElapsedTime(start,connected)>FirstFrameDeadline))return true;
        return Stopwatch.GetElapsedTime(connected,now)>TimeSpan.FromSeconds(2);
    }
    public Vector2 Size=>new(width+36,height+36);
    internal DevelopmentHtmlSession(string engine,string app,string content,string profile,string run,
        int width,int height,float scale,Func<string> readSettings=null,Func<string,string> applySettings=null,
        Action<string> settingsCommand=null,string options="",Func<string> readCacheState=null,string locale="zh-CN",Func<Rect,int,bool> startupCover=null,Action releaseCover=null,bool reducedMotion=false,Func<bool> coverHoldingPointer=null,string v107RendererDirectory=null,V107NativePhotoMount nativePhoto=null,bool parkedOpening=false){
        this.parkedOpening=parkedOpening;
        if(parkedOpening)openRequest=0;
        this.nativePhoto=nativePhoto;
        settingsV107=v107RendererDirectory!=null;
        ownedChromium=settingsV107||Environment.GetEnvironmentVariable("RATKIN_HTML_WGC")=="1";
        this.startupCover=startupCover;this.releaseCover=releaseCover;this.reducedMotion=reducedMotion;this.coverHoldingPointer=coverHoldingPointer;
        this.readSettings=readSettings;this.applySettings=applySettings;this.settingsCommand=settingsCommand;this.readCacheState=readCacheState;
        this.width=width;this.height=height;this.scale=scale;this.output=run;this.locale=locale;hostW=observedW=UI.screenWidth;hostH=observedH=UI.screenHeight;hostScale=observedScale=scale;resizeProof=Environment.GetEnvironmentVariable("RATKIN_WGC_REAL_RESIZE_QA")=="1";
        byte[] initialState=null;
        if(ownedChromium&&readSettings!=null){
            var snapshot=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(readSettings());
            if(snapshot.ValueKind!=System.Text.Json.JsonValueKind.Object)throw new InvalidDataException("Invalid initial settings snapshot");
            initialState=System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new{type="settingsSync",state=snapshot})+"\n");
        }
        receiveEpoch=new SurfaceEpoch(0,(int)Math.Round(width*scale),(int)Math.Round(height*scale),scale);
        if(parkedOpening&&settingsV107){
            openingPoster=V107OpeningPoster.Read(v107RendererDirectory,locale,receiveEpoch.Width,receiveEpoch.Height,scale);
            if(openingPoster!=null&&!reducedMotion)
                openingPosterAlternate=V107OpeningPoster.Read(v107RendererDirectory,locale,receiveEpoch.Width,receiveEpoch.Height,scale,alternate:true);
        }
        pipeName="ratkin-ui-"+Guid.NewGuid().ToString("N");
        pipe=new(pipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        try {
            if(settingsV107){
                browserSta=LocalRendererAssembly.Start(v107RendererDirectory,content,profile,
                    receiveEpoch.Width,receiveEpoch.Height,scale,pipeName,options,locale,true,
                    shuttingDown.Token,e=>Interlocked.Exchange(ref lastFault,e.ToString()),
                    parkedOpening?(()=>Volatile.Read(ref this.nativePhoto)?.TakePublished()):
                        nativePhoto==null?null:nativePhoto.TakePublished);
            }else{
                var info=new ProcessStartInfo(engine){UseShellExecute=false,CreateNoWindow=true};
                if(Environment.GetEnvironmentVariable("RATKIN_HTML_WGC")=="1"){
                    info.Environment["RATKIN_WGC_PIPE"]=pipeName;
                    if(readSettings!=null)info.Environment["RATKIN_WGC_HAS_SETTINGS"]="1";
                    info.Environment["RATKIN_WGC_OPTIONS"]=options;
                    info.Environment["RATKIN_WGC_LOCALE"]=locale;
                    foreach(string s in new[]{"-NoProfile","-STA","-File",app,"-Output",profile,"-Content",content,
                        "-Width",((int)Math.Round(width*scale)).ToString(),"-Height",((int)Math.Round(height*scale)).ToString(),
                        "-Scale",scale.ToString(System.Globalization.CultureInfo.InvariantCulture)})
                       info.ArgumentList.Add(s);
                }else
                    foreach(string s in new[]{app,content,locale,width.ToString(),height.ToString(),scale.ToString(System.Globalization.CultureInfo.InvariantCulture),pipeName,"--user-data-dir="+profile})info.ArgumentList.Add(s);
                bool bundled=File.Exists(Path.Combine(Path.GetFullPath(content),"..","portable-content.json"));
                bool ownWorker=ownedChromium&&(bundled||Environment.GetEnvironmentVariable("RATKIN_WGC_LOCAL_STA_QA")=="1");
                if(ownWorker){
                    string lib=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(app))!,"lib");
                    browserSta=LocalRendererAssembly.Start(lib,content,profile,
                        (int)Math.Round(width*scale),(int)Math.Round(height*scale),scale,pipeName,options,locale,readSettings!=null,
                        shuttingDown.Token,e=>Interlocked.Exchange(ref lastFault,e.ToString()));
                } else browser=Process.Start(info)??throw new InvalidOperationException("Browser host process missing");
            }
            if(initialState!=null)outgoing.Writer.TryWrite(initialState);
            receiveFrames=ReadFrames();if(ownedChromium)_=WriteInput();
        }catch{shuttingDown.Cancel();pipe.Dispose();shuttingDown.Dispose();throw;}
    }
    internal bool PreparedOpeningReady=>openingUploadedAt!=0;
    internal bool PreparedOpeningFailed=>disposed||Volatile.Read(ref lastFault)!=null||
        (!PreparedOpeningReady&&FirstOpeningFrameExpired(startupBegun,Volatile.Read(ref pipeConnected),Stopwatch.GetTimestamp(),openingPoster!=null));
    internal void MarkMenuPresented(long ticks)=>menuPaintAt=ticks;

    internal void UploadPreparedOpening(){
        if(!parkedOpening||disposed||PreparedOpeningReady)return;
        var epoch=Volatile.Read(ref receiveEpoch);
        if(epoch.Frames.Take(epoch.Owner) is not {} frame)return;
        try{
            if(!presenter.Present(frame.Sequence,frame.Width,frame.Height,frame.Rgba))return;
            uploaded++;displayEpoch=epoch;openingUploadedAt=Stopwatch.GetTimestamp();
        }catch(Exception error){
            Interlocked.Exchange(ref lastFault,error.Message);
        }finally{epoch.Pool.Return(frame.Rgba);}
    }

    internal void ClaimOpening(Func<(V107SettingsData Data,string Query,V107NativePhotoMount Photo)> prepare,bool expectsPhoto){
        if(!parkedOpening||openingClaimed)throw new InvalidOperationException("Invalid opening page claim");
        openingClaimed=true;openRequest=SettingsEntryRoute.OpenRequestTicks;
        openingGate=new(openRequest,expectsPhoto);openingToken=Guid.NewGuid().ToString("N");
        openPreparedData=prepare;
    }
    void StartPreparedSettings(){
        if(!openingGate.Begin(openRequest,Time.frameCount))return;
        openingActivated=true;openingActivatedAt=Stopwatch.GetTimestamp();
        openingGate.Record(openRequest,V107StartupSignal.HostInitialized|V107StartupSignal.RequiredAssets);
        SendOpeningProgress();
        var activated=openPreparedData();openPreparedData=null;
        var data=activated.Data;Volatile.Write(ref nativePhoto,activated.Photo);
        readSettings=data.Snapshot;applySettings=data.Apply;settingsCommand=data.Command;readCacheState=data.CacheState;
        var snapshot=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(readSettings());
        if(snapshot.ValueKind!=System.Text.Json.JsonValueKind.Object)throw new InvalidDataException("Invalid initial settings snapshot");
        var scenes=activated.Photo?.SceneKeys??Array.Empty<string>();
        Send(new{type="openingActivate",query=activated.Query+"&hostOpening=1",state=snapshot,scenes});
    }
    void SendOpeningProgress(){
        if(openingProgressClosed||openingReported==openingGate.Completed&&openingGate.Outcome==V107StartupOutcome.Loading)return;
        string outcome=openingGate.Outcome switch{
            V107StartupOutcome.Ready=>"ready",
            V107StartupOutcome.ReadyWithoutPreview=>"fallback",
            _=>"loading"
        };
        openingProgressClosed=outcome!="loading";openingReported=openingGate.Completed;
        long visualClock=firstPosterPresent!=0&&openingPosterAlternate!=null?firstPosterPresent:firstPresent;
        double age=visualClock==0?0:Stopwatch.GetElapsedTime(visualClock).TotalMilliseconds;
        Send(new{type="openingProgress",entryMenu=Verse.Current.ProgramState==Verse.ProgramState.Entry,progress=new{ticket=openingToken,revision=++openingRevision,
             completed=openingReported,total=openingGate.Total,visibleAgeMs=age,visualClock,outcome}});
    }
    async Task ReadFrames(){
        var cancellation=shuttingDown.Token;
        try {
            await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
            Volatile.Write(ref pipeConnected,Stopwatch.GetTimestamp());connected.TrySetResult();
            byte[] header = new byte[16];
            var epoch=Volatile.Read(ref receiveEpoch);var physicalW=epoch.Width;
            OpeningCommit pendingCommit=null;
            var physicalH=epoch.Height;
            var raw=new byte[checked(physicalW*physicalH*4)];
            while(!cancellation.IsCancellationRequested){
                await pipe.ReadExactlyAsync(header,cancellation).ConfigureAwait(false);
                var signature=BinaryPrimitives.ReadUInt32LittleEndian(header);
                if(signature==0x534f4c43){Interlocked.Exchange(ref browserClose,1);return;}
                if(nativePhoto!=null&&signature==0x31545056){
                    int bytes=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
                    if(bytes<4||bytes>512)throw new InvalidDataException("Invalid photo aperture size");
                    var geometry=new byte[bytes];
                    await pipe.ReadExactlyAsync(geometry,cancellation).ConfigureAwait(false);
                    var aperture=WebPhotoAperture.Read(geometry);
                    int revision=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
                    int intent=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12));
                    bool accepted=PhotoControlIsCurrent(revision,epoch.Revision,intent,photoControlIntent,
                        aperture==null||aperture.ViewportRevision==revision);
                    if(accepted){
                        photoControlIntent=intent;Volatile.Write(ref latestPhoto,aperture);
                        Volatile.Write(ref receivedPhotoControl,new PhotoControl(revision,aperture));
                    }
                    if(frameTraceRoot!=null)photoTrace.Enqueue((revision,intent,Stopwatch.GetTimestamp(),accepted,aperture?.Layout??0));
                    continue;
                }
                if(ownedChromium&&signature==0x455a4953){
                    var expected=Volatile.Read(ref inFlight);
                    int rev=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4)),pw=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8)),ph=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12));
                    if(expected==null||rev!=expected.Revision||pw!=expected.Width||ph!=expected.Height||rev<=epoch.Revision)
                        throw new InvalidDataException("Unexpected viewport receipt");
                    var replacement=new SurfaceEpoch(rev,pw,ph,expected.Scale);
                    raw=new byte[checked(pw*ph*4)];physicalW=pw;physicalH=ph;
                    Volatile.Write(ref latestPhoto,null);
                    epoch.End();epoch=replacement;Volatile.Write(ref receiveEpoch,epoch);
                    if(cancellation.IsCancellationRequested){epoch.End();return;}
                    continue;
                }
                if(ownedChromium&&signature==0x444e4d43){
                    int size=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
                    if(size<2||size>8192)throw new InvalidDataException("Invalid Chromium settings message");
                    var payload=new byte[size];
                    await pipe.ReadExactlyAsync(payload,cancellation).ConfigureAwait(false);
                    if(!incomingSettings.Writer.TryWrite(payload)){
                        if(Volatile.Read(ref disposed))return;
                        throw new InvalidDataException("Too many pending guest settings requests");
                    }
                    continue;
                }
                if(parkedOpening&&signature==0x3152564E){
                    Volatile.Write(ref openingRevealDrawAck,BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4))==1?1:0);
                    continue;
                }
                if(parkedOpening&&signature==0x31524453){
                    uint sequence=BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
                    var flags=(V107StartupSignal)BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
                    const V107StartupSignal ready=V107StartupSignal.SettingsBound|V107StartupSignal.TargetFrame;
                    if(sequence==0||(flags&ready)!=ready||(flags&~(ready|V107StartupSignal.PreviewPresented))!=0)
                        throw new InvalidDataException("Invalid opening readiness");
                    pendingCommit=new(sequence,flags);
                    continue;
                }
                if(signature!=0x4b544152||
                  BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8))!=physicalW||
                  BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12))!=physicalH)
                    throw new InvalidDataException("Offscreen frame dimensions or signature");
                await pipe.ReadExactlyAsync(raw,cancellation).ConfigureAwait(false);
                if(firstTexture==0)Volatile.Write(ref firstTexture,Stopwatch.GetTimestamp());
                uint seq=BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
                long rx=qaReceive!=null?Stopwatch.GetTimestamp():0;
                if(frameTraceRoot!=null)rxTrace.Enqueue((seq,epoch.Revision,rx));
                if(pendingCommit!=null){
                    if(pendingCommit.Sequence!=seq)throw new InvalidDataException("Opening receipt must match its capture");
                    Volatile.Write(ref openingCommit,pendingCommit);pendingCommit=null;
                }
                var rgba=epoch.Pool.Rent();
                if(rgba==null)continue; // Latest buffer wins; never grow memory or stall the browser.
                bool transferred=false;
                try{
                    BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(raw,rgba,physicalW,physicalH,true);
                    if(parkedOpening){
                        epoch.RememberDirectoryFrame(seq,DirectoryFrameStamp(raw,physicalW,physicalH,epoch.Scale));
                        V107OpeningCorners.Apply(rgba,physicalW,physicalH,epoch.Scale);
                    }
                    if(qaReceive!=null&&seq>0&&seq<qaReceive.Length)qaReceive[seq]=(rx,Stopwatch.GetTimestamp());
                    transferred=epoch.Frames.Submit(new(epoch.Owner,seq,physicalW,physicalH,rgba));
                }finally{if(!transferred)epoch.Pool.Return(rgba);}
            }
        } catch(Exception e){if(!cancellation.IsCancellationRequested)Interlocked.Exchange(ref lastFault,e.ToString());}
    }
    public bool Cancel(){
        if(disposed||!ownedChromium||!hasPaintedRect||RetainForLiveViewport())return true;
        if(Volatile.Read(ref browserClose)!=0){HandleSettingsRequests(closing:true);return true;}
        if(receiveFrames.IsCompleted)return true;
        // The authored page knows whether its number field or its details card owns Escape.
        if(Send(new{type="keyDown",key="Escape",vk=27,mods=0,text=""}))heldGuestKeys.Add(KeyCode.Escape);
        return false;
    }
    public bool Draw(Rect rect){
        var e=Event.current;
        if(e==null||disposed)return false;
        // A new physical press cannot finish a gesture whose release the host never delivered.
        if(posterPress!=null&&(!posterPress.Held||e.type==EventType.MouseDown&&e.button==0))EndPosterPress();
        if(e.type==EventType.Repaint&&firstRepaint==0)firstRepaint=Stopwatch.GetTimestamp();
        if(Volatile.Read(ref browserClose)!=0){HandleSettingsRequests(closing:true);return true;}
        if(replacementViewport.HasValue){
            DrawLastPoster(rect);
            return ConsumeResizeInput(e);
        }
        if(RetainForLiveViewport()&&e.type!=EventType.Repaint)return ConsumeResizeInput(e);
        if(openingClaimed&&e.type==EventType.Repaint&&openingPaintFrame>=0&&!openingActivated&&Time.frameCount>openingPaintFrame){
            try{StartPreparedSettings();}
            catch(Exception error){openingGate.Fail(openRequest);Interlocked.Exchange(ref lastFault,error.Message);return true;}
        }
        bool opening=ownedChromium&&(!hasPaintedRect||openingClaimed&&!openingProgressClosed);
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape&&(opening||ownedChromium&&receiveFrames.IsCompleted)){
            e.Use();return Cancel();
        }
        if(opening){
            string startupFault=Volatile.Read(ref lastFault);
            if(startupFault!=null||(displayEpoch==null&&FirstOpeningFrameExpired(openRequest==0?startupBegun:openRequest,Volatile.Read(ref pipeConnected),Stopwatch.GetTimestamp(),openingPoster!=null))){
                startupFault??="No settings frame received before startup deadline";
                Log.Warning("[Ratkin settings] Authored UI could not start: "+startupFault);
                Messages.Message("The settings page could not open. No changes were saved.",RimWorld.MessageTypeDefOf.RejectInput,false);
                try{File.WriteAllText(Path.Combine(output,"html-failure.txt"),startupFault);}catch(IOException){}
                return true;
            }
        }
        if(!retainingViewport&&(!ownedChromium||hasPaintedRect)){HandleSettingsRequests();PollCacheState();}
        float paintScale=ownedChromium?Math.Max(.5f,Prefs.UIScale):scale;
        var area=new Rect(rect.x,rect.y,MathF.Round(width*scale)/paintScale,MathF.Round(height*scale)/paintScale);
        var posterViewport=Volatile.Read(ref receiveEpoch);
        bool exactPosterSize=openingPoster!=null&&posterViewport.Revision==0&&
            V107OpeningPoster.Matches(posterViewport.Width,posterViewport.Height,posterViewport.Scale,
                ViewportPixels(UI.screenWidth,UI.screenHeight,paintScale),paintScale);
        if(exactPosterSize&&firstPosterPresent!=0&&displayEpoch==null&&openingClaimed&&e.type==EventType.MouseDown&&e.button==0&&
            V107OpeningPoster.CloseBounds(area).Contains(e.mousePosition)){
            posterPress=PosterFocusPress.Begin();e.Use();return false;
        }
        if(posterPress!=null&&e.type==EventType.MouseUp&&e.button==0){
            bool close=posterPress.Held&&exactPosterSize&&V107OpeningPoster.CloseBounds(area).Contains(e.mousePosition);
            EndPosterPress();e.Use();return close;
        }
        long coverStart=coverDurations!=null&&e.type==EventType.Repaint&&!hasPaintedRect?Stopwatch.GetTimestamp():0;
        if(startupCover!=null&&!hasPaintedRect){
            int completed=coverReady>=0?4:Volatile.Read(ref firstTexture)!=0?3:Volatile.Read(ref pipeConnected)!=0?2:1;
            if(startupCover(area,completed))return true;
            if(e.type==EventType.Repaint&&!coverPainted){coverPainted=true;SampleCover(coverStart);return false;}
        }
        if(e.type==EventType.Repaint){
            bool fresh=false;
            double uploadMs=0;
            long seq=0,take=0;
            PixelQuad Quad(){
                PixelPoint At(float x,float y){var p=GUIUtility.GUIToScreenPoint(new Vector2(x,y));return new(p.x,p.y);}
                return new(At(area.xMin,area.yMin),At(area.xMax,area.yMin),At(area.xMin,area.yMax),At(area.xMax,area.yMax));
            }
            void SnapArea(){
                // Align the content origin to a device pixel; do not resize the page.
                var deviceOrigin=Quad().TopLeft;
                area.x+=(float)((Math.Round(deviceOrigin.X)-deviceOrigin.X)/paintScale);
                area.y+=(float)((Math.Round(deviceOrigin.Y)-deviceOrigin.Y)/paintScale);
            }
            void SetAreaSize(int pixelWidth,int pixelHeight){
                area.width=pixelWidth/paintScale;
                area.height=pixelHeight/paintScale;
                if(adaptiveViewportBounds){
                    area.x=rect.x+Math.Max(0,(rect.width-area.width)/2);
                    area.y=rect.y+Math.Max(0,(rect.height-area.height)/2);
                    SnapArea();
                }
            }
            SnapArea();
            var q=Quad();
            var epoch=Volatile.Read(ref receiveEpoch);
            var posterAge=firstPosterPresent==0?0:Stopwatch.GetElapsedTime(firstPosterPresent).TotalMilliseconds;
            var posterBeat=V107OpeningPoster.BeatElapsed(posterAge);
            // The parked browser frame is beat A. Hold it until the native poster is also
            // on A, with enough time to send the existing browser its shared clock.
            bool awaitMatchingBeat=openingPosterAlternate!=null&&openingClaimed&&displayEpoch==null&&
                exactPosterSize&&firstPosterPresent!=0&&posterBeat>=375;
            if(!awaitMatchingBeat&&epoch.Frames.Take(epoch.Owner) is {} frame){
                // Keep drawing the last complete surface when the capture was superseded.
                if(!ReferenceEquals(epoch,Volatile.Read(ref receiveEpoch))||
                   !CanPresentViewport(epoch,UI.screenWidth,UI.screenHeight,paintScale)){
                    epoch.Pool.Return(frame.Rgba);
                }else{
                    SetAreaSize(frame.Width,frame.Height);q=Quad();
                    long started=qaUploadMs!=null?Stopwatch.GetTimestamp():0;
                    seq=frame.Sequence;take=started;
                    try{
                        if(pixelProofActive)
                            stageProof?.Invoke(area,frame.Rgba,frame.Width,frame.Height,checked((int)seq));
                        if(startupCover!=null&&!hasPaintedRect){
                            if(openingSource==null||openingSource.Length!=frame.Rgba.Length){
                                openingSource=new byte[frame.Rgba.Length];openingMask=new byte[frame.Rgba.Length];
                            }
                            Buffer.BlockCopy(frame.Rgba,0,openingSource,0,frame.Rgba.Length);
                            displayEpoch=epoch;fresh=true;
                        }else if(presenter.Present(frame.Sequence,frame.Width,frame.Height,frame.Rgba)){uploaded++;fresh=true;displayEpoch=epoch;}
                    }
                    catch(Exception ex){Interlocked.Exchange(ref lastFault,ex.ToString());throw;}
                    finally{epoch.Pool.Return(frame.Rgba);if(started!=0)uploadMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;}
                    if(fresh){
                        drawnTextureSequence=seq;
                        nextDirectoryFrame=epoch.DirectoryFrame(seq);
                    }
                    if(frameTraceRoot!=null)takeTrace.Add((seq,take,Time.frameCount,fresh));
                }
            }
            // The real WebView frame always wins. This authored raster only fills the time before it arrives.
            if(displayEpoch==null&&openingClaimed&&exactPosterSize){
                if(openingPosterPresenter==null){
                    openingPosterPresenter=new();
                    if(!openingPosterPresenter.Present(1,posterViewport.Width,posterViewport.Height,openingPoster)){
                        openingPosterPresenter.Dispose();openingPosterPresenter=null;
                    }
                }
                bool useAlternate=openingPosterAlternate!=null&&posterBeat>=500;
                if(openingPosterPresenter!=null&&useAlternate!=alternatePosterDrawn){
                    openingPosterPresenter.UpdatePixels(posterViewport.Width,posterViewport.Height,useAlternate?openingPosterAlternate:openingPoster);
                    alternatePosterDrawn=useAlternate;
                }
                if(openingPosterPresenter?.Draw(area,q)==true){
                    if(firstPosterPresent==0)firstPosterPresent=Stopwatch.GetTimestamp();
                    retainedPoster?.Dispose();retainedPoster=null;
                }else DrawLastPoster(rect);
                return false;
            }
            if(retainingViewport&&!CurrentViewportReady(paintScale)){
                presenter.DrawRetained(rect);
                return false;
            }
            if(displayEpoch!=null){SetAreaSize(displayEpoch.Width,displayEpoch.Height);q=Quad();}
            if(pixelProofActive&&Environment.GetEnvironmentVariable("RATKIN_WGC_ALPHA_QA")=="1")
                Widgets.DrawBoxSolid(area,new Color32(25,105,159,255));
            bool revealComplete=true;
            if(openingSource!=null&&startupCover!=null&&!hasPaintedRect){
                if(coverReady<0)coverReady=Time.realtimeSinceStartupAsDouble;
                var phase=reducedMotion?1:Math.Clamp((Time.realtimeSinceStartupAsDouble-coverReady-.37)/.59,0,1);
                revealComplete=phase>=1;
                if(phase==0){SampleCover(coverStart);return false;}
                if(!revealComplete)OpeningReveal.Apply(openingSource,openingMask,displayEpoch.Width,displayEpoch.Height,paintScale,phase);
                presenter.UpdatePixels(displayEpoch.Width,displayEpoch.Height,revealComplete?openingSource:openingMask);
                uploaded++;
            }
            if(presenter.Draw(area,q)){
                retainingViewport=false;
                retainedPoster?.Dispose();retainedPoster=null;
                if(Volatile.Read(ref openingRevealDrawAck)!=0&&drawnTextureSequence>openingRevealDrawnSequence){
                    openingRevealDrawnSequence=drawnTextureSequence;
                    Send(new{type="openingSurfacePresented",sequence=drawnTextureSequence});
                }openingPosterPresenter?.Dispose();openingPosterPresenter=null;
                paintedDirectoryFrame=nextDirectoryFrame;
                if(frameTraceRoot!=null)drawTrace.Add((drawnTextureSequence,Stopwatch.GetTimestamp(),Time.frameCount));
                if(firstPresent==0){
                    firstPresent=Stopwatch.GetTimestamp();
                    if(openingClaimed){
                        openingPaintFrame=Time.frameCount;openingGate.Paint(openRequest,openingPaintFrame);
                        if(openingUploadedAt==0)openingUploadedAt=firstPresent;
                    }
                }
                if(openingActivated&&!openingProgressClosed){
                    var receipt=Volatile.Read(ref openingCommit);
                    // An upload can wait across repaints for an exact pixel mount.
                    if(receipt!=null&&receipt.Sequence==drawnTextureSequence)openingGate.Record(openRequest,receipt.Flags);
                    if(openingGate.Outcome==V107StartupOutcome.Loading&&openingGate.Completed>=3&&
                       (nativePhoto==null||Stopwatch.GetElapsedTime(openingActivatedAt).TotalSeconds>=9))
                        openingGate.Record(openRequest,V107StartupSignal.PreviewUnavailable);
                    SendOpeningProgress();
                }
                painted++;paintedRect=area;hasPaintedRect=revealComplete&&coverHoldingPointer?.Invoke()!=true;
                if(hasPaintedRect&&openingSource!=null){openingSource=openingMask=null;releaseCover?.Invoke();}
                var requested=Volatile.Read(ref inFlight);
                if(requested!=null&&requested.Revision==displayEpoch.Revision){
                    Volatile.Write(ref inFlight,null);viewportChanging=false;if(Math.Abs(requested.Scale-paintScale)>.001f)hostSettling=true;
                    if(resizeProof)File.WriteAllText(Path.Combine(output,$"resize-paint-{requested.Revision}.json"),
                        System.Text.Json.JsonSerializer.Serialize(new{revision=requested.Revision,requested.Width,requested.Height,seq,scale=paintScale,viewScale=requested.Scale,q}));
                }
                var photoControl=Volatile.Read(ref receivedPhotoControl);
                // No aperture message for this epoch yet is a viewport handoff, not a request to hide.
                if(nativePhoto!=null&&displayEpoch!=null&&photoControl?.Revision==displayEpoch.Revision){
                    var aperture=photoControl.Aperture;
                    nativePhoto.Update(aperture,displayEpoch.Revision,displayEpoch.Width,displayEpoch.Height);
                    if(frameTraceRoot!=null){
                        long layout=aperture?.Layout??0;
                        if(layout!=traceMountedLayout||displayEpoch.Revision!=traceMountedRevision){
                            traceMountedLayout=layout;traceMountedRevision=displayEpoch.Revision;
                            mountTrace.Add((layout,displayEpoch.Revision,Stopwatch.GetTimestamp(),Time.frameCount));
                        }
                    }
                }
                if(fresh&&pixelProofActive)afterDrawProof?.Invoke();
                if(fresh&&qaPresentTicks!=null&&qaPresented<qaPresentTicks.Length){
                    qaPresentTicks[qaPresented]=Stopwatch.GetTimestamp();
                    qaStages[qaPresented]=(seq,take,qaPresentTicks[qaPresented]);
                    qaUploadMs[qaPresented++]=uploadMs;
                }
            }else if(retainingViewport){
                presenter.DrawRetained(rect);
                return false;
            }else DrawLastPoster(rect);
            SampleCover(coverStart);
            if(!reported&&hasPaintedRect&&painted>=(ownedChromium?2:7)&&uploaded>0){
                reported=true;
                File.WriteAllText(Path.Combine(output,"html-mount.json"),System.Text.Json.JsonSerializer.Serialize(new{uploaded,painted,scale,q}));
            }
            if(!reported&&lastFault!=null)File.WriteAllText(Path.Combine(output,"html-failure.txt"),lastFault);
        }
        if(ownedChromium){
            if(hasPaintedRect&&(viewportChanging||hostSettling)&&e.type is EventType.MouseUp or EventType.KeyUp)
                return ConsumeResizeInput(e);
            if(settingsV107&&hasPaintedRect&&(viewportChanging||hostSettling)&&e.type==EventType.ScrollWheel)
                e.Use();
            if(hasPaintedRect&&!viewportChanging&&!hostSettling&&(!probePointer||e.type!=EventType.Repaint)){
                if(inputAvailable==0){
                    inputAvailable=Stopwatch.GetTimestamp();
                    if(coverDurations!=null)WriteOpenTimings();
                }
                RouteChromiumInput(e,paintedRect);
            }
            return false;
        }
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){closeRequested=true;e.Use();}
        if(!closeRequested&&area.Contains(e.mousePosition)&&e.type is EventType.MouseMove or EventType.MouseDown or EventType.MouseUp){
            string kind=e.type==EventType.MouseMove?"mouseMove":e.type==EventType.MouseDown?"mouseDown":"mouseUp";
            if(e.type!=EventType.MouseMove||lastPointer!=e.mousePosition){
                lastPointer=e.mousePosition;
                Send(new{type=kind,x=(int)(e.mousePosition.x-area.x),y=(int)(e.mousePosition.y-area.y)});
            }
            if(e.type!=EventType.MouseMove)e.Use();
        }
        return closeRequested;
    }


    void DrawLastPoster(Rect rect){
        (firstPosterPresent!=0?openingPosterPresenter:retainedPoster)?.DrawRetained(rect);
    }

    bool MatchesOpening((int Width,int Height) live,float actualScale)=>
        live==(width,height)&&Math.Abs(actualScale-scale)<=.001f;

    public bool TryFitOpening(out Rect bounds,out bool reopen){
        bounds=default;reopen=false;
        if(!openingClaimed||firstPresent!=0||disposed||Volatile.Read(ref browserClose)!=0)return false;
        float actualScale=Math.Clamp(Prefs.UIScale,.5f,3f);
        var live=V107OpeningViewport.LogicalSize(UI.screenWidth,UI.screenHeight,actualScale);
        bool matches=MatchesOpening(live,actualScale);
        if(matches&&!replacementViewport.HasValue)return false;
        bounds=new Rect((UI.screenWidth-live.Width-36)*.5f,(UI.screenHeight-live.Height-36)*.5f,
            live.Width+36,live.Height+36);
        if(matches){
            replacementViewport=null;
            return true;
        }
        // A parked producer may emit just one opening frame. Start a matching page
        // before dispatching another draw, including when that frame is already uploaded.
        double now=Time.realtimeSinceStartupAsDouble;
        var target=(live.Width,live.Height,actualScale);
        if(replacementViewport!=target){
            replacementViewport=target;replacementObservedAt=now;
        }else reopen=Event.current?.type==EventType.Repaint&&now-replacementObservedAt>=ViewportSettleSeconds;
        return true;
    }

    public void RetireForViewport(ISettingsPageSession next){
        if(next is DevelopmentHtmlSession replacement){
            if(firstPosterPresent!=0&&openingPosterPresenter!=null){
                replacement.retainedPoster=openingPosterPresenter;
                openingPosterPresenter=null;
            }else{
                replacement.retainedPoster=retainedPoster;
                retainedPoster=null;
            }
        }
        DisposeSession(writeDiagnostics:false);
    }

    public bool TryReadWindowBounds(Rect current,out Rect desired){
        desired=current;
        adaptiveViewportBounds=false;
        if(!ownedChromium||ShowResizeProbe||replacementViewport.HasValue||displayEpoch==null)return false;
        bool fitLive=RetainForLiveViewport();
        bool repaint=Event.current?.type==EventType.Repaint;
        if(!repaint&&!fitLive)return false;
        int w=UI.screenWidth,h=UI.screenHeight;
        float actualScale=Math.Clamp(Prefs.UIScale,.5f,3f);
        if(repaint)ObserveHostViewport(w,h,actualScale);
        if(fitLive){
            var target=ViewportPixels(w,h,actualScale);
            float fitW=Math.Min(w,MathF.Ceiling(target.Width/actualScale)+36);
            float fitH=Math.Min(h,MathF.Ceiling(target.Height/actualScale)+36);
            desired=new Rect((w-fitW)/2,(h-fitH)/2,fitW,fitH);
            adaptiveViewportBounds=true;
            return !current.Equals(desired);
        }

        var request=Volatile.Read(ref inFlight);
        if(displayEpoch.Revision==0&&request==null&&Math.Abs(displayEpoch.Scale-actualScale)<=.001f)return false;

        // Allocate clip space for both the last visible texture and any requested successor.
        // WindowOnGUI applies these bounds before Verse enters the local GUI clip.
        float dw=RequiredViewportExtent(displayEpoch.Width,request?.Width??0,actualScale);
        float dh=RequiredViewportExtent(displayEpoch.Height,request?.Height??0,actualScale);
        if(dw>w||dh>h)return false;
        desired=new Rect((w-dw)/2,(h-dh)/2,dw,dh);
        adaptiveViewportBounds=true;
        return !current.Equals(desired);
    }
    internal static float RequiredViewportExtent(int displayedPixels,int requestedPixels,float scale)
        =>Math.Max(displayedPixels,requestedPixels)/scale+36;

    static (int Width,int Height) ViewportPixels(int w,int h,float actualScale)
        =>(Math.Min(2048,(int)Math.Round(Math.Min(1004,w-36)*actualScale)),
            Math.Min(1536,(int)Math.Round(Math.Min(744,h-36)*actualScale)));

    bool ViewportMatches(SurfaceEpoch epoch,int w,int h,float actualScale){
        if(settingsV107&&epoch.Revision==0){
            // Initial construction rounds the capped logical dimensions before allocating pixels.
            return MatchesOpening(V107OpeningViewport.LogicalSize(w,h,actualScale),actualScale);
        }
        var target=ViewportPixels(w,h,actualScale);
        return epoch.Width==target.Width&&epoch.Height==target.Height&&Math.Abs(epoch.Scale-actualScale)<=.001f;
    }

    bool CurrentViewportReady(float actualScale){
        var pending=Volatile.Read(ref inFlight);
        return ReferenceEquals(displayEpoch,Volatile.Read(ref receiveEpoch))&&
            (pending==null||pending.Revision==displayEpoch.Revision)&&
            ViewportMatches(displayEpoch,UI.screenWidth,UI.screenHeight,actualScale);
    }

    void EndPosterPress(){
        posterPress?.Dispose();
        posterPress=null;
    }

    bool ConsumeResizeInput(Event e){
        bool close=e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape;
        if(e.type==EventType.MouseUp&&e.button==0){
            EndPosterPress();
            if(pointerDown)ReleasePointerOutside();
        }
        if(e.type==EventType.KeyUp&&heldGuestKeys.Contains(e.keyCode))RouteChromiumInput(e,paintedRect);
        if(e.type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.MouseMove
            or EventType.ScrollWheel or EventType.KeyDown or EventType.KeyUp)e.Use();
        return close;
    }

    void ReleasePointerOutside(){
        // The press belongs to the guest, but the old hit and directory no longer do.
        Send(new{type="mouseUp",x=-12,y=-12,directory=0},waitForCapacity:true);
        pointerDown=false;
        pointerReleaseOutside=false;
    }

    bool RetainForLiveViewport(){
        if(!settingsV107||firstPresent==0||displayEpoch==null||ShowResizeProbe)return false;
        if(!retainingViewport&&!ViewportMatches(displayEpoch,UI.screenWidth,UI.screenHeight,Math.Clamp(Prefs.UIScale,.5f,3f))){
            retainingViewport=true;
            pointerReleaseOutside=pointerDown;
            nativePhoto?.Hide();
            lastPointer=new(float.NaN,float.NaN);
        }
        return retainingViewport;
    }

    bool CanPresentViewport(SurfaceEpoch epoch,int w,int h,float actualScale){
        if(!ownedChromium||ShowResizeProbe||!openingClaimed&&!retainingViewport&&(displayEpoch==null||ReferenceEquals(epoch,displayEpoch)))return true;
        var pending=Volatile.Read(ref inFlight);
        if(retainingViewport&&pending!=null&&pending.Revision!=epoch.Revision)return false;
        if(ViewportMatches(epoch,w,h,actualScale))return true;
        if(pending?.Revision==epoch.Revision){
            Volatile.Write(ref inFlight,null);
            viewportChanging=false;
            hostSettling=true;
        }
        return false;
    }

    void ObserveHostViewport(int w,int h,float actualScale){
        if(w!=observedW||h!=observedH||Math.Abs(observedScale-actualScale)>.001f){
            observedW=w;observedH=h;observedScale=actualScale;
            measureChangedAt=Time.realtimeSinceStartup;hostSettling=true;
            return;
        }
        if(hostSettling&&Time.realtimeSinceStartup-measureChangedAt<ViewportSettleSeconds)return;
        bool scaleChanged=Math.Abs(actualScale-hostScale)>.001f;
        if(w!=hostW||h!=hostH||scaleChanged){
            // Keep the previous request geometry while a predecessor still owns the transition.
            if(Volatile.Read(ref inFlight)!=null)return;
            var (targetW,targetH)=ViewportPixels(w,h,actualScale);
            if(targetW<360||targetH<320)return;
            var rx=Volatile.Read(ref receiveEpoch);
            if((rx.Width!=targetW||rx.Height!=targetH||Math.Abs(rx.Scale-actualScale)>.001f)&&!RequestViewport(targetW,targetH,actualScale))return;
            hostW=w;hostH=h;hostScale=actualScale;
        }
        if(!viewportChanging)hostSettling=false;
    }
    bool ShowResizeProbe=>Environment.GetEnvironmentVariable("RATKIN_WGC_RESIZE_QA")=="1";
    bool RequestViewport(int physicalWidth,int physicalHeight,float targetScale){
        if(!ownedChromium||physicalWidth<360||physicalWidth>2048||physicalHeight<320||physicalHeight>1536||
           !pipe.IsConnected||Volatile.Read(ref inFlight)!=null)return false;
        var rx=Volatile.Read(ref receiveEpoch);
        if(rx.Width==physicalWidth&&rx.Height==physicalHeight&&Math.Abs(rx.Scale-targetScale)<.001f)return false;
        var request=new ViewportRequest(++nextViewportRevision,physicalWidth,physicalHeight,targetScale);
        var frame=new{type="resize",revision=request.Revision,width=request.Width,height=request.Height,scale=request.Scale};
        byte[] encoded=System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(frame)+"\n");
        Volatile.Write(ref inFlight,request);
        if(!outgoing.Writer.TryWrite(encoded)){Volatile.Write(ref inFlight,null);return false;}
        viewportChanging=true;pointerReleaseOutside=pointerDown;lastPointer=new(float.NaN,float.NaN);return true;
    }
    internal void ProbeResize(int physicalWidth,int physicalHeight){
        if(Environment.GetEnvironmentVariable("RATKIN_WGC_RESIZE_QA")!="1")throw new InvalidOperationException("Not a resize fixture");
        resizeProof=true;
        if(!RequestViewport(physicalWidth,physicalHeight,scale))throw new InvalidOperationException("Resize request not accepted");
    }
    internal void ConfigurePixelProof(Action<Rect,byte[],int,int,int> stage,Action afterDraw){
        stageProof=stage;afterDrawProof=afterDraw;
    }
    internal void ProbeStartPixels(){
        if(ownedChromium&&Environment.GetEnvironmentVariable("RATKIN_WGC_FRAME_PIXELS_QA")=="1")
            pixelProofActive=true;
    }
    internal void ProbeInspectMedia(int tag,int mediaSerial){
        if(!ownedChromium||Environment.GetEnvironmentVariable("RATKIN_WGC_MEDIA_QA")!="1"||mediaSerial<1||mediaSerial>512)
            throw new InvalidOperationException("Invalid media proof request");
        Send(new{type="qaInspect",tag,mediaSerial});
    }
    internal void ProbeInspect(int tag){
        if(!ownedChromium||Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")!="1")throw new InvalidOperationException();
        Send(new{type="qaInspect",tag});
    }
    internal void ProbeInput(string action,float x,float y,char character='\0',bool ctrl=false) {
        if(!ownedChromium||Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")!="1")throw new InvalidOperationException();
        probePointer=true;var local=paintedRect;
        var e=new Event {mousePosition=local.position+new Vector2(x,y), button=0};
        if(action=="click"){
            e.type=EventType.MouseDown;RouteChromiumInput(e,local);
            e.type=EventType.MouseUp;RouteChromiumInput(e,local);
        }else if(action=="move"){
            e.type=EventType.Repaint;RouteChromiumInput(e,local);
        }else if(action is "wheel" or "wheelUp"){
            e.type=EventType.ScrollWheel;e.delta=new Vector2(0,action=="wheelUp"?-4:4);RouteChromiumInput(e,local);
        }else{
            e.type=EventType.KeyDown;e.character=character;
            e.keyCode=action switch{"escape"=>KeyCode.Escape,"enter"=>KeyCode.Return,"selectAll"=>KeyCode.A,_=>(KeyCode)character};
            e.modifiers=ctrl?EventModifiers.Control:EventModifiers.None;
            RouteChromiumInput(e,local);
        }
    }
    void HandleSettingsRequests(bool closing=false){
        if(!ownedChromium||readSettings==null)return;
        // The pipe reader publishes Close after accepting earlier Apply packets, then stops reading.
        for(int i=0;(closing||i<4)&&incomingSettings.Reader.TryRead(out var raw);i++){
            string snapshot=null;
            int resultRevision=0;
            bool accepted=false,applied=false,restart=false;
            try{
                using var packet=System.Text.Json.JsonDocument.Parse(raw);
                var root=packet.RootElement;
                if(root.TryGetProperty("request",out var request)&&request.ValueKind==System.Text.Json.JsonValueKind.Object){
                    int revision=request.GetProperty("revision").GetInt32();
                    resultRevision=revision;
                    if(revision>lastReviewRevision){
                        var result=applySettings(request.GetProperty("values").GetRawText());
                        using var response=System.Text.Json.JsonDocument.Parse(result);
                        snapshot=response.RootElement.GetProperty("snapshot").GetRawText();
                        if(settingsV107){
                            applied=response.RootElement.GetProperty("applied").GetBoolean();
                            restart=response.RootElement.GetProperty("restart").GetBoolean();
                            accepted=true;
                        }
                        lastReviewRevision=revision;
                    }else if(!closing)snapshot=readSettings();
                }
                if(!closing&&root.TryGetProperty("cacheOpen",out var opened)&&opened.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False){
                    cacheVisible=opened.GetBoolean();lastCacheSnapshot=null;nextCachePoll=0;
                }
                if(!closing&&root.TryGetProperty("command",out var command)&&command.ValueKind==System.Text.Json.JsonValueKind.String)
                    settingsCommand?.Invoke(command.GetString());
            }catch(Exception error){
                Log.Warning("[Ratkin settings surface] Rejected request: "+error.Message);
                if(closing){
                    if(resultRevision>0&&!accepted)ReportClosingApplyFailure();
                }else snapshot=readSettings();
            }
            if(snapshot!=null){
                var state=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(snapshot);
                if(settingsV107&&resultRevision>0)
                    Send(new{type="settingsResult",revision=resultRevision,accepted,applied,restart,state},waitForCapacity:!closing);
                else if(!settingsV107)Send(new{type="settingsSync",state});
            }
        }
    }

    void ReportClosingApplyFailure(){
        var message=locale switch{
            "zh-CN"=>"设置保存失败。重新打开设置后可重试。",
            "ja-JP"=>"設定を保存できませんでした。設定画面を開き直して再試行してください。",
            "ko-KR"=>"설정을 저장하지 못했습니다. 설정을 다시 열어 시도해 주세요.",
            _=>"Could not save the settings. Reopen settings to try again."
        };
        Messages.Message(message,RimWorld.MessageTypeDefOf.RejectInput,false);
    }

    void PollCacheState(){
        if(!ownedChromium||!cacheVisible||readCacheState==null||Time.realtimeSinceStartup<nextCachePoll)return;
        nextCachePoll=Time.realtimeSinceStartup+.2f;
        string snapshot=readCacheState();
        if(snapshot==lastCacheSnapshot)return;
        Send(new{type="cacheState",state=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(snapshot)});
        lastCacheSnapshot=snapshot;
    }

    internal bool OwnsV107Input => settingsV107;

    void RouteChromiumInput(Event e,Rect local){
        if(settingsV107&&e.type==EventType.ScrollWheel){
            if(!e.control&&hasPaintedRect&&pipe.IsConnected&&Volatile.Read(ref browserClose)==0&&local.Contains(e.mousePosition))
                Send(new{type="mouseWheel",x=e.mousePosition.x-local.x,y=e.mousePosition.y-local.y,dx=e.delta.x*29,dy=e.delta.y*29});
            e.Use();
            return;
        }
        if(!hasPaintedRect||!pipe.IsConnected||Volatile.Read(ref browserClose)!=0)return;
        // A press, drag or release can place the guest pointer somewhere other than
        // its last hover. The next uncaptured repaint must publish its current position.
        if(e.button==0&&e.type is (EventType.MouseDown or EventType.MouseDrag or EventType.MouseUp)
            &&e.mousePosition-local.position!=lastPointer)
            lastPointer=new(float.NaN,float.NaN);
        if(e.type==EventType.Repaint&&!pointerDown){
            bool inside=local.Contains(e.mousePosition);
            var point=inside?e.mousePosition-local.position:new Vector2(-12,-12);
            if(point!=lastPointer&&Send(new{type="mouseMove",x=point.x,y=point.y}))
                lastPointer=point;
            return;
        }
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){e.Use();Cancel();return;}
        bool hit=local.Contains(e.mousePosition);
        if(e.type==EventType.MouseDown&&e.button==0&&hit){
            pointerDown=Click("mouseDown");pointerReleaseOutside=false;e.Use();return;
        }
        if(e.type==EventType.MouseUp&&e.button==0&&pointerDown){
            if(pointerReleaseOutside)ReleasePointerOutside();
            else{Click("mouseUp",waitForCapacity:true);pointerDown=false;}
            e.Use();return;
        }
        if(e.type==EventType.MouseDrag&&pointerDown){if(!pointerReleaseOutside)Click("mouseMove");e.Use();return;}
        if(e.type==EventType.ScrollWheel&&hit){
            Send(new{type="mouseWheel",x=e.mousePosition.x-local.x,y=e.mousePosition.y-local.y,dx=e.delta.x*29,dy=e.delta.y*29});
            e.Use();return;
        }
        if(e.type is EventType.KeyDown or EventType.KeyUp){
            int code=(int)e.keyCode;
            if(code>=97&&code<=122)code-=32;
            string key=e.keyCode switch {
                KeyCode.Escape=>"Escape",KeyCode.Return or KeyCode.KeypadEnter=>"Enter",
                KeyCode.Tab=>"Tab",KeyCode.Backspace=>"Backspace",KeyCode.Delete=>"Delete",
                KeyCode.UpArrow=>"ArrowUp",KeyCode.DownArrow=>"ArrowDown",KeyCode.LeftArrow=>"ArrowLeft",KeyCode.RightArrow=>"ArrowRight",
                KeyCode.Home=>"Home",KeyCode.End=>"End",KeyCode.PageUp=>"PageUp",KeyCode.PageDown=>"PageDown",_=>code>=32&&code<=90?((char)code).ToString():""};
            int vk=key switch{"Escape"=>27,"Enter"=>13,"Tab"=>9,"Backspace"=>8,"Delete"=>46,"ArrowUp"=>38,"ArrowDown"=>40,
                "ArrowLeft"=>37,"ArrowRight"=>39,"Home"=>36,"End"=>35,"PageUp"=>33,"PageDown"=>34,_=>code};
            int mods=(e.alt?1:0)|(e.control?2:0)|(e.command?4:0)|(e.shift?8:0);
            string typed=e.type==EventType.KeyDown&&!(e.control||e.command)&&!char.IsControl(e.character)?e.character.ToString():"";
            if(e.type==EventType.KeyDown){
                if((key.Length>0||typed.Length>0)&&Send(new{type="keyDown",key,vk,mods,text=typed})&&key.Length>0)
                    heldGuestKeys.Add(e.keyCode);
            }else if(heldGuestKeys.Remove(e.keyCode)){
                Send(new{type="keyUp",key,vk,mods,text=typed},waitForCapacity:true);
            }
            e.Use();
        }
        bool Click(string type,bool waitForCapacity=false)=>Send(new{type,x=e.mousePosition.x-local.x,y=e.mousePosition.y-local.y,directory=paintedDirectoryFrame},waitForCapacity);
    }

    async Task WriteInput(){
        var ct=shuttingDown.Token;
        try{
            await connected.Task.WaitAsync(ct).ConfigureAwait(false);
            await foreach(var entry in outgoing.Reader.ReadAllAsync(ct).ConfigureAwait(false))
                await pipe.WriteAsync(entry,ct).ConfigureAwait(false);
        }catch(Exception e){if(!ct.IsCancellationRequested)Interlocked.Exchange(ref lastFault,e.Message);}
    }
    async Task QueueWhenFull(byte[] packet){
        // Keep committed replies and owned releases in the same FIFO while the guest catches up.
        try{await outgoing.Writer.WriteAsync(packet).ConfigureAwait(false);}
        catch(ChannelClosedException){} // Teardown ended this guest session.
    }
    bool Send(object value,bool waitForCapacity=false){
        if(!pipe.IsConnected)return false;
        var bytes=System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(value)+"\n");
        if(ownedChromium){
            if(outgoing.Writer.TryWrite(bytes))return true;
            if(waitForCapacity){_=QueueWhenFull(bytes);return true;}
            Interlocked.Exchange(ref lastFault,"Chromium input mailbox full");return false;
        }
        try{pipe.Write(bytes);return true;}catch(IOException){return false;}
    }
    public void DiscardUnappliedAndDispose()=>DisposeSession(writeDiagnostics:true);
    void DisposeSession(bool writeDiagnostics){
        if(disposed)return;
        Volatile.Write(ref disposed,true);
        EndPosterPress();
        try{
            try{
                // Every complete Apply accepted before teardown belongs to this page.
                incomingSettings.Writer.TryComplete();
                HandleSettingsRequests(closing:true);
            }finally{nativePhoto?.Dispose();}
            if(writeDiagnostics)WriteCloseDiagnostics();
            Send(new{type="quit"});
        }catch(Exception error) when(error is IOException or UnauthorizedAccessException){
            Log.Warning("[Ratkin settings] Close diagnostics or renderer mailbox unavailable: "+error.Message);
        }finally{
            openingSource=openingMask=null;releaseCover?.Invoke();
            openingGate?.Close();openPreparedData=null;
            outgoing.Writer.TryComplete();shuttingDown.Cancel();Volatile.Read(ref receiveEpoch).End();pipe.Dispose();presenter.Dispose();openingPosterPresenter?.Dispose();openingPosterPresenter=null;retainedPoster?.Dispose();retainedPoster=null;shuttingDown.Dispose();
            _=Task.Run(()=>{
                if(browser!=null)using(browser){if(!browser.WaitForExit(3000)){browser.Kill(true);browser.WaitForExit(2000);}}
                if(browserSta!=null){
                    bool stopped=browserSta.Join(3500);
                    if(!stopped)Log.Warning("[Ratkin settings] Owned renderer STA still closing.");
                    if(Environment.GetEnvironmentVariable("RATKIN_WGC_LOCAL_STA_QA")=="1"){
                        try{File.WriteAllText(Path.Combine(output,"owned-sta-stopped.txt"),stopped?"true":"false");}
                        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
                    }
                }
            });
        }
    }
    void SampleCover(long start){
        if(start!=0&&coverSamples<coverDurations.Length)coverDurations[coverSamples++]=Stopwatch.GetTimestamp()-start;
    }
    void WriteOpenTimings(){
        if(ownedChromium&&openRequest!=0){
            double? Millis(long ticks)=>ticks==0?null:Stopwatch.GetElapsedTime(openRequest,ticks).TotalMilliseconds;
            try{
                File.WriteAllText(Path.Combine(output,$"settings-open-{openOrdinal}.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{openOrdinal,openRequest,frequency=Stopwatch.Frequency,
                    coverCpuTicks=coverDurations?.AsSpan(0,coverSamples).ToArray(),sessionMs=Millis(startupBegun),firstWindowRepaintMs=Millis(firstRepaint),
                    connectedMs=Millis(Volatile.Read(ref pipeConnected)),firstTextureReceivedMs=Millis(Volatile.Read(ref firstTexture)),
                    firstPresentedMs=Millis(firstPresent),hostInputEnabledMs=Millis(inputAvailable),
                    usedMenuPrewarm=menuPaintAt!=0,preparedBeforeClick=openingUploadedAt>0&&openingUploadedAt<openRequest,
                    prewarmPrepared=Millis(openingUploadedAt),prewarmStarted=Millis(startupBegun),
                    prewarmFromMenuMs=menuPaintAt==0||openingUploadedAt==0?(double?)null:Stopwatch.GetElapsedTime(menuPaintAt,openingUploadedAt).TotalMilliseconds,
                    openingActivatedMs=Millis(openingActivatedAt),openingOutcome=openingGate?.Outcome.ToString()}));
            }catch(IOException){}
        }
    }
    void WriteCloseDiagnostics(){
        WriteOpenTimings();
        if(frameTraceRoot!=null){
            try{
                File.WriteAllText(Path.Combine(frameTraceRoot,$"game-surface-{openOrdinal}-{pipeName}.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{
                        openOrdinal,pipe=pipeName,frequency=Stopwatch.Frequency,openRequest,inputAvailable,
                        startupBegun,firstRepaint,firstPosterPresent,firstPresent,openingUploadedAt,
                        received=System.Linq.Enumerable.Select(rxTrace.ToArray(),r=>new{r.seq,r.revision,r.at}),
                        taken=System.Linq.Enumerable.Select(takeTrace,t=>new{t.seq,t.at,t.frame,t.uploaded}),
                        drawn=System.Linq.Enumerable.Select(drawTrace,d=>new{d.seq,d.at,d.frame}),
                        photo=System.Linq.Enumerable.Select(photoTrace.ToArray(),p=>new{p.revision,p.intent,p.at,p.accepted,p.layout}),
                        mounted=System.Linq.Enumerable.Select(mountTrace,m=>new{m.layout,m.revision,m.at,m.frame}),
                        fault=Volatile.Read(ref lastFault)
                    }));
            }catch(Exception error) when(error is IOException or UnauthorizedAccessException){
                Log.Warning("[Ratkin settings] Surface trace could not be saved: "+error.Message);
            }
        }
        if(qaPresented>1){
            try{
                var arrival=new double[qaPresented-1];
                for(int i=1;i<qaPresented;i++)arrival[i-1]=Stopwatch.GetElapsedTime(qaPresentTicks[i-1],qaPresentTicks[i]).TotalMilliseconds;
                double P95(double[] values){Array.Sort(values);return values[(int)Math.Ceiling(values.Length*.95)-1];}
                var matches=new object[qaPresented];
                for(int i=0;i<qaPresented;i++){
                    var p=qaStages[i];var r=p.seq>0&&p.seq<qaReceive.Length?qaReceive[p.seq]:default;
                    matches[i]=new{p.seq,r.rx,r.ready,p.take,p.draw};
                }
                File.WriteAllText(Path.Combine(output,"game-frame-sequence.json"),System.Text.Json.JsonSerializer.Serialize(new{frequency=Stopwatch.Frequency,frames=matches}));
                File.WriteAllText(Path.Combine(output,"chromium-game-cadence.json"),System.Text.Json.JsonSerializer.Serialize(new{
                    frames=qaPresented,intervalP95=P95(arrival),uploadP95=P95(qaUploadMs.AsSpan(0,qaPresented).ToArray()),
                    kind="distinct game texture submissions (not monitor scanout)",uploaded,painted
                }));
            }catch(IOException){}
        }
    }
}

// One process-owned backend, isolated from the game's assembly load context.
// The game owns window, lifetime and settings; this worker only exchanges
// frame/intent messages with the existing narrow interface.
internal sealed class LocalRendererAssembly : System.Runtime.Loader.AssemblyLoadContext {
    static readonly object gate=new();
    static readonly SemaphoreSlim activeSession=new(1,1);
    static LocalRendererAssembly? shared;
    readonly string lib;
    readonly System.Reflection.MethodInfo entry;
    readonly System.Reflection.MethodInfo? cancelableEntry;
    LocalRendererAssembly(string directory):base("Ratkin owned renderer",isCollectible:false){
        lib=Path.GetFullPath(directory);
        var ready=LoadFromAssemblyPath(Path.Combine(lib,"Ratkin.OwnedVisual.Proof.dll"));
        var probe=ready.GetType("AuthoredVisualProbe",throwOnError:true)!;
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public;
        entry=probe.GetMethod("RunSession",flags)??throw new MissingMethodException("Owned renderer entry point missing");
        cancelableEntry=probe.GetMethod("RunCancelableSession",flags);
    }
    protected override System.Reflection.Assembly? Load(System.Reflection.AssemblyName name){
        if(name.Name is "Microsoft.Web.WebView2.Core" or "Microsoft.Windows.SDK.NET" or "WinRT.Runtime"){
            var p=Path.Combine(lib,name.Name+".dll");
            return LoadFromAssemblyPath(p);
        }
        return null;
    }
    protected override IntPtr LoadUnmanagedDll(string name){
        string basename=Path.GetFileName(name);
        return basename.Equals("WebView2Loader",StringComparison.OrdinalIgnoreCase)||
               basename.Equals("WebView2Loader.dll",StringComparison.OrdinalIgnoreCase)
            ?LoadUnmanagedDllFromPath(Path.Combine(lib,"WebView2Loader.dll")):IntPtr.Zero;
    }
    internal static Thread Start(string directory,string authorRoot,string profile,int w,int h,double scale,
          string pipe,string options,string locale,bool settings,CancellationToken closed,Action<Exception> fault,
          Func<(long Layout,long Selection,long Sequence,int Width,int Height,byte[] Pixels)?> portrait=null){
        string traceRoot=Environment.GetEnvironmentVariable("RATKIN_WGC_INPUT_QA")=="1"
            ?Environment.GetEnvironmentVariable("RATKIN_V107_EVIDENCE"):null;
        long queued=traceRoot==null?0:Stopwatch.GetTimestamp();
        var t=new Thread(()=>{
              bool entered=false;
              long admitted=0,invoked=0,finished=0;
            try{
                  activeSession.Wait(closed);entered=true;
                  if(queued!=0)admitted=Stopwatch.GetTimestamp();
                  closed.ThrowIfCancellationRequested();
                LocalRendererAssembly module;
                lock(gate){
                    module=shared??=new LocalRendererAssembly(directory);
                    if(!String.Equals(module.lib,Path.GetFullPath(directory),StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Cannot change backend assembly root during a game session");
                }
                var arguments=new object[]{authorRoot,profile,w,h,scale,pipe,options,locale,settings,true};
                var rendererEntry=module.cancelableEntry??module.entry;
                if(module.cancelableEntry!=null)arguments=[..arguments,portrait,closed];
                else if(rendererEntry.GetParameters().Length==11)arguments=[..arguments,portrait];
                else if(portrait!=null)throw new MissingMethodException("Owned renderer has no v107 portrait transport");
                if(queued!=0)invoked=Stopwatch.GetTimestamp();
                string result=(string)rendererEntry.Invoke(null,arguments)!;
                File.WriteAllText(Path.Combine(profile,"receipt.json"),result);
              }catch(Exception e){if(!closed.IsCancellationRequested)fault(e.InnerException??e);}
              finally{
                  if(queued!=0)finished=Stopwatch.GetTimestamp();
                  if(entered)activeSession.Release();
                  if(traceRoot!=null){
                      try{
                          File.WriteAllText(Path.Combine(traceRoot,$"renderer-lifecycle-{pipe}.json"),
                              System.Text.Json.JsonSerializer.Serialize(new{
                                  pipe,frequency=Stopwatch.Frequency,queued,admitted,invoked,finished,
                                  cancelled=closed.IsCancellationRequested
                              }));
                      }catch(Exception error) when(error is IOException or UnauthorizedAccessException){
                          Log.Warning("[Ratkin settings] Renderer lifecycle trace could not be saved: "+error.Message);
                      }
                  }
              }
        }){IsBackground=true,Name="Ratkin authored renderer STA"};
        t.SetApartmentState(ApartmentState.STA);t.Start();return t;
    }
}

internal static class V107OpeningPoster {
    static readonly System.Collections.Generic.Dictionary<string,byte[]> Cached=new(StringComparer.Ordinal);
    internal static bool Matches(int width,int height,float scale,(int Width,int Height) target,float targetScale)
        => width==target.Width&&height==target.Height&&Math.Abs(scale-targetScale)<=.001f;

    // Close positions from the authored DOM for each packaged logical viewport.
    internal static Rect CloseBounds(Rect area){
        var top=MathF.Round(area.height) switch { 684=>34, 732=>36, _=>42 };
        return new(area.x+926,area.y+top,42,42);
    }
    internal static double BeatElapsed(double milliseconds)=>milliseconds%1000;
    internal static byte[] Read(string renderer,string locale,int width,int height,float scale,bool alternate=false){
        if(locale is not ("en" or "ja-JP" or "ko-KR" or "zh-CN"))return null;
        var key=FormattableString.Invariant($"opening-{width}-{height}-{scale:0.###}{(alternate?"-beat-b":"")}.bgra.gz");
        var path=Path.GetFullPath(Path.Combine(renderer,key));
        if(alternate){
            var localized=Path.GetFullPath(Path.Combine(renderer,key.Replace("-beat-b.bgra.gz",$"-beat-b-{locale}.bgra.gz")));
            if(File.Exists(localized))path=localized;
        }
        if(Cached.TryGetValue(path,out var previous))return previous;
        try{
            if(!File.Exists(path))return null;
            using var file=File.OpenRead(path);
            using var compressed=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Decompress);
            var bgra=new byte[checked(width*height*4)];
            compressed.ReadExactly(bgra);
            if(compressed.ReadByte()!=-1)throw new InvalidDataException("Extra opening raster data");
            var rgba=new byte[bgra.Length];
            BrowserPaintPixels.CopyBgraTopDownToRgbaBottomUp(bgra,rgba,width,height,true);
            V107OpeningCorners.Apply(rgba,width,height,scale);
            Cached.Add(path,rgba);
            return rgba;
        }catch(Exception error) when(error is IOException or InvalidDataException){
            Log.Warning("[Ratkin settings] Opening raster could not be read: "+error.Message);return null;
        }
    }
}