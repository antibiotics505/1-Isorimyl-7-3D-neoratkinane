using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;
using HarmonyLib;
using Verse;
using Waylith.Graphics;
using Waylith.Graphics.Meshes;
namespace RatkinFacePlaybackTest;

// Isolated opt-in observation. Never changes allocation, upload or retirement.
[StaticConstructorOnStartup]
static class MeshMemoryProbe59 {
 static readonly string PathName=Path.Combine(GenFilePaths.SaveDataFolderPath,"mesh-memory.jsonl");
 static readonly object Gate=new();
 static readonly HashSet<string> Sources=new();
 static readonly Func<Mesh,bool> Disposed;
 static int retirementCalls,batches,submits;
 [StructLayout(LayoutKind.Sequential)] struct MemoryStatus {public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPageFile,AvailablePageFile,TotalVirtual,AvailableVirtual,AvailableExtended;}
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus value);
 static MeshMemoryProbe59(){
  if(!Environment.CommandLine.Contains("memoryprobe",StringComparison.OrdinalIgnoreCase))return;
  Disposed=AccessTools.PropertyGetter(typeof(Mesh),"IsDisposed").CreateDelegate<Func<Mesh,bool>>();
  var h=new Harmony("rimmod.review.mesh-memory59");
  h.Patch(AccessTools.Method(typeof(MeshUploader),"UploadBatch"),prefix:new(typeof(MeshMemoryProbe59),nameof(Batch)),finalizer:new(typeof(MeshMemoryProbe59),nameof(BatchEnd)));
  h.Patch(AccessTools.Method(typeof(MeshUploader),"SubmitUploadCommandBuffer"),postfix:new(typeof(MeshMemoryProbe59),nameof(Submitted)));
  h.Patch(AccessTools.Method(typeof(MeshUploader).GetNestedType("UploadRetirementQueue",System.Reflection.BindingFlags.NonPublic),"FlushCompleted"),prefix:new(typeof(MeshMemoryProbe59),nameof(RetireBefore)),postfix:new(typeof(MeshMemoryProbe59),nameof(RetireAfter)));
  h.Patch(AccessTools.Method(typeof(MeshUploader),"Enqueue"),prefix:new(typeof(MeshMemoryProbe59),nameof(Queued)));
  Write("start",new{engine=typeof(MeshUploader).Assembly.ManifestModule.ModuleVersionId,mode="observe-only"});
 }
 static void Write(string kind,object detail){
  var status=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};bool systemRead=GlobalMemoryStatusEx(ref status);
  GpuMemoryReport.TryGetSummary(out var budget);
  var gc=GC.GetGCMemoryInfo();using var process=Process.GetCurrentProcess();
  lock(Gate)File.AppendAllText(PathName,JsonSerializer.Serialize(new{time=DateTimeOffset.Now,kind,retirementCalls,batches,submits,memory=GpuMemoryTracker.Snapshot(),budget,native=Waylith.Runtime.NativeAllocationRuntime.GetDiagnosticsSnapshot(),system=new{read=systemRead,status.AvailablePhysical,status.TotalPageFile,status.AvailablePageFile},privateBytes=process.PrivateMemorySize64,managed=new{used=GC.GetTotalMemory(false),gc.HeapSizeBytes,gc.TotalCommittedBytes},detail})+"\n");
 }
 static long Bytes(Mesh m){
  long n=m.CpuStorage.GetIndexBuffer().LengthBytes;
  for(int s=0;s<m.CpuStorage.Layout.StreamCount;s++)n+=m.CpuStorage.GetVertexStream(s).LengthBytes;
  return n;
 }
 static void Batch(IReadOnlyList<Mesh> meshes){
  batches++;
  var active=meshes.Where(m=>m!=null&&!Disposed(m)).ToArray();
  long bytes=active.Sum(Bytes);
  if(bytes<1048576&&meshes.Count<100)return;
  Write("batch",new{count=meshes.Count,bytes,groups=active.GroupBy(m=>new{m.DebugName,m.Residency}).Select(g=>new{g.Key,count=g.Count(),bytes=g.Sum(Bytes),vertices=g.Sum(m=>(long)m.VertexCount)}).OrderByDescending(g=>g.bytes).Take(12).ToArray(),largest=active.OrderByDescending(Bytes).Take(5).Select(m=>new{m.DebugName,m.VertexCount,m.IndexCount,m.Version,bytes=Bytes(m)}).ToArray(),stack=new StackTrace(1,false).ToString()});
 }
 static void BatchEnd(Exception __exception){if(__exception!=null)Write("failure",new{error=__exception.ToString()});}
 static void Submitted(MeshUploader __instance){
  submits++;if(GpuMemoryTracker.GetBytes(GpuMemoryCategory.Staging)<=1048576)return;
  // This callback runs inside the uploader's lock. Query completion only; do not wait/free.
  object queue=AccessTools.Field(typeof(MeshUploader),"uploadRetirementQueue").GetValue(__instance);
  var items=(System.Collections.IList)AccessTools.Field(queue.GetType(),"_retirements").GetValue(queue);
  object device=AccessTools.Field(typeof(MeshUploader),"device").GetValue(__instance);
  var isSignaled=AccessTools.Method(queue.GetType(),"IsFenceSignaled");int completed=0;
  foreach(object item in items){object fence=AccessTools.Property(item.GetType(),"Fence").GetValue(item);if((bool)isSignaled.Invoke(null,new[]{device,fence}))completed++;}
  Write("submitted",new{pendingBatches=items.Count,completedBatches=completed});
 }
 static void RetireBefore(out long __state){retirementCalls++;__state=GpuMemoryTracker.GetBytes(GpuMemoryCategory.Staging);}
 static void RetireAfter(long __state){if(__state>1048576||retirementCalls%120==0)Write("upload-retirement",new{beforeStaging=__state});}
 static void Queued(Mesh mesh){
  if(mesh.VertexCount<50000)return;
  lock(Gate){
   if(Sources.Count>=10)return;
   string stack=new StackTrace(1,false).ToString();
   if(Sources.Add(stack))Write("large-mesh-source",new{mesh.DebugName,mesh.VertexCount,mesh.IndexCount,mesh.Version,stack});
  }
 }
}
