using System;
using System.IO;
using System.Runtime.InteropServices;
namespace GameUi.Embedded;

/// <summary>Windowless native HTML surface; only touches the owning UI thread. No process spawn or global hooks.</summary>
internal sealed class HtmlEngine : IDisposable {
    const string Ul="Ultralight.dll", App="AppCore.dll";
    readonly int thread=Environment.CurrentManagedThreadId;
    static string libDir="";
    static bool installed;
    IntPtr renderer,session,view;
    bool disposed;
    internal int Width{get;private set;} internal int Height{get;private set;} internal double Scale{get;private set;}=1;
    byte[] bgra;
    internal HtmlEngine(string sdk,string root,string resourcesRelative,string cache,int width,int height){
        Width=width;Height=height;
        if(width<1||width>4096||height<1||height>3072)throw new ArgumentOutOfRangeException();
        bgra=new byte[checked(width*height*4)];
        if(installed)throw new InvalidOperationException("The engine is a process singleton");
        libDir=Path.GetFullPath(Path.Combine(sdk,"bin"));
        NativeLibrary.SetDllImportResolver(typeof(HtmlEngine).Assembly, (n,a,s)=>
            n==Ul||n==App?NativeLibrary.Load(Path.Combine(libDir,n)):IntPtr.Zero);
        installed=true;
        try {
            ulEnablePlatformFontLoader();
            StringCall(Path.GetFullPath(root).Replace('\\','/')+"/",ulEnablePlatformFileSystem);
            IntPtr config=ulCreateConfig();
            try {
                StringCall(resourcesRelative,s=>ulConfigSetResourcePathPrefix(config,s));
                StringCall(Path.GetFullPath(cache),s=>ulConfigSetCachePath(config,s));
                renderer=ulCreateRenderer(config);
            }finally{ulDestroyConfig(config);}
            if(renderer==IntPtr.Zero)throw new InvalidOperationException("No embedded renderer");
            StringCall("isolated-settings",s=>session=ulCreateSession(renderer,false,s));
            IntPtr options=ulCreateViewConfig();
            try{
                ulViewConfigSetIsAccelerated(options,false);
                ulViewConfigSetInitialFocus(options,true);
                view=ulCreateView(renderer,(uint)width,(uint)height,options,session);
            }finally{ulDestroyViewConfig(options);}
            if(view==IntPtr.Zero)throw new InvalidOperationException("No embedded view");
        }catch{Dispose();throw;}
    }
    static void StringCall(string value,Action<IntPtr> action){
        var native=ulCreateString(value);
        try{action(native);}finally{ulDestroyString(native);}
    }
    void RequireThread(){
        if(Environment.CurrentManagedThreadId!=thread)throw new InvalidOperationException("Wrong renderer thread");
        ObjectDisposedException.ThrowIf(disposed,this);
    }
    internal void Load(string localPage){
        RequireThread();
        if(!localPage.StartsWith("file:///web-v63/",StringComparison.Ordinal)||localPage.Contains("..")||localPage.Contains('\\'))
            throw new ArgumentException("Only packaged pages may navigate");
        StringCall(localPage,s=>ulViewLoadURL(view,s));
    }
    internal void Resize(int width,int height,double scale){
        RequireThread();
        if(width<1||width>4096||height<1||height>3072||!double.IsFinite(scale)||scale<.65||scale>3)
            throw new ArgumentOutOfRangeException(nameof(width));
        if((Width,Height,Scale)==(width,height,scale))return;
        var bytes=new byte[checked(width*height*4)];
        ulViewResizeWithScale(view,(uint)width,(uint)height,scale);
        Width=width;Height=height;Scale=scale;bgra=bytes;
    }
    internal void Focus(bool focused){
        RequireThread();
        if(focused)ulViewFocus(view);else ulViewUnfocus(view);
    }
    internal void Scroll(int deltaX,int deltaY,int x,int y){
        RequireThread();
        var ev=ulCreateScrollEvent(0,deltaX,deltaY,x,y);
        try{ulViewFireScrollEvent(view,ev);}finally{ulDestroyScrollEvent(ev);}
    }
    internal void Key(bool down,int platformKey,uint modifiers=0){
        RequireThread();
        StringCall("",empty=>FireKey(down?2:1,platformKey,modifiers,empty));
    }
    internal void Text(string typed,uint modifiers=0){
        RequireThread();
        if(string.IsNullOrEmpty(typed))return;
        StringCall(typed,text=>FireKey(3,0,modifiers,text));
    }
    void FireKey(int type,int code,uint mods,IntPtr text){
        var ev=ulCreateKeyEvent(type,mods,code,code,text,text,false,false,false);
        try{ulViewFireKeyEvent(view,ev);}finally{ulDestroyKeyEvent(ev);}
    }
    internal void Frame(){
        RequireThread();ulUpdate(renderer);ulRefreshDisplay(renderer,0);ulRender(renderer);
    }
    internal (long update,long refresh,long raster) FrameProfile(){
        RequireThread();
        var clock=System.Diagnostics.Stopwatch.Frequency;
        long t0=System.Diagnostics.Stopwatch.GetTimestamp();
        ulUpdate(renderer);long t1=System.Diagnostics.Stopwatch.GetTimestamp();
        ulRefreshDisplay(renderer,0);long t2=System.Diagnostics.Stopwatch.GetTimestamp();
        ulRender(renderer);long t3=System.Diagnostics.Stopwatch.GetTimestamp();
        return (t1-t0,t2-t1,t3-t2);
    }
    internal bool IsLoading {get {RequireThread();return ulViewIsLoading(view);}}
    internal string Eval(string javascript){
        RequireThread();string result="";
        StringCall(javascript,s=>{
            var text=ulViewEvaluateScript(view,s,out var error);
            string bad=error==IntPtr.Zero?"":Marshal.PtrToStringUTF8(ulStringGetData(error))??"";
            if(bad.Length>0)throw new InvalidOperationException(bad);
            result=text==IntPtr.Zero?"":Marshal.PtrToStringUTF8(ulStringGetData(text))??"";
        });
        return result;
    }
    internal enum PointerEvent { Move,Down,Up }
    internal void Pointer(PointerEvent type,int x,int y,bool primary=false){
        RequireThread();
        var ev=ulCreateMouseEvent((int)type,x,y,primary?1:0);
        try{ulViewFireMouseEvent(view,ev);}finally{ulDestroyMouseEvent(ev);}
    }
    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct PixelRegion {
        internal readonly int Left,Top,Right,Bottom;
        internal PixelRegion(int left,int top,int right,int bottom) =>
            (Left,Top,Right,Bottom)=(left,top,right,bottom);
        internal bool Empty => Right<=Left||Bottom<=Top;
    }
    internal bool TryReadChangedPixels(bool forceFull, out PixelRegion region){
        RequireThread();
        var surface=ulViewGetSurface(view);
        if(surface==IntPtr.Zero)throw new InvalidOperationException("Missing frame buffer");
        var bounds=forceFull?new PixelRegion(0,0,Width,Height):ulSurfaceGetDirtyBounds(surface);
        region=new PixelRegion(Math.Clamp(bounds.Left,0,Width),Math.Clamp(bounds.Top,0,Height),
            Math.Clamp(bounds.Right,0,Width),Math.Clamp(bounds.Bottom,0,Height));
        if(region.Empty)return false;
        int rowBytes=checked((int)ulSurfaceGetRowBytes(surface));
        var pointer=ulSurfaceLockPixels(surface);
        if(pointer==IntPtr.Zero)throw new InvalidOperationException("Missing frame data");
        try {
            if(rowBytes<Width*4)throw new InvalidOperationException("Invalid frame stride");
            int offset=region.Left*4,length=(region.Right-region.Left)*4;
            for(int y=region.Top;y<region.Bottom;y++)
                Marshal.Copy(pointer+y*rowBytes+offset,bgra,y*Width*4+offset,length);
        } finally{ulSurfaceUnlockPixels(surface);}
        return true;
    }
    internal ReadOnlySpan<byte> ChangedPixelBuffer => bgra;
    internal void CommitPixels(){
        RequireThread();
        ulSurfaceClearDirtyBounds(ulViewGetSurface(view));
    }
    internal ReadOnlySpan<byte> Pixels(){
        RequireThread();
        var surface=ulViewGetSurface(view);
        int rowBytes=checked((int)ulSurfaceGetRowBytes(surface));
        var pointer=ulSurfaceLockPixels(surface);
        if(pointer==IntPtr.Zero || rowBytes<Width*4)throw new InvalidOperationException("Invalid frame");
        try{for(int y=0;y<Height;y++)Marshal.Copy(pointer+y*rowBytes,bgra,y*Width*4,Width*4);}
        finally{ulSurfaceUnlockPixels(surface);}
        return bgra;
    }
    public void Dispose(){
        if(disposed)return;RequireThread();disposed=true;
        if(view!=IntPtr.Zero){ulDestroyView(view);view=IntPtr.Zero;}
        if(session!=IntPtr.Zero){ulDestroySession(session);session=IntPtr.Zero;}
        if(renderer!=IntPtr.Zero){ulDestroyRenderer(renderer);renderer=IntPtr.Zero;}
    }
    [DllImport(App)] static extern void ulEnablePlatformFontLoader();
    [DllImport(App)] static extern void ulEnablePlatformFileSystem(IntPtr root);
    [DllImport(Ul)] static extern IntPtr ulCreateString([MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Ul)] static extern void ulDestroyString(IntPtr value);
    [DllImport(Ul)] static extern IntPtr ulStringGetData(IntPtr value);
    [DllImport(Ul)] static extern IntPtr ulCreateConfig();
    [DllImport(Ul)] static extern void ulDestroyConfig(IntPtr cfg);
    [DllImport(Ul)] static extern void ulConfigSetResourcePathPrefix(IntPtr cfg,IntPtr prefix);
    [DllImport(Ul)] static extern void ulConfigSetCachePath(IntPtr cfg,IntPtr cache);
    [DllImport(Ul)] static extern IntPtr ulCreateRenderer(IntPtr cfg);
    [DllImport(Ul)] static extern void ulDestroyRenderer(IntPtr renderer);
    [DllImport(Ul)] static extern IntPtr ulCreateSession(IntPtr renderer,[MarshalAs(UnmanagedType.I1)] bool persistent,IntPtr name);
    [DllImport(Ul)] static extern void ulDestroySession(IntPtr session);
    [DllImport(Ul)] static extern IntPtr ulCreateViewConfig();
    [DllImport(Ul)] static extern void ulDestroyViewConfig(IntPtr options);
    [DllImport(Ul)] static extern void ulViewConfigSetIsAccelerated(IntPtr options,[MarshalAs(UnmanagedType.I1)] bool value);
    [DllImport(Ul)] static extern void ulViewConfigSetInitialFocus(IntPtr options,[MarshalAs(UnmanagedType.I1)] bool value);
    [DllImport(Ul)] static extern IntPtr ulCreateView(IntPtr renderer,uint width,uint height,IntPtr cfg,IntPtr session);
    [DllImport(Ul)] static extern void ulDestroyView(IntPtr view);
    [DllImport(Ul)] static extern void ulViewLoadURL(IntPtr view,IntPtr url);
    [DllImport(Ul)] [return:MarshalAs(UnmanagedType.I1)] static extern bool ulViewIsLoading(IntPtr view);
    [DllImport(Ul)] static extern IntPtr ulViewEvaluateScript(IntPtr view,IntPtr script,out IntPtr error);
    [DllImport(Ul)] static extern void ulUpdate(IntPtr renderer);
    [DllImport(Ul)] static extern void ulRefreshDisplay(IntPtr renderer,uint display);
    [DllImport(Ul)] static extern void ulRender(IntPtr renderer);
    [DllImport(Ul)] static extern IntPtr ulViewGetSurface(IntPtr view);
    [DllImport(Ul)] static extern uint ulSurfaceGetRowBytes(IntPtr surface);
    [DllImport(Ul)] static extern PixelRegion ulSurfaceGetDirtyBounds(IntPtr surface);
    [DllImport(Ul)] static extern void ulSurfaceClearDirtyBounds(IntPtr surface);
    [DllImport(Ul)] static extern IntPtr ulSurfaceLockPixels(IntPtr surface);
    [DllImport(Ul)] static extern void ulSurfaceUnlockPixels(IntPtr surface);
    [DllImport(Ul)] static extern IntPtr ulCreateMouseEvent(int type,int x,int y,int button);
    [DllImport(Ul)] static extern void ulDestroyMouseEvent(IntPtr ev);
    [DllImport(Ul)] static extern void ulViewFireMouseEvent(IntPtr view,IntPtr ev);
    [DllImport(Ul)] static extern void ulViewResizeWithScale(IntPtr view,uint width,uint height,double scale);
    [DllImport(Ul)] static extern void ulViewFocus(IntPtr view);
    [DllImport(Ul)] static extern void ulViewUnfocus(IntPtr view);
    [DllImport(Ul)] static extern IntPtr ulCreateScrollEvent(int type,int deltaX,int deltaY,int x,int y);
    [DllImport(Ul)] static extern void ulViewFireScrollEvent(IntPtr view,IntPtr ev);
    [DllImport(Ul)] static extern void ulDestroyScrollEvent(IntPtr ev);
    [DllImport(Ul)] static extern IntPtr ulCreateKeyEvent(int type,uint mods,int vk,int native,IntPtr text,IntPtr unmodified,
        [MarshalAs(UnmanagedType.I1)] bool keypad,[MarshalAs(UnmanagedType.I1)] bool repeat,[MarshalAs(UnmanagedType.I1)] bool system);
    [DllImport(Ul)] static extern void ulViewFireKeyEvent(IntPtr view,IntPtr ev);
    [DllImport(Ul)] static extern void ulDestroyKeyEvent(IntPtr ev);
}