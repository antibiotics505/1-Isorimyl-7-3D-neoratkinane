#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RatkinFacePlaybackTest.ClothingCache;

// One candidate or backtrack per Step. Iterative deepening shares
// time across shapes and reaches every finite multiset even for a self-compatible Def.
internal sealed class WarmOutfitCursor {
    internal sealed record Position(int Size,int Shape,int[] Prefix,int Next,bool Found,int[]? EarlyPartner=null);
    sealed record FormGroup(string Shape,string[] Defs,Garment[] Items,bool Layered);
    readonly FormGroup[] groups;
    readonly int[] earlyPartner;
    readonly Func<string,string,string,bool> compatible;
    readonly List<int> prefix=new();
    readonly Dictionary<(int,int,int),bool> pairs=new();
    int size,shape,next;
    bool found;
    internal bool Done {get; private set;}
    internal int Size=>size==0?2:size;
    internal string Catalog {get;}

    public WarmOutfitCursor(IEnumerable<Garment> assets,Func<string,string,string,bool> compatible,
        params string[] compatibilityVersions) {
        groups=assets.GroupBy(item=>item.Shape,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal)
            .Select(g=>{
                var items=g.GroupBy(item=>item.Def,StringComparer.Ordinal)
                    .Select(rows=>rows.OrderByDescending(item=>item.Triangles).First())
                    .OrderByDescending(item=>item.Triangles).ThenBy(item=>item.Def,StringComparer.Ordinal).ToArray();
                return new FormGroup(g.Key,items.Select(item=>item.Def).ToArray(),items,
                    items.Any(item=>item.Layer!=items[0].Layer));
            }).ToArray();
        earlyPartner=Enumerable.Repeat(-1,groups.Length).ToArray();
        this.compatible=compatible;
        using var identity=new MemoryStream();
        using var writer=new BinaryWriter(identity,Encoding.UTF8,true);
        writer.Write("costly-layered-pair/1");
        writer.Write(compatibilityVersions.Length);
        foreach(var version in compatibilityVersions)writer.Write(version??"");
        foreach(var group in groups){
            writer.Write(group.Shape);writer.Write(group.Defs.Length);
            foreach(var item in group.Items){
                writer.Write(item.Def);writer.Write(item.Triangles);writer.Write(item.Layer);
                foreach(var v in new[]{item.Bounds.Min,item.Bounds.Max}){writer.Write(v.X);writer.Write(v.Y);writer.Write(v.Z);}
            }
        }
        writer.Flush();
        Catalog=Convert.ToHexString(SHA256.HashData(identity.GetBuffer().AsSpan(0,(int)identity.Length)));
    }
    Position At(int offset)=>new(size,shape,prefix.ToArray(),offset,found,(int[])earlyPartner.Clone());
    internal Position Snapshot()=>At(next);

    // Candidates are visited in size, shape, then ordinal index order. A stack's
    // lower bound pads its next index, including an exhausted branch's sentinel.
    internal static int Compare(Position candidate,Position limit) {
        int cmp=candidate.Size.CompareTo(limit.Size);
        if(cmp!=0)return cmp;
        cmp=candidate.Shape.CompareTo(limit.Shape);
        if(cmp!=0)return cmp;
        int end=Math.Max(candidate.Prefix.Length,limit.Prefix.Length);
        for(int i=0;i<=end;i++){
            int a=i<candidate.Prefix.Length?candidate.Prefix[i]:candidate.Next;
            int b=i<limit.Prefix.Length?limit.Prefix[i]:limit.Next;
            if(a!=b)return a.CompareTo(b);
        }
        return 0;
    }
    internal bool Restore(Position p,bool changedProcess=false) {
        if(p.Size<0||p.Prefix==null||(p.Size==0?p.Prefix.Length!=0:p.Prefix.Length>=p.Size)||
           p.Shape<0||p.Shape>groups.Length)return false;
        int n=p.Shape==groups.Length?0:groups[p.Shape].Defs.Length;
        if(p.Next<0||p.Next>n)return false;
        int min=0;
        foreach(int item in p.Prefix){if(item<min||item>=n)return false;min=item;}
        if(p.Next<min)return false;
        if(changedProcess && p.Prefix.Length>1){
            var group=groups[p.Shape];
            for(int i=0;i<p.Prefix.Length;i++)for(int j=i+1;j<p.Prefix.Length;j++)
                if(!compatible(group.Shape,group.Defs[p.Prefix[i]],group.Defs[p.Prefix[j]]))return false;
        }
        if(p.EarlyPartner!=null){
            if(p.EarlyPartner.Length!=groups.Length)return false;
            for(int i=0;i<groups.Length;i++){
                int other=p.EarlyPartner[i];
                if(other< -1||other==0||other>=groups[i].Items.Length||p.Size==0&&i>=p.Shape&&other>=0)return false;
            }
        }
        Array.Fill(earlyPartner,-1);
        if(p.EarlyPartner!=null)for(int i=0;i<groups.Length;i++){
            int other=p.EarlyPartner[i];
            if(other<0)continue;
            var group=groups[i];var first=group.Items[0];var candidate=group.Items[other];
            if(first.Layer!=candidate.Layer&&first.Bounds.Near(candidate.Bounds,0)&&
               (!changedProcess||compatible(group.Shape,first.Def,candidate.Def)))earlyPartner[i]=other;
        }
        prefix.Clear();prefix.AddRange(p.Prefix);size=p.Size;shape=p.Shape;next=p.Next;found=p.Found||changedProcess;Done=false;
        return true;
    }
    // One high-cost overlapping, different-layer candidate per registered form gets an early turn.
    // Only the top-triangle anchor is examined here. The later unbounded walk still examines every multiset.
    OutfitKey? EarlyPair(out Position? before){
        before=null;
        if(shape==groups.Length){size=1;shape=0;next=0;found=false;return null;}
        var group=groups[shape];
        if(!group.Layered||next==group.Items.Length){shape++;next=0;return null;}
        int other=next++;
        var first=group.Items[0];var candidate=group.Items[other];
        if(first.Layer==candidate.Layer||!first.Bounds.Near(candidate.Bounds,0)||
           !CompatiblePair(group,0,other))return null;
        before=At(other);
        earlyPartner[shape]=other;
        shape++;next=0;
        return OutfitKey.Canonical(group.Shape,new[]{first.Def,candidate.Def});
    }
    bool CompatiblePair(FormGroup group,int lower,int candidate){
        var pair=(shape,lower,candidate);
        if(!pairs.TryGetValue(pair,out bool allowed)){
            allowed=compatible(group.Shape,group.Defs[lower],group.Defs[candidate]);
            pairs.Add(pair,allowed);
        }
        return allowed;
    }
    internal OutfitKey? Step(out Position? before) {
        before=null;
        if(Done)return null;
        if(size==0)return EarlyPair(out before);
        if(shape==groups.Length){
            if(!found){Done=true;return null;}
            shape=0;size=checked(size+1);next=0;found=false;
            return null;
        }
        var group=groups[shape];
        if(next==group.Defs.Length){
            if(prefix.Count==0){shape++;next=0;}
            else {next=prefix[^1]+1;prefix.RemoveAt(prefix.Count-1);}
            return null;
        }
        int candidate=next++;
        foreach(int lower in prefix)if(!CompatiblePair(group,lower,candidate))return null;
        if(size==2&&prefix.Count==1&&prefix[0]==0&&candidate==earlyPartner[shape]){
            found=true;
            return null;
        }
        if(prefix.Count+1<size){prefix.Add(candidate);next=candidate;return null;}
        before=At(candidate);
        found=true;
        return OutfitKey.Canonical(group.Shape,prefix.Select(i=>group.Defs[i]).Append(group.Defs[candidate]));
    }
}

// Only idle-menu scheduling metadata. Cache reads and invalidation never trust this file.
internal sealed record WarmBookmark(int Version,long Epoch,string Catalog,WarmOutfitCursor.Position Position,
    Guid Process,WarmOutfitCursor.Position? VerifyLimit,WarmOutfitCursor.Position? VerifyNext);
public sealed partial class FitStore {
    internal (long Epoch,WarmBookmark? Cursor) ReadWarmBookmark()=>Locked(() => {
        long epoch=CurrentEpoch();
        string path=Path.Combine(root,"warm-cursor.v1");NoLink(path);
        var info=new FileInfo(path);
        if(info.Exists&&info.Length is >32 and <=1024*1024){
            var bytes=Verified(path,1024*1024);
            if(bytes!=null){
                try{
                    var record=JsonSerializer.Deserialize<WarmBookmark>(bytes.AsSpan(32));
                    if(record is {Version:1,Position:not null} && record.Epoch==epoch)return (epoch,record);
                }catch(JsonException){}
            }
        }
        return (epoch,(WarmBookmark?)null);
    });
    internal void WriteWarmBookmark(long epoch,WarmBookmark? bookmark) => Locked(() => {
        if(CurrentEpoch()!=epoch)return false;
        string path=Path.Combine(root,"warm-cursor.v1");NoLink(path);
        if(bookmark==null){if(File.Exists(path))File.Delete(path);}
        else {
            byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(bookmark);
            Atomic(path,f=>SharedFigureRuntime.Contracts.FitCacheStorageV1.Seal(f,bytes),CancellationToken.None);
        }
        return true;
    });
}
