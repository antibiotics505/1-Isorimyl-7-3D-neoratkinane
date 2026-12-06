namespace SettingsPresentation;

public readonly record struct PhotoShot(string Clip);
record struct Rect(float x,float y,float width,float height);
partial class BookHost {
    internal readonly SettingsDraft draft;
    internal readonly SettingRow Row;
    internal float Saved;
    internal int Writes,Saves;
    internal string Display=>valueText;
    internal bool LastStepIs(SettingRow row,int direction)=>stepping==row&&stepDirection==direction;
    int button;
    SettingRow stepping;
    int stepDirection;
    string valueText;
    float lastValue=float.NaN,stepBegan;
    bool restart;
    readonly (string Apply,string Undo) words=("Apply","Undo");

    internal BookHost(float saved,float step,float min=0,float max=1,float scale=100){
        Saved=saved;
        Row=new SettingRow("amount","Amount",ControlKind.Step,()=>Saved,v=>{Saved=v;Writes++;},
                           Min:min,Max:max,Step:step,DisplayScale:scale,Suffix:scale==100?"%":"");
        draft=new SettingsDraft(new[]{new SettingChapter("Numbers",Row)},()=>Saves++);
    }
    internal void Step(int direction){
        button=direction<0?7100:7101;
        Controls(Row,new Rect(0,0,200,30),0);
        button=0;Controls(Row,new Rect(0,0,200,30),0);
    }
    internal void Apply(){button=8001;Footer(0);button=0;}
    bool Button(Rect area,int id,int icon,string label,bool active,bool enabled=true)=>enabled&&button==id;
    void NumberField(Rect r,SettingRow row,float value){}
    void SetFilm(float now){}
}
