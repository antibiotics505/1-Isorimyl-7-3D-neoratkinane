using System.Text.Json;
using UnityEngine;
using Verse;
namespace RatkinFacePlaybackTest;

// Import contract: original iris art and rendering are not replaced. A vetted
// subset of the EXISTING RGB retention mask can become the optional highlight.
static class EyeAssetContract47 {
 internal sealed class FileData{public int schema{get;set;}public Row[] irises{get;set;}public Lid[] lids{get;set;}}
 internal sealed class Row{public string style{get;set;}public string treatment{get;set;}public float[] retainUv{get;set;}}
 internal sealed class Lid{public string style{get;set;}public string route{get;set;}}
 static readonly Dictionary<string,Vector4> highlights=new(StringComparer.Ordinal);
 static readonly HashSet<string> approvedLids=new(StringComparer.Ordinal);
 internal static bool TryHighlight(string style,out Vector4 rect)=>highlights.TryGetValue(style??"",out rect);
 internal static bool IsLidDeclared(string style)=>approvedLids.Contains(style??"");
 internal static readonly List<string> Fallback=new();
 internal static void Load(string root,FaceLive47.Art[] irises,Dictionary<(string,string,string),Part> poses,HashSet<(string,string)> retention){
  if(!JellyEyes47.Requested)return;
  var styles=irises.Select(a=>a.style).Distinct().ToArray();
  try{
   var fit=JsonSerializer.Deserialize<FileData>(File.ReadAllText(Path.Combine(root,"EyeAssets47","contract.json")));
   if(fit?.schema!=1||fit.irises==null||fit.lids==null)throw new InvalidOperationException("eye contract schema");
   foreach(string style in styles){
    var rows=fit.irises.Where(r=>r?.style==style).ToArray();
    if(rows.Length!=1){Fallback.Add($"iris {style}: missing/duplicate entry; no independent highlight");continue;}
    var row=rows[0];if(row.treatment is ("none" or "bakedRetained")&&row.retainUv==null)continue;
    var rect=row.retainUv;
    if(row.treatment!="authoredHighlight"||rect==null||rect.Length!=4||rect.Any(v=>!float.IsFinite(v)||v<0||v>1)||
       rect[0]>=rect[2]||rect[1]>=rect[3]||!retention.Contains(("Iris_Module_L",style))||!retention.Contains(("Iris_Module_R",style))){
     Fallback.Add($"iris {style}: invalid/missing authored retention mask; no independent highlight");continue;
    }
    highlights.Add(style,new(rect[0],rect[1],rect[2],rect[3]));
   }
   foreach(var group in fit.lids.Where(l=>l?.style!=null).GroupBy(l=>l.style)){
    var item=group.First();bool valid=group.Count()==1&&((item.route=="sharedLadder"&&item.style=="Normal")||item.route=="authoredOverlap");
    for(int i=0;i<2&&valid;i++){
     var side=i==0?"_L":"_R";var name="Lash_Upper"+side;
     valid=poses.TryGetValue((name,item.style,"normal"),out var open)&&
           poses.TryGetValue((name,item.style,"half"),out var mid)&&
           poses.ContainsKey((name,item.style,"close"))&&
           (item.route=="sharedLadder"||open!=mid)&&
           poses.ContainsKey(("Eye_Sclera"+side,item.style,"normal"));
    }
    if(valid)approvedLids.Add(item.style);else Fallback.Add($"lid {item.style}: unavailable matching authored contour; no half-contact prediction");
   }
  }catch(Exception e){highlights.Clear();approvedLids.Clear();Fallback.Add("contract unavailable: "+e.Message);}
  Log.Message($"[Ratkin Eye contract] iris styles={styles.Length}, authored catchlights={highlights.Count}, lid routes={approvedLids.Count}");
  foreach(string text in Fallback)Log.Warning("[Ratkin Eye contract] "+text);
 }
}

