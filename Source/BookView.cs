using GameUi.Translation;
using UnityEngine;
using Verse;
namespace SettingsPresentation;

internal interface IBookMount { Rect Arrange(float width,out Vector2 canvas); void Draw(); }
internal interface IBookPaper : IDisposable { Texture2D For(Rect rect,bool binding,float scale); }
internal sealed record ChangeCardColors(Color Paper,Color Edge,Color Shadow,Color Row,Color Ink,Color Before,Color Arrow,Color Scroll);
public sealed record BookTheme(Color Binding,Color Paper,Color Ink,Color Accent,Color Edge,Color Badge,
    Texture2D Symbols,float BindingFraction=.36f,float RevealSeconds=.36f,float FoldSeconds=.26f,bool ReducedMotion=false, Texture2D PaperPrint=null, Texture2D BindingPrint=null, Font HeadingFont=null,
    float StackBelow=440,float PhotoAspect=1.44f,Color? ChapterInk=null,Color? ChapterType=null,Color? RowPaper=null, float CardAngle=-.7f,Color? ChapterHover=null,Color? ItemHover=null,Texture2D PaperRim=null,Color? ControlHover=null,Color? ApplyHover=null,Color? UndoHover=null){
    internal IBookPaper CoverPaper {get;init;}
    internal IBookMount Mount {get;init;}
    internal Font BodyFont {get;init;}
    internal Texture2D TitleMark {get;init;}
    internal Texture2D TitleArtwork {get;init;}
    internal IBookTitle TitleSweep {get;init;}
    internal Texture2D TitleInk {get;init;}
    internal Texture2D Tape {get;init;}
    internal Color? SpineEdge {get;init;}
    internal Texture2D CloseMark {get;init;}
    internal Color? PhotoBorder {get;init;}
    internal Color? PhotoSurface {get;init;}
    internal Color? PhotoFirstShadow {get;init;}
    internal Color? PhotoFarShadow {get;init;}
    internal Color? TitleMarkInk {get;init;}
    internal Texture2D FooterCorner {get;init;}
    internal ChangeCardColors ChangeCard {get;init;}
    internal (Color Face,Color Edge,Color Ink,Color Hover,Color Pressed)? CloseColors {get;init;}
    internal Color? BadgeBorder {get;init;}
    internal Color? BadgeShadow {get;init;}
    internal Color? BadgeGlint {get;init;}
    internal Color? BadgeDigits {get;init;}
}
public sealed record BookWords(string Title,string Undo,string Apply,string Off,string On,string Restart,string Unavailable,string Photo,string Custom=""){internal string Close {get;init;} internal string ChangesToApply {get;init;} internal string ChangesToUndo {get;init;} internal string DefaultCaption {get;init;}}
public sealed class BookView : IDisposable {
    readonly SettingChapter[] chapters;
    readonly SettingsDraft draft;
    readonly BookTheme theme;
    internal Font NativeBodyFont=>theme.BodyFont;
    internal (float W,float H,float Right,float Top,float Angle,float Parent) TapeGeometry=(55,18,.05f,-10,9,-.7f);
    internal Func<float,float,Rect> CloseGeometry; internal Action<Rect> TapePainter;
    readonly BookWords words;
    readonly ChangeCardColors card;
    SettingRow numberRow;
    string numberInput,numberInitial;
    bool numberFocus;
    Vector2 numberOrigin,numberXAxis,numberYAxis;
    const string NumberControl="SettingsPresentation.ValueEditor";
    readonly PhotoPlayer player;
    BookActorSlot liveActor;
    LivePhotoPaper livePaper;
    string liveInitialScene;
    Func<string,float,SettingsDraft,(string Scene,float Value)> liveSelection;
    bool previewInitialized,disposed;
    readonly Dictionary<(int,bool),GUIStyle> styles=new();
    readonly Dictionary<int,GUIStyle> headings=new();
    readonly float[] openness;
    readonly Motion[] chapterFold, chapterHover;
    readonly Motion[][] rowHover;
    readonly Dictionary<int,Motion> buttons=new();
    Motion photoFold,photoFade,thumbTravel,badgeHover;
    SettingRow stepping;
    float stepBegan,badgePulseAt;
    int stepDirection;
    GUIStyle numberStyle,softSurface;
    Texture2D softMask;
    void SoftPanel(Rect rect,Color face,Color edge,float line=1.5f){
        if(Event.current.type!=EventType.Repaint || rect.width<=2*line || rect.height<=2*line)return;
        if(softSurface==null){
            // A reusable nine-slice with a feather at the actual edge, independent of panel size.
            const int side=18,radius=5;
            softMask=new Texture2D(side,side,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[side*side];
            for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                float u=Math.Min(x+.5f,side-x-.5f),v=Math.Min(y+.5f,side-y-.5f);
                float dx=Math.Max(radius-u,0),dy=Math.Max(radius-v,0);
                float distance=Math.Max(radius-MathF.Sqrt(dx*dx+dy*dy),Math.Min(u,v));
                if(dx>0&&dy>0)distance=radius-MathF.Sqrt(dx*dx+dy*dy);
                byte alpha=(byte)Math.Round(255*Mathf.Clamp01(distance*.72f));
                pixels[y*side+x]=new Color32(255,255,255,alpha);
            }
            softMask.SetPixels32(pixels);softMask.Apply(false,true);
            softSurface=new GUIStyle{border=new RectOffset(7,7,7,7)};
            softSurface.normal.background=softMask;
        }
        var tint=GUI.color;
        try{
            GUI.color=new Color(edge.r,edge.g,edge.b,edge.a*tint.a);
            softSurface.Draw(rect,GUIContent.none,false,false,false,false);
            GUI.color=new Color(face.r,face.g,face.b,face.a*tint.a);
            softSurface.Draw(rect.ContractedBy(line),GUIContent.none,false,false,false,false);
        }finally{GUI.color=tint;}
    }
    readonly Dictionary<int,Motion> hoverInk=new();
    readonly bool[] footerHovered=new bool[2];
    readonly float[] footerHoverStart=new float[2];
    readonly Motion[] rockerScale=new Motion[2];
    readonly List<int> keys=new(32);
    int pressedId=-1;
    int open=-1, focus, selectedChapter=-1, selectedIndex=-1;
    float photoOpen;
    SettingRow switchRow;float thumb;
    bool keyboard, restart;
    Vector2 scroll;
    string valueText="",pendingText="";
    float lastValue=float.NaN;
    int lastPending=-1,summaryOwner=-1,summaryRevision=-1;
    float summaryScroll,summaryContentHeight,summaryWidth;
    Rect summaryRect,summaryBridge;
    float summaryScrollLimit;
    GUIStyle summaryStyle;
    readonly List<(GUIContent Label,string Before,string After,float PairWidth,float Height)> summaryRows=new();
    float summaryOpened;
    SettingRow Selected => selectedChapter<0?null:chapters[selectedChapter].Entries[selectedIndex];
    public BookView(SettingChapter[] chapters,Action save,BookTheme theme,BookWords words,string manifest) {
        this.chapters=chapters;this.theme=theme;this.words=words;
        card=theme.ChangeCard??new(theme.RowPaper??theme.Paper,theme.Edge,Color.Lerp(theme.Edge,theme.Binding,.6f),
            Color.Lerp(theme.Binding,theme.Paper,.76f),theme.Ink,Color.Lerp(theme.Ink,theme.Edge,.3f),theme.Accent,theme.Edge);
        draft=new SettingsDraft(chapters,save);openness=new float[chapters.Length];
        player=new PhotoPlayer(manifest,theme.ReducedMotion?0:theme.RevealSeconds,still:theme.ReducedMotion);
        chapterFold=new Motion[chapters.Length];chapterHover=new Motion[chapters.Length];
        rowHover=chapters.Select(ch=>new Motion[ch.Entries.Length]).ToArray();
    }
    public BookView(SettingChapter[] chapters,Action save,BookTheme theme,BookWords words,string manifest,
                    BookPreviewProvider provider) : this(chapters,save,theme,words,manifest) {
        if(provider!=null)BindLivePhoto(provider.OpenSource(),provider.InitialScene);
    }
    internal void BindLivePhoto(IBookActorSource source,string initialScene,
                                Func<string,float,SettingsDraft,(string Scene,float Value)> select=null,
                                LivePhotoPaper paper=null){
        if(liveActor!=null)throw new InvalidOperationException("The book already owns a preview session.");
        liveActor=new BookActorSlot(source);
        liveInitialScene=initialScene;
        liveSelection=select;
        livePaper=paper;
        previewInitialized=false;
    }
    // CSS timing curves sampled from control points in the approved skin.
    struct Motion {
        float start,goal,began;
        public void Snap(float value){start=goal=value;}
        public static float Ease(float u,float x1,float y1,float x2){
            float lo=0,hi=1;
            for(int i=0;i<10;i++){float t=(lo+hi)*.5f,inv=1-t;
                float x=3*inv*inv*t*x1+3*inv*t*t*x2+t*t*t;
                if(x<u)lo=t;else hi=t;
            }
            float k=(lo+hi)*.5f,m=1-k;
            return 3*m*m*k*y1+3*m*k*k+k*k*k;
        }
        public float Value(float target,float now,float duration,float x1=.23f,float y1=1,float x2=.32f){
            float u=duration<=0?1:Math.Clamp((now-began)/duration,0,1);
            float current=goal;
            if(start!=goal && u<1)current=start+(goal-start)*Ease(u,x1,y1,x2);
            if(goal!=target){start=current;goal=target;began=now;}
            return duration<=0?target:current;
        }
    }
    GUIStyle Style(int size,bool bold,bool heading){
        size=Math.Clamp(size,10,41);
        if(!styles.TryGetValue((size,bold),out var style))
            styles[(size,bold)]=style=new GUIStyle(Text.CurFontStyle){font=theme.BodyFont??Text.CurFontStyle.font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                alignment=TextAnchor.MiddleLeft,wordWrap=false,clipping=TextClipping.Clip};
        if(!heading || theme.HeadingFont==null)return style;
        if(!headings.TryGetValue(size,out var serif))headings[size]=serif=new GUIStyle(style){font=theme.HeadingFont};
        return serif;
    }
    void Label(Rect r,string s,int size,Color color,bool bold=false,bool heading=false,float zoom=1){
        if(Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(s))return;
        var style=Style(size,bold,heading);
        while(size>10 && TextWidth(s,style)>r.width){style=Style(--size,bold,heading);}
        var prev=GUI.color;var matrix=GUI.matrix;
        try {
            GUI.color=color;
            if(zoom!=1)GUIUtility.ScaleAroundPivot(new Vector2(zoom,zoom),new Vector2(r.x,r.center.y));
            GUI.Label(r,s,style);
        }finally{GUI.color=prev;if(zoom!=1)GUI.matrix=matrix;}
    }
    readonly Dictionary<(string,GUIStyle),float> widths=new();
    float TextWidth(string s,GUIStyle style){
        var key=(s,style);
        if(!widths.TryGetValue(key,out var v))widths[key]=v=style.CalcSize(new GUIContent(s)).x;
        return v;
    }
    static readonly string[] Signs={"○","Ⅰ","−","+","○","✧","◉","◇","↗","□","×","✓","↶"};
    static readonly string[] Digits={"0","1","2","3","4","5","6","7","8","9"};
    void Symbol(Rect r,int index,Color c){
        if(index<0)return;
        if(theme.Symbols==null){
            if(index==13){Fill(r,c);return;}
            if(index==15)return;
            string glyph=index>=16&&index<26?Digits[index-16]:index<Signs.Length?Signs[index]:"";
            if(glyph.Length>0)Label(r,glyph,Math.Min(16,(int)r.height),c,true);
            return;
        }
        var prev=GUI.color;GUI.color=c;
        GUI.DrawTextureWithTexCoords(r,theme.Symbols,new Rect((index%8)/8f,1-(index/8+1)/4f,1/8f,1/4f),true);
        GUI.color=prev;
    }
    static void Fill(Rect r,Color c)=>Widgets.DrawBoxSolid(r,c);
    bool Hit(Rect r,int id,bool enabled=true){
        if(enabled) keys.Add(id);
        var input=Event.current;
        if(enabled && GUI.enabled && input.button==0 && input.type is EventType.MouseDown or EventType.MouseUp && (id==8002?CloseOver(r):Mouse.IsOver(r))){
            bool down=input.type==EventType.MouseDown;
            if(down)pressedId=id;
            if(pressedId==id){
                // Native GUI.Button remembers the exact press rectangle. Keep its local rectangle
                // stable while the directory moves and clip input to the current control bounds.
                Widgets.BeginGroup(r);
                bool click;
                try{click=Widgets.ButtonInvisible(new Rect(0,0,4096,4096),false);}
                finally{Widgets.EndGroup();}
                if(click){pressedId=-1;focus=id;keyboard=false;return true;}
            }
        }
        if(enabled && keyboard && focus==id && Event.current.type==EventType.KeyDown &&
           Event.current.keyCode is KeyCode.Space or KeyCode.Return or KeyCode.KeypadEnter){
            Event.current.Use();return true;
        }
        return false;
    }
    bool Button(Rect r,int id,int icon,string label,bool active,bool enabled=true){
        bool over=enabled && Mouse.IsOver(r);
        buttons.TryGetValue(id,out var move);
        float shift=move.Value(over?(Input.GetMouseButton(0)?2:id>=8000?0:-2):0,Time.realtimeSinceStartup,theme.ReducedMotion?0:id>=8000?.170f:.145f);
        buttons[id]=move;
        var face=new Rect(r.x,r.y+shift,r.width,r.height);
        var edge=active?theme.Ink:theme.Edge;
        hoverInk.TryGetValue(id,out var inkMove);
        float ht=inkMove.Value(over?1:0,Time.realtimeSinceStartup,theme.ReducedMotion?0:id>=8000?.160f:.135f);hoverInk[id]=inkMove;
        float depth=!enabled || over && Input.GetMouseButton(0)?0:id==8001?3:id==8000?2:2+2*ht;
        if(depth>0)Fill(new Rect(face.x,face.y+depth,face.width,face.height),edge);
        Color bg=active?theme.Accent:theme.Paper;
        Color highlight=(id==8001?theme.ApplyHover:id==8000?theme.UndoHover:theme.ControlHover)??bg;
        SoftPanel(face,Color.Lerp(bg,highlight,ht),keyboard&&focus==id?theme.Ink:edge);
        var color=!enabled?theme.Edge:active?Color.white:theme.Ink;
        float s=Math.Min(22,face.height-6),x=string.IsNullOrEmpty(label)?face.center.x-s/2:face.x+5;
        float iconShift=0;
        if(id is 8000 or 8001){
            int slot=id-8000;
            if(over && !footerHovered[slot])footerHoverStart[slot]=Time.realtimeSinceStartup;
            footerHovered[slot]=over;
            float elapsed=(Time.realtimeSinceStartup-footerHoverStart[slot])/.190f;
            if(over && !theme.ReducedMotion && elapsed<1){
                float f=elapsed<.45f?elapsed/.45f:(elapsed-.45f)/.55f;
                float eased=Motion.Ease(Math.Clamp(f,0,1),.23f,1,.32f);
                iconShift=-2*(elapsed<.45f?eased:1-eased);
            }
            s=Math.Min(16,face.height-4);
            float labelWidth=string.IsNullOrEmpty(label)?0:Math.Min(TextWidth(label,Style(14,true,false)),face.width-30);
            x=face.center.x-(5+5+s+4+labelWidth)/2;
            var matrix=GUI.matrix;var centre=new Vector2(x+2.5f,face.center.y);
            GUIUtility.RotateAroundPivot(45,centre);
            Fill(new Rect(centre.x-1.8f,centre.y-1.8f,3.6f,3.6f),new Color(color.r,color.g,color.b,.45f*color.a));
            GUI.matrix=matrix;x+=10;
        }
        Symbol(new Rect(x+iconShift,face.center.y-s/2,s,s),icon,color);
        if(!string.IsNullOrEmpty(label))Label(new Rect(x+s+2,face.y,Math.Max(0,face.xMax-x-s-5),face.height),label,id>=8000?14:15,color,true);
        return Hit(r,id,enabled);
    }
    Motion closeHover, closePress;
    internal bool ShowClose {get;set;}
    internal bool HostPointerAllowed {get;set;}
    bool CloseOver(Rect hit)=>HostPointerAllowed && hit.Contains(Event.current.mousePosition);
    void PaintClose(Rect hit,float now){
        var colors=theme.CloseColors??(theme.Paper,theme.Edge,theme.Ink,theme.Binding,theme.Badge);
        bool hot=CloseOver(hit)||keyboard&&focus==8002;
        if(externalClose!=null){externalClose(hit,hot,hot&&pressedId==8002,theme.ReducedMotion);return;}
        float hover=closeHover.Value(hot?1:0,now,theme.ReducedMotion?0:.15f);
        float press=closePress.Value(hot && pressedId==8002?1:0,now,theme.ReducedMotion?0:.09f);
        float size=32*Mathf.Lerp(1+.06f*hover,.93f,press);
        var centre=hit.center+new Vector2(0,Mathf.Lerp(-2*hover,2,press));
        var face=new Rect(centre.x-size/2,centre.y-size/2,size,size);
        var tint=Color.Lerp(Color.Lerp(colors.Face,colors.Hover,hover),colors.Pressed,press);
        if(theme.CloseMark!=null){
            var previous=GUI.color;
            try{
                var shape=new Rect(0,0,.5f,1);
                GUI.color=colors.Edge;GUI.DrawTextureWithTexCoords(face,theme.CloseMark,shape,true);
                GUI.color=tint;GUI.DrawTextureWithTexCoords(face.ContractedBy(1.4f),theme.CloseMark,shape,true);
                GUI.color=colors.Ink;GUI.DrawTextureWithTexCoords(face,theme.CloseMark,new Rect(.5f,0,.5f,1),true);
            }finally{GUI.color=previous;}
        }else{
            RoundPaper(face,colors.Edge,9*size/32);RoundPaper(face.ContractedBy(1.4f),tint,8*size/32);
            float width=TextWidth("×",Style(20,true,false));
            Label(new Rect(centre.x-width*.5f,face.y,width+1,face.height),"×",20,colors.Ink,true);
        }
    }
    internal bool CloseRequested {get;private set;}
    internal bool FinishHostNumber(bool commit){
        if(numberRow==null)return false;
        FinishNumber(commit);
        return true;
    }
    void FinishNumber(bool commit){
        var row=numberRow;
        if(row==null)return;
        numberRow=null;
        if(draft.FinishNumberEdit(row,numberInitial,numberInput,commit) && ReferenceEquals(row,Selected))SetFilm(Time.realtimeSinceStartup);
        GUI.FocusControl(null);
    }
    void NumberInputBoundary(){
        if(numberRow==null)return;
        var input=Event.current;
        if(input.type==EventType.MouseDown){
            var p=GUIUtility.GUIToScreenPoint(input.mousePosition)-numberOrigin;
            if(Vector2.Dot(p,numberXAxis)<0 || Vector2.Dot(p,numberXAxis)>numberXAxis.sqrMagnitude ||
                Vector2.Dot(p,numberYAxis)<0 || Vector2.Dot(p,numberYAxis)>numberYAxis.sqrMagnitude)FinishNumber(true);
        }else if(input.type==EventType.KeyDown && input.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape or KeyCode.Tab){
            FinishNumber(input.keyCode!=KeyCode.Escape);
            if(input.keyCode!=KeyCode.Tab)input.Use();
        }
    }
    void NumberField(Rect r,SettingRow row,float value){
        if(numberRow==null){
            var label=r;var color=theme.Ink;
            if(!theme.ReducedMotion && ReferenceEquals(stepping,row)){
                float t=Math.Clamp((Time.realtimeSinceStartup-stepBegan)/.15f,0,1);
                float progress=t>=1?1:Motion.Ease(t,.24f,.8f,.3f);
                label.y-=stepDirection*7*(1-progress);color.a*=.48f+.52f*progress;
            }
            Label(label,valueText,17,color,true);
            if(!Hit(r,7102))return;
            numberRow=row;numberInitial=numberInput=row.EditNumber(value);numberFocus=true;
        }
        if(!ReferenceEquals(row,numberRow))return;
        var corner=new Vector2(r.x,r.y);
        numberOrigin=GUIUtility.GUIToScreenPoint(corner);
        numberXAxis=GUIUtility.GUIToScreenPoint(corner+Vector2.right*r.width)-numberOrigin;
        numberYAxis=GUIUtility.GUIToScreenPoint(corner+Vector2.up*r.height)-numberOrigin;
        if(numberStyle==null){
            numberStyle=new GUIStyle(GUI.skin.textField){alignment=TextAnchor.MiddleCenter,fontSize=17,padding=new RectOffset(1,1,0,0)};
            foreach(var state in new[]{numberStyle.normal,numberStyle.active,numberStyle.focused,numberStyle.hover}){
                state.background=null;state.textColor=theme.Ink;
            }
        }
        SoftPanel(r,theme.Paper,theme.Edge);
        float unitWidth=string.IsNullOrEmpty(row.Suffix)?0:Math.Min(r.width*.4f,TextWidth(row.Suffix,Style(15,true,false))+1);
        var entry=new Rect(r.x,r.y,Math.Max(1,r.width-unitWidth),r.height);
        if(unitWidth>0)Label(new Rect(entry.xMax,r.y,unitWidth,r.height),row.Suffix,15,theme.Ink,true);
        GUI.SetNextControlName(NumberControl);
        numberInput=GUI.TextField(entry,numberInput,48,numberStyle);
        if(numberFocus){
            GUI.FocusControl(NumberControl);numberFocus=false;
            var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl);
            editor.SelectAll();
        }else if(Event.current.type==EventType.Repaint && GUI.GetNameOfFocusedControl()!=NumberControl)FinishNumber(true);
    }
    void Pick(int c,int i,float now){
        if(selectedChapter==c && selectedIndex==i)return;
        FinishNumber(true);
        selectedChapter=c;selectedIndex=i;lastValue=float.NaN;
        SetFilm(now);
    }
    void SetFilm(float now){
        var row=Selected;
        float value=row?.Store==null?0:draft.Get(row.Id); var shot=row?.DraftPreview?.Invoke(draft,value)??row?.Preview?.Invoke(value)??(supportsOverview&&row==null?new PhotoShot("overview"):default);
        var live=liveSelection?.Invoke(row?.Id,value,draft)??
            (row==null&&liveInitialScene!=null?(liveInitialScene,value):(shot.Clip,value));
        previewInitialized=true;
        if(liveActor?.Select(live.Item1,live.Item2)==true){player.Fold();player.Folded();return;}
        if(shot.Clip!=null)player.Select(shot,now);else player.Fold();
    }
    Action<Rect> externalDirectory;
    Action<Rect,bool,bool,bool> externalClose;
    bool supportsOverview;
    public void BindDirectory(Action<Rect> draw,Action<Rect,bool,bool,bool> drawClose) {
        externalDirectory=draw ?? throw new ArgumentNullException(nameof(draw));
        externalClose=drawClose;
        supportsOverview=true;
        SetFilm(Time.realtimeSinceStartup);
    }
    public bool SelectFromDirectory(string settingId) {
        for(int c=0;c<chapters.Length;c++)
            for(int row=0;row<chapters[c].Entries.Length;row++)
                if(chapters[c].Entries[row].Id==settingId){Pick(c,row,Time.realtimeSinceStartup);return true;}
        return false;
    }
    void Toggle(int c,float now){
        open=open==c?-1:c;
    }
    public void Draw(Rect rect){
        NumberInputBoundary();
        var oldColor=GUI.color;GUI.color=Color.white;
        Widgets.BeginGroup(rect);
        try {
            if(theme.Mount==null)Layout(rect.width,rect.height);
            else DrawMounted(rect.size);
        } finally { if(Event.current.rawType==EventType.MouseUp)pressedId=-1;Widgets.EndGroup();GUI.color=oldColor; }
    }
    void DrawMounted(Vector2 available){
        if(available.x<=0 || available.y<=0)return;
        var page=theme.Mount.Arrange(available.x,out var canvas);
        float zoom=Math.Min(available.x/canvas.x,available.y/canvas.y);
        var extent=canvas*zoom;
        Widgets.BeginGroup(new Rect((available-extent)*.5f,extent));
        var matrix=GUI.matrix;
        try {
            GUIUtility.ScaleAroundPivot(new Vector2(zoom,zoom),Vector2.zero);
            if(Event.current.type==EventType.Repaint)theme.Mount.Draw();
            Widgets.BeginGroup(page);
            try{Layout(page.width,page.height);}
            finally{Widgets.EndGroup();}
        }finally{GUI.matrix=matrix;Widgets.EndGroup();}
    }
    void Layout(float w,float h){
        var now=Time.realtimeSinceStartup;
        if(liveActor!=null&&!previewInitialized)SetFilm(now);
        keys.Clear();
        var e=Event.current;
        if(e.type==EventType.ScrollWheel && summaryOwner>=0 && Mouse.IsOver(summaryRect)){
            summaryScroll=Math.Clamp(summaryScroll+e.delta.y*22,0,summaryScrollLimit);e.Use();
        }
        bool stack=w<theme.StackBelow, repaint=e.type==EventType.Repaint;
        float rail=stack?w:Math.Clamp(w*theme.BindingFraction,142,w*.47f), rh=stack?Math.Max(90,h*.4f):h;
        var closeHit=CloseGeometry?.Invoke(w,stack?rh:0)??new Rect(w-54,stack?rh+10:10,42,42);
        if(ShowClose && Hit(closeHit,8002,true))CloseRequested=true;
        bool mounted=theme.Mount!=null;
        float rowH=mounted?28.3f:stack?24:28, chapterH=mounted?(stack?49.3f:Math.Max(58,21+1.18f*Math.Clamp((w+48)*.031f,24,35))):stack?32:58;
        Fill(new Rect(0,0,w,h),theme.Paper);Fill(new Rect(0,0,rail,rh),theme.Binding);
        if(repaint){
            var left=new Rect(0,0,rail,rh);
            var stage=stack?new Rect(0,rh,w,Math.Max(0,h-rh-71)):new Rect(rail,0,w-rail,Math.Max(0,h-71));
            float scale=Math.Max(.5f,Math.Abs(GUI.matrix.m00));
            var bindingTexture=theme.CoverPaper!=null?theme.CoverPaper.For(left,true,scale):theme.BindingPrint;
            if(bindingTexture!=null)GUI.DrawTexture(left,bindingTexture);
            if(stage.height>0){
                var paperTexture=theme.CoverPaper!=null?theme.CoverPaper.For(stage,false,scale):theme.PaperPrint;
                if(paperTexture!=null)GUI.DrawTexture(stage,paperTexture);
            }
        }
        if(mounted && theme.SpineEdge.HasValue)Fill(stack?new Rect(0,rh-2,w,2):new Rect(rail-2,0,2,rh),theme.SpineEdge.Value);
        bool printedTitle=theme.TitleArtwork!=null;
        float titleInset=stack?17:27;
        var titleIcon=printedTitle?new Rect(titleInset,stack?9:26,31,32):new Rect(21,16,22,22);
        if(theme.TitleMark==null){if(!printedTitle)Symbol(titleIcon,15,theme.Accent);}
        else if(repaint){
            var tint=GUI.color;
            GUI.color=theme.TitleMarkInk??theme.Ink;
            GUI.DrawTexture(titleIcon,theme.TitleMark,ScaleMode.ScaleToFit,true);
            GUI.color=tint;
        }
        if(printedTitle && repaint){
            float available=Math.Max(1,Math.Min(415,rail-titleIcon.xMax-23));
            var wordmark=new Rect(titleIcon.xMax+9,titleIcon.center.y-available*((float)theme.TitleArtwork.height/theme.TitleArtwork.width)*.5f,available,available*((float)theme.TitleArtwork.height/theme.TitleArtwork.width));
            if(theme.TitleInk!=null)GUI.DrawTexture(new Rect(wordmark.x-wordmark.width*.01f,wordmark.yMax-4,wordmark.width*1.02f,25),theme.TitleInk);
                        // At small physical sizes, patterned ink merges into the outline. Keep the original still wordmark there.
            float screenPixelsPerPoint=MathF.Sqrt(GUI.matrix.m00*GUI.matrix.m00+GUI.matrix.m10*GUI.matrix.m10);
            var art=wordmark.height*screenPixelsPerPoint>=32 ? theme.TitleSweep?.FrameAt(now)??theme.TitleArtwork : theme.TitleArtwork;
            GUI.DrawTexture(wordmark,art,ScaleMode.ScaleToFit,true);
        }else if(!printedTitle)Label(new Rect(48,8,rail-60,40),words.Title,20,theme.Ink,true);
        float total=0;
        for(int c=0;c<chapters.Length;c++){
            openness[c]=chapterFold[c].Value(open==c?1:0,now,theme.ReducedMotion?0:theme.FoldSeconds,.20f,.77f,.20f);
            total+=chapterH+rowH*chapters[c].Entries.Length*openness[c];
        }
        float navTop=printedTitle?(stack?57:w<=780?79:88):(stack?47:77);var viewport=new Rect(0,navTop,rail-5,Math.Max(20,rh-navTop-5));float vw=viewport.width-17;
        if(e.type==EventType.ScrollWheel && viewport.Contains(e.mousePosition)) {
            scroll.y=Math.Clamp(scroll.y+e.delta.y*rowH,0,Math.Max(0,total-viewport.height));
            e.Use();
        }
        if(externalDirectory!=null) externalDirectory(viewport);
        else {
        Widgets.BeginScrollView(viewport,ref scroll,new Rect(0,0,vw,Math.Max(viewport.height,total)),true);
        float y=0;
        for(int c=0;c<chapters.Length;c++){
            var chapter=chapters[c];var head=new Rect(0,y,vw,chapterH);int id=100+c*100;
            bool lit=Mouse.IsOver(head)||keyboard&&focus==id;
            if(open==c)Fill(head,theme.ChapterInk??theme.Accent);
            float hoverPhase=chapterHover[c].Value(lit?1:0,now,theme.ReducedMotion?0:.180f);
            var titleInk=open==c?Color.Lerp(theme.ChapterType??Color.white,Color.white,hoverPhase):Color.Lerp(theme.Ink,theme.ChapterHover??theme.Accent,hoverPhase);
            float chapterInset=printedTitle?(w<=780?17:26):20;
            int chapterSize=printedTitle?(int)Math.Round(Math.Clamp((w+(w<=780?24:48))*.031f,24,35)):26;
            Label(new Rect(chapterInset+3*hoverPhase,y,vw-chapterInset-6,chapterH),chapter.Label,chapterSize,titleInk,true,true,1+.047f*hoverPhase);
            if(Hit(head,id))Toggle(c,now);y+=chapterH;
            float section=rowH*chapter.Entries.Length*openness[c];
            if(section>=1){
                Widgets.BeginGroup(new Rect(0,y,vw,section));
                Fill(new Rect(0,0,vw,section),Color.Lerp(theme.Binding,Color.white,.36f));
                for(int i=0;i<chapter.Entries.Length;i++){
                    var r=new Rect(20,i*rowH,vw-20,rowH);if(selectedChapter==c && selectedIndex==i)Fill(r,theme.RowPaper??theme.Paper);
                    int key=id+i+1;bool hover=Mouse.IsOver(r)||keyboard&&focus==key;
                    float hp=rowHover[c][i].Value(hover?1:0,now,theme.ReducedMotion?0:.180f);
                    Label(new Rect(r.x+6+3*hp,r.y,r.width-11,r.height),chapter.Entries[i].Label,15,Color.Lerp(theme.Ink,theme.ItemHover??theme.Accent,hp),i==selectedIndex&&c==selectedChapter,false,1+.043f*hp);
                    if(c==open && Hit(r,key))Pick(c,i,now);
                }
                Widgets.EndGroup();
            }
            y+=section;
        }
        Widgets.EndScrollView();
        }
        float x=stack?9:rail+18, top=stack?rh+5:12,rw=w-x-15,footer=h-47;
        if(mounted){x=stack?0:rail;top=stack?rh+20:34;rw=w-x;footer=h-71;}
        var sel=Selected;
        bool hasPreview=sel?.Preview!=null || sel?.DraftPreview!=null || supportsOverview&&sel==null;
        bool live=liveActor?.Active==true;
        if(repaint&&!live)player.Update(now);
        bool showPhoto=live||hasPreview&&!player.Missing&&player.Texture!=null;
        float fraction=photoFold.Value(showPhoto?1:0,now,theme.ReducedMotion?0:.330f,.21f,.76f,.25f);
        // A fractional CSS grid track scales both the flexible track and its intrinsic contribution.
        photoOpen=fraction*fraction;
        float opacity=photoFade.Value(showPhoto?1:0,now,theme.ReducedMotion?0:.160f,.25f,.1f,.25f);
        if(photoOpen==0 && (!hasPreview || player.Missing))player.Folded();
        float margin=stack?4:Math.Min(23,rw*.05f), cardW=rw-2*margin;
        if(mounted){margin=stack||w<=780?18:Math.Clamp((w+48)*.04f,18,60);cardW=rw-2*margin;}
        bool cacheStatus=sel?.Id is "warm" or "clear";
        float caption=(cardW<280?91:sel?.Status!=null?86:mounted?74:69)+(cacheStatus?21:0);
        float pw=Math.Max(0,cardW-(mounted?24:20)),ph=Math.Clamp(pw/Math.Max(.1f,theme.PhotoAspect),0,Math.Max(0,footer-top-caption-25));
        float fh=ph*photoOpen,cardH=fh+caption+13;
        float stageBottom=footer-(mounted?(stack?15:27):0);
        var card=new Rect(x+margin,top+(stageBottom-top-cardH)/2,cardW,cardH);
        var upright=GUI.matrix;
        try {
        var (tw,th,end,topOffset,tilt,cardAngle)=TapeGeometry;if(cardAngle!=0)GUIUtility.RotateAroundPivot(cardAngle,card.center);
        Fill(new Rect(card.x+(mounted?7:6),card.y+(mounted?8:7),card.width,card.height),theme.PhotoFarShadow??theme.Edge);
        Fill(new Rect(card.x+(mounted?4:3),card.y+(mounted?5:4),card.width,card.height),theme.PhotoFirstShadow??theme.Binding);
        var paperColor=theme.PhotoSurface??Color.Lerp(theme.Paper,Color.white,.65f);
        SoftPanel(card,paperColor,theme.PhotoBorder??theme.Edge,1.7f);
        var well=new Rect(card.x+(mounted?12:9),card.y+(mounted?12:9),pw,fh);
        if(fh>1){
            var tint=GUI.color;GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*opacity);
            SoftPanel(well,theme.Paper,theme.Edge);
            if(live||player.Texture!=null){
                Widgets.BeginGroup(well.ContractedBy(1));
                try{
                    var aperture=new Rect(0,0,pw-2,Math.Max(1,ph-2));
                    if(live){
                        if(repaint){
                            livePaper?.Draw(aperture,theme.ReducedMotion);
                            liveActor.Paint(aperture);
                        }
                    }
                    else {
                        if(player.Underlay!=null)GUI.DrawTexture(aperture,player.Underlay,ScaleMode.ScaleToFit);
                        GUI.DrawTexture(aperture,player.Texture,ScaleMode.ScaleToFit);
                    }
                }finally{Widgets.EndGroup();}
            }
            GUI.color=tint;
        }
        GUI.matrix=upright;
        if(TapePainter!=null){if(repaint)TapePainter(card);}else {
        var (tx,ty)=SurfaceLayout.AnchorEnd(card.x,card.y,card.width,tw,end,topOffset);
        var (cx,cy)=SurfaceLayout.RotatePoint(tx+tw*.5f,ty+th*.5f,card.center.x,card.center.y,cardAngle);
        var tape=new Rect(cx-tw*.5f,cy-th*.5f,tw,th);
        GUIUtility.RotateAroundPivot(tilt+cardAngle,tape.center);
        if(theme.Tape!=null){if(repaint)GUI.DrawTexture(tape,theme.Tape);}else Fill(tape,theme.Binding);
        GUI.matrix=upright;
        }
        float capY=card.y+fh+14,pad=card.x+14,cw=card.width-28;
        if(sel!=null){
            float actionW=sel.Kind==ControlKind.Step?132:sel.Kind==ControlKind.Command?Math.Min(190,cw*.57f):Math.Min(190,cw*.52f);
            bool wrap=cardW<280;
            var label=new Rect(pad,capY,wrap?cw:cw-actionW-6,wrap?27:44);
            Label(label,sel.Label,mounted?21:19,theme.Ink,true,true);
            var control=new Rect(wrap?pad:card.xMax-14-actionW,capY+(wrap?27:6),wrap?cw:actionW,34);
            Controls(sel,control,now);
            string status=sel.Status?.Invoke();
            if(sel.Selection?.Invoke(draft)==-1)status=words.Custom;
            if(!string.IsNullOrEmpty(status)){
                if(cacheStatus){
                    var lines=status.Split('\n',2);
                    for(int line=0;line<lines.Length;line++)Label(new Rect(pad,control.yMax+1+21*line,cw,21),lines[line],12,theme.Ink);
                }else Label(new Rect(pad,control.yMax+1,cw,21),status,12,theme.Ink);
            }
        }else Label(new Rect(pad,capY,cw,40),words.DefaultCaption??words.Title,19,theme.Ink,true,true);
        } finally {GUI.matrix=upright;}
        float bw=Math.Min(106,(rw-16)/2);
        var undo=new Rect(x+rw-2*bw-10,footer,bw,32);var apply=new Rect(x+rw-bw-3,footer,bw,32);
        if(mounted){
            float inset=stack||w<=780?17:33;
            float applyW=Math.Min(100,Math.Max(54,(rw-2*inset-9)*.52f));
            float undoW=Math.Min(86,Math.Max(54,rw-2*inset-9-applyW));
            apply=new Rect(w-inset-applyW,h-58.5f,applyW,43);
            undo=new Rect(apply.x-9-undoW,apply.y,undoW,43);
        }
        if(draft.Pending!=lastPending){lastPending=draft.Pending;pendingText=lastPending.ToString();badgePulseAt=now;}
        float badgeWidth=Math.Max(28,12*pendingText.Length+10);
        var badge=new Rect(apply.xMax+10-badgeWidth,apply.y-11,badgeWidth,28);
        DrawSummary(w,h,undo,apply,badge);
        if(Button(undo,8000,12,words.Undo,false,draft.Pending>0)){draft.Undo();restart=false;lastValue=float.NaN;SetFilm(now);}
        if(Button(apply,8001,11,words.Apply,draft.Pending>0,draft.Pending>0)){draft.Apply(out restart);SetFilm(now);}
        if(repaint && theme.FooterCorner!=null)
            GUI.DrawTexture(new Rect(w-(stack?17:24),h-19,17,13),theme.FooterCorner,ScaleMode.ScaleToFit,true);
        if(draft.Pending>0 && repaint){
            bool hot=Mouse.IsOver(badge)||Mouse.IsOver(apply)||keyboard&&focus==8001;
            float over=theme.ReducedMotion?0:badgeHover.Value(hot?1:0,now,.175f);
            float u=Math.Clamp((now-badgePulseAt)/.175f,0,1);
            float pulse=1;
            if(!theme.ReducedMotion && u<1){
                float k=Motion.Ease(u,.22f,.78f,.27f);
                pulse=k<=.62f?Mathf.Lerp(.79f,1.10f,k/.62f):Mathf.Lerp(1.10f,1,(k-.62f)/.38f);
            }
            var face=badge;face.y-=over;
            var matrix=GUI.matrix;
            try{
                float scale=pulse*(1+.095f*over);GUIUtility.ScaleAroundPivot(Vector2.one*scale,face.center);
                var shadow=face;shadow.y+=2;
                RoundPaper(shadow,theme.BadgeShadow??theme.Accent,13);
                RoundPaper(face,theme.BadgeBorder??theme.Edge,13);
                var inner=face.ContractedBy(2);RoundPaper(inner,theme.BadgeGlint??theme.Paper,11);
                inner.yMin+=1;RoundPaper(inner,theme.Badge,11);
                for(int i=0;i<pendingText.Length;i++)
                    Symbol(new Rect(face.center.x-pendingText.Length*6+i*12,face.center.y-7.5f,12,15),16+pendingText[i]-'0',theme.BadgeDigits??Color.white);
            }finally{GUI.matrix=matrix;}
        }
        if(ShowClose && repaint){
            PaintClose(closeHit,now);
            if(CloseOver(closeHit))TooltipHandler.TipRegion(closeHit,words.Close);
        }
        if(restart && draft.Pending==0)Label(new Rect(x,footer-19,rw,17),words.Restart,12,theme.Ink);
        if(e.type==EventType.KeyDown && keys.Count>0 && e.keyCode is KeyCode.Tab or KeyCode.DownArrow or KeyCode.UpArrow){
            int dir=e.shift||e.keyCode==KeyCode.UpArrow?-1:1;
            int old=keys.IndexOf(focus);focus=keys[(old<0?(dir>0?0:keys.Count-1):(old+dir+keys.Count)%keys.Count)];
            if(focus>=100&&focus<7000){
                int c=focus/100-1,sub=focus%100;float ty=0;
                for(int j=0;j<c;j++)ty+=chapterH+rowH*chapters[j].Entries.Length*openness[j];
                if(sub>0)ty+=chapterH+(sub-1)*rowH;
                scroll.y=Math.Max(0,Math.Min(scroll.y,ty));scroll.y=Math.Max(scroll.y,ty+chapterH-viewport.height);
            }
            keyboard=true;e.Use();
        }
    }
    string SummaryValue(SettingRow row,float value){
        if(row.Kind==ControlKind.Switch && row.Choices==null)return value==0?words.Off:words.On;
        if(row.Choices!=null && (int)value==value && value>=0 && value<row.Choices.Length)return row.Choices[(int)value];
        return row.Kind==ControlKind.Step?row.EditNumber(value)+row.Suffix:value.ToString("G");
    }
    void RoundPaper(Rect rect,Color color,float radius){
        if(rect.width<=0 || rect.height<=0)return;
        float r=Math.Min(radius,Math.Min(rect.width,rect.height)*.5f);
        if(theme.Symbols==null){
            // Missing skin atlas: retain the shape with solid scan lines.
            float middle=rect.height-2*r;
            if(middle>0)Fill(new Rect(rect.x,rect.y+r,rect.width,middle),color);
            int bands=Math.Max(1,(int)Math.Ceiling(r));
            for(int i=0;i<bands;i++){
                float step=r/bands,dy=r-(i+.5f)*step;
                float inset=r-MathF.Sqrt(Math.Max(0,r*r-dy*dy));
                var band=new Rect(rect.x+inset,rect.y+i*step,rect.width-2*inset,step);
                Fill(band,color);band.y=rect.yMax-(i+1)*step;Fill(band,color);
            }
            return;
        }
        float w=rect.width-2*r,h=rect.height-2*r;
        if(w>0)Fill(new Rect(rect.x+r,rect.y,w,rect.height),color);
        if(h>0){
            Fill(new Rect(rect.x,rect.y+r,r,h),color);
            Fill(new Rect(rect.xMax-r,rect.y+r,r,h),color);
        }
        // Four non-overlapping quadrants of the existing solid disk (symbol 13).
        // The GUI backend multiplies texture tint by GUI.color and ignores borderRadius.
        var previous=GUI.color;
        try{
            GUI.color=color;
            for(int y=0;y<2;y++)for(int x=0;x<2;x++){
                var corner=new Rect(x==0?rect.x:rect.xMax-r,y==0?rect.y:rect.yMax-r,r,r);
                var uv=new Rect((10+x)/16f,(5-y)/8f,1/16f,1/8f);
                GUI.DrawTextureWithTexCoords(corner,theme.Symbols,uv,true);
            }
        }finally{GUI.color=previous;}
    }
    void DrawSummary(float w,float h,Rect undo,Rect apply,Rect badge){
        if(draft.Pending==0){summaryOwner=-1;return;}
        int owner=Mouse.IsOver(undo)?8000:Mouse.IsOver(apply)||Mouse.IsOver(badge)?8001:
            keyboard && focus is 8000 or 8001?focus:
            summaryOwner!=-1 && (Mouse.IsOver(summaryRect)||Mouse.IsOver(summaryBridge))?summaryOwner:-1;
        if(owner<0){summaryOwner=-1;return;}
        float width=Math.Min(w-12,350);
        if(width<80)return;
        if(owner!=summaryOwner||summaryRevision!=draft.Revision||width!=summaryWidth){
            if(summaryOwner!=owner)summaryOpened=Time.realtimeSinceStartup;
            summaryOwner=owner;summaryWidth=width;summaryRevision=draft.Revision;summaryScroll=0;
            summaryRows.Clear();summaryContentHeight=0;
            summaryStyle??=new GUIStyle(Style(13,false,false)){wordWrap=true,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
            foreach(var row in draft.Stored){
                float saved=draft.Saved(row.Id),value=draft.Get(row.Id);
                if(value==saved)continue;
                string before=SummaryValue(row,owner==8001?saved:value),after=SummaryValue(row,owner==8001?value:saved);
                var line=new GUIContent(row.Label);
                float pair=Math.Min(width*.58f,TextWidth(before,Style(13,false,false))+TextWidth(after,Style(13,true,false))+29);
                float height=Math.Max(29,summaryStyle.CalcHeight(line,Math.Max(1,width-46-pair))+12);
                summaryRows.Add((line,before,after,pair,height));summaryContentHeight+=height;
            }
        }
        var anchor=owner==8000?undo:apply;
        float available=Math.Min(h-16,Math.Min(anchor.y-14,badge.y-10)-4);
        if(available<48)return;
        float boxHeight=Math.Min(available,Math.Min(245,h*.32f)+42);
        boxHeight=Math.Min(boxHeight,summaryContentHeight+42);
        float top=Math.Max(4,Math.Min(anchor.y-14,badge.y-10)-boxHeight);
        summaryRect=new Rect(Math.Clamp(anchor.xMax-width,6,Math.Max(6,w-width-6)),top,width,boxHeight);
        summaryBridge=new Rect(summaryRect.x,summaryRect.yMax,summaryRect.width,Math.Max(0,anchor.y-summaryRect.yMax+1));
        var content=new Rect(summaryRect.x+11,top+33,width-22,boxHeight-38);
        float maxScroll=summaryScrollLimit=Math.Max(0,summaryContentHeight-content.height);
        var e=Event.current;
        if(e.type==EventType.ScrollWheel && Mouse.IsOver(summaryRect)){
            summaryScroll=Math.Clamp(summaryScroll+e.delta.y*22,0,maxScroll);e.Use();
        }else if(keyboard && e.type==EventType.KeyDown && e.keyCode is KeyCode.PageDown or KeyCode.PageUp){
            summaryScroll=Math.Clamp(summaryScroll+(e.keyCode==KeyCode.PageDown?1:-1)*content.height,0,maxScroll);e.Use();
        }
        if(e.type!=EventType.Repaint)return;
        var oldMatrix=GUI.matrix;
        float t=theme.ReducedMotion?1:Math.Clamp((Time.realtimeSinceStartup-summaryOpened)/.14f,0,1);
        float enter=t>=1?1:Motion.Ease(t,.23f,1,.32f);
        GUI.matrix=oldMatrix*Matrix4x4.Translate(new Vector3(0,(1-enter)*4,0));
        try{
        RoundPaper(new Rect(summaryRect.x,top+3,width,boxHeight),card.Shadow,12);
        RoundPaper(summaryRect,card.Edge,12);RoundPaper(summaryRect.ContractedBy(1),card.Paper,11);
        Label(new Rect(summaryRect.x+12,top+3,width-26,27),owner==8000?(words.ChangesToUndo??words.Undo):(words.ChangesToApply??words.Apply),15,card.Ink,true);
        Widgets.BeginGroup(content);
        var previous=GUI.color;
        try {
            float y=-summaryScroll;
            for(int i=0;i<summaryRows.Count;i++){
                var row=summaryRows[i];
                if(y+row.Height>0 && y<content.height){
                    if((i&1)==0)RoundPaper(new Rect(0,y,content.width-5,row.Height),card.Row,4);
                    float split=content.width-row.PairWidth-11;
                    GUI.color=card.Ink;GUI.Label(new Rect(5,y,Math.Max(1,split-12),row.Height),row.Label,summaryStyle);
                    float tail=Math.Min(row.PairWidth*.6f,TextWidth(row.After,Style(13,true,false))+2);
                    float lead=Math.Max(1,row.PairWidth-tail-23);
                    Label(new Rect(split,y,lead,row.Height),row.Before,13,card.Before);
                    Label(new Rect(split+lead+4,y,15,row.Height),"→",12,card.Arrow);
                    Label(new Rect(split+lead+22,y,tail,row.Height),row.After,13,card.Ink,true);
                }
                y+=row.Height;
            }
        }finally{GUI.color=previous;Widgets.EndGroup();}
        if(maxScroll>0){
            float thumb=Math.Max(8,content.height*content.height/summaryContentHeight);
            RoundPaper(new Rect(content.xMax-3,content.y+(content.height-thumb)*summaryScroll/maxScroll,3,thumb),card.Scroll,1.5f);
        }
        }finally{GUI.matrix=oldMatrix;}
    }
    void Pill(Rect r,Color c){
        if(theme.Symbols==null){Fill(r,c);return;}
        float d=Math.Min(r.height,r.width);
        Symbol(new Rect(r.x,r.y,d,r.height),13,c);
        Fill(new Rect(r.x+d/2,r.y,r.width-d,r.height),c);
        Symbol(new Rect(r.xMax-d,r.y,d,r.height),13,c);
    }
    void Controls(SettingRow row,Rect r,float now){
        bool enabled=row.Available?.Invoke()??true;
        if(!enabled){if(ReferenceEquals(numberRow,row))FinishNumber(false);Label(r,row.UnavailableLabel??words.Unavailable,15,theme.Ink);return;}
        float v=row.Store==null?0:draft.Get(row.Id);int choice=row.Selection?.Invoke(draft)??(int)v;
        switch(row.Kind){
        case ControlKind.Switch:
            float sw=Math.Min(104,r.width);var pill=new Rect(r.xMax-sw,r.y,sw,r.height);
            Pill(pill,theme.Edge);Pill(pill.ContractedBy(1),Color.Lerp(theme.Paper,theme.Binding,.28f));
            if(!ReferenceEquals(row,switchRow)){thumbTravel=default;thumbTravel.Snap(choice);switchRow=row;}
            thumb=thumbTravel.Value(choice,now,theme.ReducedMotion?0:.203f,.24f,.8f,.3f);
            Pill(new Rect(pill.x+2+thumb*(sw-4)/2,pill.y+2,(sw-4)/2,pill.height-4),theme.Accent);
            for(int i=0;i<2;i++){
                var half=new Rect(pill.x+2+i*(sw-4)/2,pill.y+2,(sw-4)/2,pill.height-4);
                float radius=11+rockerScale[i].Value(Mouse.IsOver(half)?(Input.GetMouseButton(0)?-1.21f:1.1f):0,now,theme.ReducedMotion?0:.145f);
                if(theme.Symbols!=null){Symbol(new Rect(half.center.x-radius,half.center.y-radius,2*radius,2*radius),i,choice==i?Color.white:theme.Ink);}
                else Label(half,i==0?words.Off:words.On,14,choice==i?Color.white:theme.Ink);
                if(Mouse.IsOver(half))TooltipHandler.TipRegion(half,i==0?words.Off:words.On);
                if(keyboard&&focus==7100+i)Widgets.DrawBox(half,1);
                if(Hit(half,7100+i))draft.Set(row.Id,i);
            }
            break;
        case ControlKind.Command:
            if(Button(new Rect(r.x,r.y,Math.Min(200,r.width),r.height),7100,row.CommandIcon?.Invoke()??row.Icons?[0]??10,row.CommandLabel?.Invoke()??row.Label,false))row.Invoke();
            break;
        case ControlKind.Step:
            if(float.IsNaN(lastValue)||v!=lastValue){lastValue=v;valueText=(v*row.DisplayScale).ToString("0.##")+row.Suffix;}
            if(Button(new Rect(r.x,r.y,36,r.height),7100,2,null,false,v>row.Min)){draft.Set(row.Id,row.StepFrom(v,-1));stepping=row;stepDirection=-1;stepBegan=now;}
            NumberField(new Rect(r.x+37,r.y,55,r.height),row,v);
            if(Button(new Rect(r.x+94,r.y,36,r.height),7101,3,null,false,v<row.Max)){draft.Set(row.Id,row.StepFrom(v,1));stepping=row;stepDirection=1;stepBegan=now;}
            break;
        default:
            int count=row.Choices?.Length??2;float width=Math.Min(112,(r.width-5*(count-1))/count);
            for(int i=0;i<count;i++){
                string label=row.Choices?[i]??(i==0?words.Off:words.On);
                if(Button(new Rect(r.x+i*(width+5),r.y,width,r.height),7100+i,row.Icons?[i]??i,label,choice==i)){
                    if(row.Choose!=null)row.Choose(draft,i);else draft.Set(row.Id,i);
                }
            }
            break;
        }
        if(row.Store!=null && draft.Get(row.Id)!=v)SetFilm(now);
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;
        var actor=liveActor;liveActor=null;
        var paper=livePaper;livePaper=null;
        actor?.Dispose();
        paper?.Dispose();
        player.Dispose();theme.TitleSweep?.Dispose();theme.CoverPaper?.Dispose();
        if(softMask!=null)UnityEngine.Object.Destroy(softMask);
    }
}
