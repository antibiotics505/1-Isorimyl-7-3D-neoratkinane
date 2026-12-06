using System.Diagnostics;
using System.Text.Json;
using HarmonyLib;
using Verse;
using Waylith.Graphics;
using Waylith.Graphics.Meshes;
namespace RatkinFacePlaybackTest;

// Temporary isolated adapter for the installed MeshUploader's upload lifecycle.
// Only upload fences are retired; render-frame mesh retirement is untouched.
[StaticConstructorOnStartup]
static class UploadRetirementFix59 {
 static readonly string LogPath=Path.Combine(GenFilePaths.SaveDataFolderPath,"mesh-retirement.jsonl");
 static UploadRetirementFix59(){
  if(!Environment.CommandLine.Contains("memorybounded",StringComparison.OrdinalIgnoreCase))return;
  var h=new Harmony("rimmod.review.upload-retirement59");
  h.Patch(AccessTools.Method(typeof(MeshUploader),"SubmitUploadCommandBuffer"),postfix:new(typeof(UploadRetirementFix59),nameof(Reclaim)));
 }
 static void Reclaim(MeshUploader __instance){
  // SubmitUploadCommandBuffer runs inside MeshUploader.sync. The existing
  // BeginFrame takes that same reentrant lock and only frees signaled uploads.
  long before=GpuMemoryTracker.GetBytes(GpuMemoryCategory.Staging);long start=Stopwatch.GetTimestamp();
  __instance.BeginFrame(0); // Installed method ignores its frameIndex parameter.
  long after=GpuMemoryTracker.GetBytes(GpuMemoryCategory.Staging);
  long thresholdBytes=(Environment.CommandLine.Contains("memorybounded64",StringComparison.OrdinalIgnoreCase)?64L:256L)*1024*1024;
  bool waited=after>=thresholdBytes;
  if(waited){
   // Bound startup bursts even when CPU submission outruns the copy queue.
   // Reuse the engine's fence wait/free path; never free an in-flight buffer.
   var t=typeof(MeshUploader);object queue=AccessTools.Field(t,"uploadRetirementQueue").GetValue(__instance);
   AccessTools.Method(queue.GetType(),"FlushCompleted").Invoke(queue,new[]{AccessTools.Field(t,"device").GetValue(__instance),AccessTools.Field(t,"allocator").GetValue(__instance),AccessTools.Field(t,"uploadCommandPool").GetValue(__instance),(object)true});
   after=GpuMemoryTracker.GetBytes(GpuMemoryCategory.Staging);
  }
  if(before>1024*1024)File.AppendAllText(LogPath,JsonSerializer.Serialize(new{time=DateTimeOffset.Now,beforeStaging=before,afterStaging=after,thresholdBytes,waited,elapsedMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds})+"\n");
 }
}
