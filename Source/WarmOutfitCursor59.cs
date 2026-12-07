#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RatkinFacePlaybackTest.ClothingCache;

// One candidate or backtrack per Step. Iterative deepening shares
// time across shapes and reaches every finite multiset even for a self-compatible Def.
internal sealed class WarmOutfitCursor {
    internal sealed record Position(int Size,int Shape,int[] Prefix,int Next,bool Found);
    readonly (string Shape,string[] Defs)[] groups;
    readonly Func<string,string,string,bool> compatible;
    readonly List<int> prefix=new();
    readonly Dictionary<(int,int,int),bool> pairs=new();
    int size=1,shape,next;
    bool found;
    internal bool Done {get; private set;}
    internal int Size=>size;
    internal string Catalog {get;}

    public WarmOutfitCursor(IEnumerable<Garment> assets,Func<string,string,string,bool> compatible,
        params Guid[] dependencies) {
        groups=assets.GroupBy(item=>item.Shape,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal)
            .Select(g=>(g.Key,g.Select(item=>item.Def).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray())).ToArray();
        this.compatible=compatible;
        using var identity=new MemoryStream();
        using var writer=new BinaryWriter(identity,Encoding.UTF8,true);
        foreach(var dependency in dependencies)writer.Write(dependency.ToByteArray());
        foreach(var group in groups){
            writer.Write(group.Shape);writer.Write(group.Defs.Length);
            foreach(string def in group.Defs)writer.Write(def);
        }
        writer.Flush();
        Catalog=Convert.ToHexString(SHA256.HashData(identity.GetBuffer().AsSpan(0,(int)identity.Length)));
    }
    internal Position Snapshot()=>new(size,shape,prefix.ToArray(),next,found);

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
        if(p.Size<1||p.Prefix==null||p.Prefix.Length>=p.Size||p.Shape<0||p.Shape>groups.Length)return false;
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
        prefix.Clear();prefix.AddRange(p.Prefix);size=p.Size;shape=p.Shape;next=p.Next;found=p.Found||changedProcess;Done=false;
        return true;
    }
    internal OutfitKey? Step(out Position? before) {
        before=null;
        if(Done)return null;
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
        foreach(int lower in prefix){
            var pair=(shape,lower,candidate);
            if(!pairs.TryGetValue(pair,out bool allowed)){
                allowed=compatible(group.Shape,group.Defs[lower],group.Defs[candidate]);
                pairs.Add(pair,allowed);
            }
            if(!allowed)return null;
        }
        if(prefix.Count+1<size){prefix.Add(candidate);next=candidate;return null;}
        before=new(size,shape,prefix.ToArray(),candidate,found);
        found=true;
        return OutfitKey.Of(group.Shape,prefix.Select(i=>group.Defs[i]).Append(group.Defs[candidate]));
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
