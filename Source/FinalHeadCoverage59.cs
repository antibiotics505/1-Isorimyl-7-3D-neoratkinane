namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
 // Equal layer order is resolved by the wearer's actual thing IDs in Begin. A menu
 // record shared between wearers must account for every possible first selected shell.
 static FinalHeadPlacements59 CaptureHeadPlacements(Item[] items,Func<Part,int> index,out bool otherHeadFit){
  var shells=new List<(Part Part,ulong Mask,bool Hair)>();
  otherHeadFit=false;
  foreach(var item in items){
   var def=item.Definition;
   if(!HeadwearRuntime59.CanSelectShell(def))continue;
   bool rigid=HeadwearRuntime59.LegacyRigid(def.defName);
   // DrawnPart may contain last frame's closed/cropped/downed surface. The very
   // first Begin uses the original graph, including a distinct body-bound crown.
   var poses=new List<Part>();
   foreach(var part in new[]{item.Part,item.DrawnPart,item.PreContactPart,item.CoveredDrawPart,item.ClosedStandingDrawPart,item.ClosedOtherPoseDrawPart}){
    if(part==null||poses.Contains(part))continue;
    poses.Add(part);
    if(downedParts.TryGetValue(part,out var down)&&!poses.Contains(down))poses.Add(down);
   }
   foreach(var pose in poses){
    var shell=HeadShell(item,def,rigid,out ulong slots,out _,pose);
    bool hair=HeadwearRuntime59.MayNeedHairDrawFit(def.defName,shell);
    if(shell==null){otherHeadFit|=hair&&item.SoftHair==null;continue;}
    if(!hair&&shell.anchor!="head")continue;
    int existing=shells.FindIndex(row=>ReferenceEquals(row.Part,shell)&&row.Mask==slots);
    if(existing<0)shells.Add((shell,slots,hair));
    else if(hair)shells[existing]=(shell,slots,true);
   }
  }
  if(shells.Count!=0&&!FinalHeadPlacements59.HasHeads)otherHeadFit=true;
  return FinalHeadPlacements59.Capture(shells,index);
 }
}
