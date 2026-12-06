using System.Globalization;
using System.Text.Json;
namespace SettingsPresentation;

// The web host can snapshot or submit the existing domain model. No duplicate preferences or persistence.
internal sealed class EmbeddedSettingsData {
    readonly SettingsDraft model;
    readonly Dictionary<string,SettingRow> rows,commands;
    readonly Action confirmedClear; readonly Func<bool> isWarming;
        internal EmbeddedSettingsData(SettingChapter[] chapters,Action save,IReadOnlyDictionary<string,string> mapping,
        Action confirmedClear=null,Func<bool> isWarming=null){
        this.confirmedClear=confirmedClear;this.isWarming=isWarming;
        commands=chapters.SelectMany(c=>c.Entries).Where(r=>r.Kind==ControlKind.Command).ToDictionary(r=>r.Id,StringComparer.Ordinal);
        model=new SettingsDraft(chapters,save);
        var targets=model.Stored.ToDictionary(r=>r.Id,StringComparer.Ordinal);
        rows=new Dictionary<string,SettingRow>(StringComparer.Ordinal);
        foreach(var (pageKey,id) in mapping)
            if(targets.TryGetValue(id,out var row))rows.Add(pageKey,row);
        if(rows.Count!=targets.Count)throw new InvalidOperationException("Unrepresented setting; update the authoring source rather than ignoring it");
    }
    static object Output(string id,SettingRow row,float value) =>
        row.Kind==ControlKind.Step ? (object)MathF.Round(value*row.DisplayScale) :
        id=="quality" ? (value==0?"标准":"高清") : (value==0?"关":"开");
    internal string CacheState(){
        commands.TryGetValue("warm",out var row);
        bool enabled=row!=null&&(row.Available?.Invoke()??true);
        return JsonSerializer.Serialize(new{
            available=enabled,
            warming=enabled&&(isWarming?.Invoke()??false),
            status=enabled?row.Status?.Invoke()??"":""
        });
    }
    internal void Command(string id){
        if(id!="warm" && id!="clearAfterConfirmation")return;
        var row=commands[id=="warm"?"warm":"clear"];
        if(!(row.Available?.Invoke()??true))return;
        if(id=="warm")row.Invoke?.Invoke();else confirmedClear?.Invoke();
    }
    internal (bool Face,bool Grip,bool Effects) Availability()=>(
        rows["jelly"].Available?.Invoke()??true,rows["grip"].Available?.Invoke()??true,rows["effects"].Available?.Invoke()??true);
    public string Snapshot()=>JsonSerializer.Serialize(rows.ToDictionary(k=>k.Key,k=>Output(k.Key,k.Value,model.Saved(k.Value.Id))));
    public string Apply(string json){
        if(string.IsNullOrEmpty(json)||json.Length>8192)throw new ArgumentException("Invalid payload size");
        using var payload=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=3});
        if(payload.RootElement.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Invalid settings payload");
        var validated=new Dictionary<SettingRow,float>();
        foreach(var input in payload.RootElement.EnumerateObject()){
            if(!rows.TryGetValue(input.Name,out var row))throw new ArgumentException("Unknown setting: "+input.Name);
            float value;
            if(row.Kind==ControlKind.Step){
                if(input.Value.ValueKind!=JsonValueKind.Number||!input.Value.TryGetInt32(out var displayed)||
                   displayed<(double)row.Min*row.DisplayScale||displayed>(double)row.Max*row.DisplayScale||
                   !row.TryNumber(displayed.ToString(CultureInfo.InvariantCulture),out value))
                    throw new ArgumentException("Invalid numeric setting: "+input.Name);
            }else{
                if(input.Value.ValueKind!=JsonValueKind.String)throw new ArgumentException("Invalid choice: "+input.Name);
                var raw=input.Value.GetString();
                value=(input.Name,raw) switch{
                    ("quality","标准")=>0,("quality","高清")=>1,
                    (not "quality","关")=>0,(not "quality","开")=>1,
                    _=>throw new ArgumentException("Unknown choice: "+input.Name)
                };
            }
            if(value!=model.Saved(row.Id)&&!(row.Available?.Invoke()??true))
                throw new InvalidOperationException("Unavailable setting: "+input.Name);
            if(!validated.TryAdd(row,value))throw new ArgumentException("Duplicate setting: "+input.Name);
        }
        if(validated.Count!=rows.Count)throw new ArgumentException("Incomplete settings payload");
        foreach(var (row,value) in validated)model.Set(row.Id,value);
        bool applied=model.Apply(out var restart);
        return JsonSerializer.Serialize(new{applied,restart,snapshot=JsonSerializer.Deserialize<JsonElement>(Snapshot())});
    }
}