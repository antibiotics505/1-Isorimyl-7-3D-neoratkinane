using System.Reflection;
using SettingsPresentation;
using RatkinSettingsEntryProof;

sealed class SettingsResultStore {
    internal int Saves;
    internal bool FailNext;
    internal SettingsResultStore(DevelopmentHtmlSession page){
        // Real V107 schema, serializer and draft. Supply row storage and the save callback.
        var schema=typeof(V107SettingsData).GetField("Bindings",BindingFlags.Static|BindingFlags.NonPublic);
        var bindings=((string Key,string Id,string[] Choices)[])schema.GetValue(null);
        var cells=bindings.ToDictionary(b=>b.Id,b=>0f);
        var rows=bindings.Select(b=>new SettingRow(b.Id,b.Key,b.Choices==null?ControlKind.Step:ControlKind.Choice,
            ()=>cells[b.Id],v=>cells[b.Id]=v,Restart:b.Key=="hands")).ToArray();
        SettingChapter[] chapters={new("Fixture rows",rows)};
        var data=new V107SettingsData(()=>(chapters,Save),()=>{},()=>false);
        page.BindResultObserver(data.Snapshot,data.Apply);
    }
    void Save(){
        if(FailNext){FailNext=false;throw new IOException("Fixture save interrupted");}
        Saves++;
    }
}

namespace RatkinSettingsEntryProof {
    partial class DevelopmentHtmlSession {
        internal void BindResultObserver(Func<string> read,Func<string,string> apply){
            readSettings=read;applySettings=apply;
        }
    }
}
