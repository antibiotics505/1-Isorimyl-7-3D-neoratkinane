"""Exercise the selected checkout's settings window and managed viewport decisions."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
requested = sys.argv[2] if len(sys.argv)>2 else None
hover_stall = requested == "hover-stall"
pipe_stall = requested == "pipe-stall" or hover_stall
registration = requested in ("poster-registration","poster-registration-desktop")
desktop = requested in ("poster-desktop","poster-registration-desktop")
repo = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here.parents[1]


def method(text, name):
    start = text.index(name)
    end = text.index("{", start) + 1
    depth = 1
    while depth:
        depth += (text[end] == "{") - (text[end] == "}")
        end += 1
    return text[start:end]


with TemporaryDirectory() as folder:
    target = Path(folder)
    src = repo / "Source"
    session = (src / "DevelopmentHtmlSession.cs").read_text(encoding="utf-8")
    opening = (src / "V107OpeningPrewarm.cs").read_text(encoding="utf-8")
    methods = [method(session, "bool CanPresentViewport("),
               session[session.index("static (int Width,int Height) ViewportPixels("):session.index("bool CanPresentViewport(")]]
    interfaces = ""
    if "public bool TryFitOpening(" in session:
        interfaces = ": ISettingsOpeningViewport"
        methods.append(next(row for row in session.splitlines() if "const float ViewportSettleSeconds" in row))
        start = session.index("bool MatchesOpening(")
        methods.append(session[start:session.index(";",start)+1])
        methods.extend(method(session, head) for head in
                       ("public bool TryFitOpening(", "public void RetireForViewport("))
    if "PosterFocusPress posterPress;" in session:
        methods.append("PosterFocusPress posterPress;")
        # EndPosterPress is inside the contiguous viewport methods extracted above.
        shutil.copyfile(src/"PosterFocusPress.cs",target/"PosterFocusPress.cs")
    if registration:
        # Interpose only on the native calls selected for failure. Keep the
        # observer, Draw, guest sender and modal close logic from the tested checkout.
        observer = target/"PosterFocusPress.cs"
        content = observer.read_text()
        for name in ("GetForegroundWindow","GetWindowThreadProcessId","SetWindowsHookExW","GetActiveWindow","SetWindowSubclass"):
            content = content.replace("PosterWindowMessages."+name+"(", "RegistrationFaults."+name+"(")
        observer.write_text(content)
    if desktop:
        if (src/"PosterWindowMessages.cs").exists():
            shutil.copyfile(src/"PosterWindowMessages.cs",target/"PosterWindowMessages.cs")
        shutil.copyfile(here/"WindowsFocus/Desktop.cs",target/"Desktop.cs")
    else:
        shutil.copyfile(here/"PosterFocusHost.cs",target/"PosterFocusHost.cs")
    if pipe_stall or requested == "apply-stall":
        methods.append(method(session,"async Task WriteInput("))
    draw = method(session, "public bool Draw(Rect rect)")
    guard_start = draw.index("if(Volatile.Read(ref browserClose)")
    guard_end = draw.index("if(openingClaimed&&e.type==EventType.Repaint",guard_start)
    methods += [method(session, "public bool Cancel()"), method(session, "public bool TryReadWindowBounds("),
                method(session, "void ObserveHostViewport(")]
    # Observe the packets enqueued by the selected checkout's sender.
    route = method(session, "void RouteChromiumInput(")
    methods.append(route.replace("Rect local){", "Rect local){if(e.type!=EventType.Repaint)Routed.Add(e.type);", 1))
    send = next(head for head in ("bool Send(object value,", "bool Send(object value)", "void Send(object value)") if head in session)
    for helper in ("async Task QueueRelease(", "async Task QueueWhenFull("):
        if helper in session:
            methods.append(method(session,helper))
    methods.extend(method(session, signature) for signature in (send, "bool RequestViewport("))
    methods.extend(row for row in session.splitlines() if "HashSet<KeyCode> heldGuestKeys=" in row or "bool pointerReleaseOutside;" in row)
    extent = session.index("internal static float RequiredViewportExtent(")
    methods.append(session[extent:session.index(";",extent)+1])
    methods.append(method(session, "void DrawLastPoster(") if "void DrawLastPoster(" in session else
                   "void DrawLastPoster(Rect rect){}")

    # Use the complete Take/admit/upload/return block, including the original
    # method's early return on a superseded epoch. The queue observer changes
    # receiveEpoch after the real Take and before control returns to this block.
    begin = draw.index("if(!awaitMatchingBeat&&epoch.Frames.Take(")
    end = draw.index("// The real WebView frame always wins.",begin)
    retained = (method(draw,"if(retainingViewport&&!CurrentViewportReady(") if
                "if(retainingViewport&&!CurrentViewportReady(" in draw else "")
    if_presented = draw.index("if(presenter.Draw(area,q))")
    presented_end = draw.index("if(Volatile.Read(ref openingRevealDrawAck)",if_presented)
    release = draw.index("var requested=Volatile.Read(ref inFlight);",presented_end)
    release_end = draw.index("var photoControl=",release)
    dispatch = method(draw,"if(ownedChromium){")
    fallback = ("else " + method(draw, "if(retainingViewport){") + "else DrawLastPoster(rect);"
                if "else if(retainingViewport){" in draw else "else DrawLastPoster(rect);")
    methods.append("public bool Draw(Rect rect){var e=Event.current;"+draw[guard_start:guard_end]+"""
        if(e.type==EventType.Repaint){
        var area=rect;var epoch=Volatile.Read(ref receiveEpoch);float paintScale=Prefs.UIScale;
        bool awaitMatchingBeat=false,fresh=false;
        long seq=0,take=0;double uploadMs=0;
        PixelQuad Quad()=>SurfaceQuad(area,paintScale);
        void SetAreaSize(int w,int h){area=new Rect(0,0,w/paintScale,h/paintScale);}
        var q=Quad();
        """ + draw[begin:end] + retained + """
        if(displayEpoch!=null){SetAreaSize(displayEpoch.Width,displayEpoch.Height);q=Quad();}
        """ + draw[if_presented:presented_end] + """
            firstPresent=1;DrawCount++;hasPaintedRect=true;paintedRect=area;
            NativePhotoUpdates++;DirectoryPaints++;
        """ + draw[release:release_end] + """
        }""" + fallback + """
        }
        """ + dispatch + "return false;}")
    mode = "opening" if pipe_stall or requested == "poster-desktop" else requested
    if requested == "apply-stall":
        mode = "apply-result"
    elif registration:
        mode = "poster-focus"
    if mode in ("poster-focus", "opening", "poster", "disconnect", "apply-close", "apply-result", "backpressure"):
        methods[-1] = draw
        methods.extend(method(session, signature) for signature in
                       ("internal void ClaimOpening(", "void StartPreparedSettings(", "void SendOpeningProgress("))
        poster = session[session.index("internal static class V107OpeningPoster"):session.index("internal static byte[] Read(string renderer")]
        (target/"Poster.cs").write_text("using UnityEngine;\nnamespace RatkinSettingsEntryProof;\n" + poster + "}\n")
        shutil.copyfile(src/"V107StartupGate.cs",target/"V107StartupGate.cs")
        shutil.copyfile(here/"OpeningHost.cs",target/"OpeningHost.cs")
    if mode in ("poster-focus", "disconnect", "apply-close", "apply-result"):
        methods.extend(method(session, name) for name in ("async Task ReadFrames(", "internal static int DirectoryFrameStamp("))
        start = session.index("internal static bool PhotoControlIsCurrent(")
        methods.append(session[start:session.index(";", start)+1])
        photo = (src / "V107NativePhotoMount.cs").read_text(encoding="utf-8")
        (target / "Aperture.cs").write_text("using System.Text.Json;\nnamespace SettingsPresentation;\n" +
                                          method(photo, "internal sealed record WebPhotoAperture"))
        for name in ("BrowserPaintPixels.cs", "V107OpeningCorners.cs"):
            shutil.copyfile(src/name,target/name)
        shutil.copyfile(here/"DisconnectHost.cs",target/"DisconnectHost.cs")
    if mode in ("poster-focus", "apply-close", "apply-result"):
        methods.append(method(session, "void HandleSettingsRequests("))
        if "void DisposeSession(" in session:
            methods.append(method(session, "void DisposeSession("))
        else:
            methods.append(method(session, "public void DiscardUnappliedAndDispose("))
        if "void ReportClosingApplyFailure(" in session:
            methods.append(method(session, "void ReportClosingApplyFailure("))
        shutil.copyfile(here/"ApplyCloseHost.cs",target/"ApplyCloseHost.cs")
    source = "using System.Threading.Channels;\nusing System.Buffers.Binary;\nusing System.Diagnostics;\nusing SettingsPresentation;\nusing UnityEngine;\nusing Verse;\nnamespace RatkinSettingsEntryProof;\n"
    source += method(opening, "internal readonly record struct V107OpeningViewport") + "\n"
    source += "partial class DevelopmentHtmlSession " + interfaces + "{\n" + "\n".join(methods) + "\n}"
    (target / "Viewport.cs").write_text(source, encoding="utf-8")
    for name in ("SettingsEntryRoute.cs","HtmlFramePresenter.cs","PixelMount.cs","LatestHtmlFrameQueue.cs","ExactFrameBufferPool.cs"):
        shutil.copyfile(src/name,target/name)
    programs = {"texture": "TextureProgram.cs", "input": "InputProgram.cs", "opening": "OpeningProgram.cs",
                "poster": "PosterProgram.cs", "poster-focus": "PosterProgram.cs", "disconnect": "DisconnectProgram.cs", "apply-close": "ApplyCloseProgram.cs",
                "backpressure": "BackpressureProgram.cs", "apply-result": "ApplyResultProgram.cs"}
    program = "Program.cs" if mode is None else programs[mode]
    if requested == "poster-desktop":
        program = "PosterDesktopProgram.cs"
    if registration:
        program = "PosterRegistrationProgram.cs"
    if pipe_stall:
        program = "PipeStallProgram.cs"
    if requested == "apply-stall":
        program = "ApplyStallProgram.cs"
    shutil.copyfile(here/program,target/"Program.cs")
    for name in ("Host.cs","test.csproj"):
        shutil.copyfile(here/name,target/name)
    if mode == "apply-result":
        shutil.copyfile(here/"SettingsResultStore.cs",target/"SettingsResultStore.cs")
        for name in ("SettingsBook.cs","V107SettingsData.cs"):
            shutil.copyfile(src/name,target/name)
        shot = next(line for line in (src/"PhotoPlayer.cs").read_text().splitlines() if "record struct PhotoShot(" in line)
        (target/"PhotoShot.cs").write_text("namespace SettingsPresentation;\n"+shot)
    if mode == "backpressure" or pipe_stall or requested == "apply-stall":
        host = (target/"Host.cs").read_text()
        field = next(line for line in session.splitlines() if "Channel<byte[]> outgoing=" in line)
        fixture = next(line for line in host.splitlines() if "Channel<byte[]> outgoing=" in line)
        (target/"Host.cs").write_text("using System.Threading.Channels;\n"+host.replace(fixture,field))
    flags = ["-p:DefineConstants=LIVE_PIPE"] if mode == "disconnect" else []
    if mode in ("poster-focus", "apply-close", "apply-result"):
        flags = ["-p:DefineConstants=LIVE_PIPE%3BAPPLY_CLOSE" +
                 ("%3BDIRECT_DISPOSE" if "void DisposeSession(" not in session else "")]
    if requested == "apply-stall":
        flags[0]+="%3BRESULT_STALL"
    if pipe_stall:
        flags = ["-p:DefineConstants=SLOW_PIPE"]
    if hover_stall:
        flags += ["--", "hover"]
    if registration and "SetWindowSubclass" in (src/"PosterFocusPress.cs").read_text():
        flags[0] += "%3BHAS_SUBCLASS"
    if registration and desktop:
        flags[0] += "%3BREAL_ACTIVATION"
    if mode == "poster-focus" and not registration:
        flags += ["--", "focus"]
    sys.exit(subprocess.run([os.environ.get("DOTNET","dotnet"),"run","--project",folder,"-p:NuGetAudit=false",*flags]).returncode)
