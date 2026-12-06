namespace RatkinFacePlaybackTest;

// Equipment permissions and stats stay with RimWorld. These rules select visuals only.
static class ApparelVisualRules59 {
 public sealed class Rule {
  public string defName{get;set;}
  public string[] occupies{get;set;}=Array.Empty<string>();
  public string[] displayTags{get;set;}=Array.Empty<string>();
  public string[] hidesTags{get;set;}=Array.Empty<string>();
  public int priority{get;set;}
  public string reason{get;set;}="";
 }
 public record Decision(int index,string defName,int? hiddenBy,string tag,string reason);
 public static void Validate(Rule[] rules){
  if(rules==null||rules.Any(r=>r==null||string.IsNullOrWhiteSpace(r.defName)||r.occupies==null||r.displayTags==null||r.hidesTags==null||r.reason==null||r.occupies.Concat(r.displayTags).Concat(r.hidesTags).Any(string.IsNullOrWhiteSpace))||rules.Select(r=>r.defName).Distinct(StringComparer.Ordinal).Count()!=rules.Length)
   throw new InvalidDataException("Invalid apparel visual rule: require unique Def names and nonempty explicit tags.");
 }
 public static string[] VisibleIds(string[] worn,IReadOnlyDictionary<string,Rule> rules){
  // Only a worn rule with hiding tags can remove an item from the ordered list.
  foreach(string name in worn)
   if(rules.TryGetValue(name,out var rule)&&rule.hidesTags.Length!=0)
    return ResolveVisibleIds(worn,rules);
  return (string[])worn.Clone();
 }
 static string[] ResolveVisibleIds(string[] worn,IReadOnlyDictionary<string,Rule> rules)=>
  Resolve(worn,rules).Where(d=>d.hiddenBy==null).Select(d=>worn[d.index]).ToArray();
 public static Decision[] Resolve(IReadOnlyList<string> worn,IReadOnlyDictionary<string,Rule> rules){
  var result=Enumerable.Range(0,worn.Count).Select(i=>new Decision(i,worn[i],null,"","")).ToArray();
  var order=Enumerable.Range(0,worn.Count).OrderByDescending(i=>rules.TryGetValue(worn[i],out var r)?r.priority:0).ThenBy(i=>worn[i],StringComparer.Ordinal).ThenBy(i=>i).ToArray();
  for(int rank=0;rank<order.Length;rank++){
   int source=order[rank];
   if(result[source].hiddenBy!=null||!rules.TryGetValue(worn[source],out var provider))continue;
   for(int next=rank+1;next<order.Length;next++){
    int target=order[next];
    if(result[target].hiddenBy!=null||!rules.TryGetValue(worn[target],out var accessory))continue;
    string tag=provider.hidesTags.FirstOrDefault(t=>accessory.displayTags.Contains(t,StringComparer.Ordinal));
    if(tag!=null)result[target]=new Decision(target,worn[target],source,tag,provider.reason);
   }
  }
  return result;
 }
}
