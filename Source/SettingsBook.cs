using System.Globalization;
namespace SettingsPresentation;

// Each book belongs to its caller. Entry and chapter IDs are local to that book.
public enum ControlKind { Switch, Step, Choice, Command }
public sealed record SettingRow(string Id, string Label, ControlKind Kind,
    Func<float> Read = null, Action<float> Store = null, float Min = 0, float Max = 1, float Step = 1,
    string[] Choices = null, Func<bool> Available = null, string Suffix = "", bool Restart = false,
    Func<float,PhotoShot> Preview = null, Action<SettingsDraft,int> Choose = null,
    Action Invoke = null, Func<string> Status = null, Func<string> CommandLabel = null,
    Func<SettingsDraft,int> Selection = null, int[] Icons = null, float DisplayScale = 1, Func<SettingsDraft,float,PhotoShot> DraftPreview = null, Func<int> CommandIcon = null) {
    internal string UnavailableLabel {get;init;}
    internal float StepFrom(float value,int direction)=>(float)Math.Clamp((double)value+direction*Step,Min,Max);
    internal string EditNumber(float value){
        try{
            decimal scale=(decimal)DisplayScale,shown=(decimal)value*scale;
            if(scale!=0&&(float)scale==DisplayScale&&(float)(shown/scale)==value)
                return shown.ToString("G29",CultureInfo.CurrentCulture);
        }catch(OverflowException){}
        // Keep a loaded value distinct from the grid value a player can type over it.
        return ((double)value*DisplayScale).ToString("G9",CultureInfo.CurrentCulture);
    }
    internal bool TryNumber(string text,out float value){
        value=0;
        if(Kind!=ControlKind.Step || DisplayScale<=0 || Step<=0 || !float.IsFinite(DisplayScale)
            || !float.IsFinite(Step) || !float.IsFinite(Min) || !float.IsFinite(Max))return false;
        string input;
        try{input=(text??"").Normalize(System.Text.NormalizationForm.FormKC).Trim();}
        catch(ArgumentException){return false;}
        if(!string.IsNullOrEmpty(Suffix) && input.EndsWith(Suffix,StringComparison.Ordinal))
            input=input[..^Suffix.Length].TrimEnd();
        const NumberStyles style=NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if(!double.TryParse(input,style,CultureInfo.CurrentCulture,out var number) &&
            !double.TryParse(input,style,CultureInfo.InvariantCulture,out number) || !double.IsFinite(number))return false;
        if(number <= (double)Min*DisplayScale){value=Min;return true;}
        if(number >= (double)Max*DisplayScale){value=Max;return true;}
        try {
            decimal entered=(decimal)number;
            decimal scale=(decimal)DisplayScale,lo=(decimal)Min*scale,hi=(decimal)Max*scale,step=(decimal)Step*scale;
            if(step<=0)return false;
            decimal snapped=lo+decimal.Round((entered-lo)/step,0,MidpointRounding.AwayFromZero)*step;
            value=(float)(Math.Clamp(snapped,lo,hi)/scale);return true;
        }catch(OverflowException){return false;}
    }
}
public sealed record SettingChapter(string Label, params SettingRow[] Entries);
public sealed class SettingsDraft {
    readonly Dictionary<string,(float saved,float edit)> values = new();
    readonly SettingRow[] stored;
    readonly Action save;
    internal int Pending { get; private set; }
    internal int Revision {get;private set;}
    internal IReadOnlyList<SettingRow> Stored => stored;
    internal float Saved(string id)=>values[id].saved;
    internal SettingsDraft(IEnumerable<SettingChapter> chapters, Action save) {
        this.save = save;
        var rows = chapters.SelectMany(x => x.Entries).ToArray();
        if (rows.Select(x=>x.Id).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Duplicate entry in this book");
        stored = rows.Where(x=>x.Store!=null).ToArray();
        foreach (var row in stored) { float value=row.Read(); values.Add(row.Id,(value,value)); }
    }
    public float Get(string id) => values[id].edit;
    public void Set(string id,float value) {
        var previous=values[id];
        if(previous.edit==value) return;
        Pending += (value!=previous.saved?1:0)-(previous.edit!=previous.saved?1:0);
        values[id]=(previous.saved,value);Revision++;
    }
    internal bool FinishNumberEdit(SettingRow row,string initial,string input,bool commit){
        if(!commit || input==initial || !(row.Available?.Invoke()??true) || !row.TryNumber(input,out var value) || Get(row.Id)==value)return false;
        Set(row.Id,value);return true;
    }
    internal void Undo() {
        if(Pending==0)return;
        Revision++;
        foreach(var row in stored) { var v=values[row.Id].saved; values[row.Id]=(v,v); }
        Pending=0;
    }
    internal bool Apply(out bool restart) {
        restart=false;
        if(Pending==0)return false;
        var previous = new Stack<(SettingRow Row, float Value)>(Pending);
        try {
            foreach(var row in stored) {
                var v=values[row.Id];
                if(v.edit==v.saved)continue;
                previous.Push((row, row.Read()));
                row.Store(v.edit);
                restart |= row.Restart;
            }
            save();
        } catch(Exception applyError) {
            restart=false;
            List<Exception> errors=null;
            while(previous.TryPop(out var entry)) {
                try { entry.Row.Store(entry.Value); }
                catch(Exception rollbackError) {
                    (errors ??= new List<Exception>{applyError}).Add(rollbackError);
                }
            }
            if(errors!=null)throw new AggregateException(errors);
            throw;
        }
        foreach(var row in stored) { var v=row.Read(); values[row.Id]=(v,v); }
        Pending=0;Revision++;
        return true;
    }
}
