namespace SettingsPresentation;

enum EventType { MouseDown,MouseUp,KeyDown,Repaint,Used }
enum KeyCode { None,Return,KeypadEnter,Escape,Tab,Space }
class Event {
    internal static Event current;
    internal EventType type;internal KeyCode keyCode;internal int button=>0;
    internal Vec mousePosition=new(4,4);internal char character;
    internal void Use()=>type=EventType.Used;
}
readonly record struct Vec(float x,float y){
    internal static Vec right=>new(1,0);
    internal static Vec up=>new(0,1);
    internal float sqrMagnitude=>Dot(this,this);
    internal static float Dot(Vec a,Vec b)=>a.x*b.x+a.y*b.y;
    public static Vec operator +(Vec a,Vec b)=>new(a.x+b.x,a.y+b.y);
    public static Vec operator -(Vec a,Vec b)=>new(a.x-b.x,a.y-b.y);
    public static Vec operator *(Vec a,float s)=>new(a.x*s,a.y*s);
}
static class Mouse{
    internal static bool IsOver(Rect r){
        var v=Event.current.mousePosition;return v.x>=r.x&&v.x<=r.x+r.width&&v.y>=r.y&&v.y<=r.y+r.height;
    }
}
static class Widgets{
    internal static void BeginGroup(Rect r){}
    internal static bool ButtonInvisible(Rect r,bool sound)=>Event.current.type==EventType.MouseUp;
    internal static void EndGroup(){}
}
class TextEditor{
    internal bool All;internal int Selections;
    internal void SelectAll(){All=true;Selections++;}
}
static class GUIUtility{
    internal static int keyboardControl=>0;
    internal static readonly TextEditor Editor=new();
    internal static Vec GUIToScreenPoint(Vec v)=>v;
    internal static object GetStateObject(Type t,int id)=>Editor;
}
static class GUI{
    internal static bool enabled=>true;
    static string focused;
    internal static void FocusControl(string control)=>focused=control;
    internal static string GetNameOfFocusedControl()=>focused;
    internal static void SetNextControlName(string name){}
    internal static string TextField(Rect entry,string text,int max,object style){
        var e=Event.current;
        if(e.type!=EventType.KeyDown||e.character=='\0')return text;
        string value=(GUIUtility.Editor.All?"":text)+e.character;
        GUIUtility.Editor.All=false;e.Use();return value;
    }
}
partial class EditorDialog {
    readonly SettingsDraft draft;
    readonly SettingRow[] rows;
    readonly List<int> keys=new();
    readonly (string Off,string On) words=("Off","On");
    const string NumberControl="SettingsPresentation.ValueEditor";
    SettingRow numberRow;
    SettingRow Selected=>rows[selectedIndex];
    int selectedChapter,selectedIndex,focus,pressedId;
    bool numberFocus,keyboard;float lastValue;
    string numberInitial,numberInput;
    Vec numberOrigin,numberXAxis,numberYAxis;
    readonly object numberStyle=null;
    internal EditorDialog(SettingsDraft draft,params SettingRow[] rows){this.draft=draft;this.rows=rows;}
    internal string Summary(float v)=>SummaryValue(Selected,v);
    internal string Prefill=>numberInitial;
    internal void Choose(int index)=>Pick(0,index,0);
    bool CloseOver(Rect r)=>false;
    void SetFilm(float now){}
    void Frame(EventType type,KeyCode key=KeyCode.None,char character='\0'){
        Event.current=new(){type=type,keyCode=key,character=character};
        NumberInputBoundary();
        NumberField(new Rect(0,0,100,30),Selected,draft.Get(Selected.Id));
    }
    internal bool Click(){
        int before=GUIUtility.Editor.Selections;
        Frame(EventType.MouseDown);Frame(EventType.MouseUp);
        return numberRow==Selected&&GUIUtility.Editor.Selections==before+1&&GUIUtility.Editor.All;
    }
    internal void Type(string value){foreach(char c in value)Frame(EventType.KeyDown,character:c);}
    internal void Confirm()=>Frame(EventType.KeyDown,KeyCode.Return);
}
