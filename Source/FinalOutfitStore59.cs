#nullable enable
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed partial class FitStore {
    const int FinalHeader=4+8+32+4;
    internal long FinalCommits;

    string FinalPath(string key){
        var path=Path.Combine(root,key+".outfit");
        NoLink(path);
        return path;
    }

    internal byte[]? ReadFinal(string key,out long epoch,CancellationToken token=default){
        epoch=-1;
        if(!KeyValid(key))return null;
        token.ThrowIfCancellationRequested();
        try{
            long before=ReadContactEpoch();
            var body=LoadFinal(key,before,token);
            if(before!=ReadContactEpoch())return null;
            epoch=before;
            return body;
        }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){return null;}
    }

    byte[]? LoadFinal(string key,long epoch,CancellationToken token){
        FileStream file;
        try{file=new FileStream(FinalPath(key),FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        using(file){
            Span<byte> header=stackalloc byte[FinalHeader];
            Span<byte> digest=stackalloc byte[32];
            if(file.Length<=FinalHeader+32)return null;
            file.ReadExactly(header);
            int length=BinaryPrimitives.ReadInt32LittleEndian(header[44..]);
            if(!header[..4].SequenceEqual("RFO1"u8)||BinaryPrimitives.ReadInt64LittleEndian(header[4..])!=epoch||
                !header.Slice(12,32).SequenceEqual(Convert.FromHexString(key))||length<=0||length>Array.MaxLength||
                file.Length!=(long)length+FinalHeader+32)return null;
            file.ReadExactly(digest);
            var payload=new byte[length];
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(header);
            for(int at=0;at<payload.Length;){
                token.ThrowIfCancellationRequested();
                var part=payload.AsSpan(at,Math.Min(65536,length-at));
                file.ReadExactly(part);hash.AppendData(part);at+=part.Length;
            }
            return hash.GetHashAndReset().AsSpan().SequenceEqual(digest)?payload:null;
        }
    }

    internal bool WriteFinal(string key,long epoch,byte[] payload,CancellationToken token){
        if(!KeyValid(key)||epoch<0||payload.Length==0)return false;
        token.ThrowIfCancellationRequested();
        try{
            return Locked(()=>{
                token.ThrowIfCancellationRequested();
                if(ReadContactEpoch()!=epoch)return false;
                var prior=LoadFinal(key,epoch,token);
                if(prior!=null&&prior.AsSpan().SequenceEqual(payload))return true;
                byte[] header=new byte[FinalHeader];
                "RFO1"u8.CopyTo(header);
                BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(4),epoch);
                Convert.FromHexString(key).CopyTo(header,12);
                BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(44),payload.Length);
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(header);hash.AppendData(payload);
                var digest=hash.GetHashAndReset();
                Atomic(FinalPath(key),file=>{
                    file.Write(header);file.Write(digest);
                    for(int at=0;at<payload.Length;){
                        token.ThrowIfCancellationRequested();
                        int count=Math.Min(65536,payload.Length-at);file.Write(payload,at,count);at+=count;
                    }
                },token);
                Interlocked.Increment(ref FinalCommits);
                return true;
            });
        }catch(Exception e) when(StorageError(e)||e is InvalidDataException or OverflowException){return false;}
    }
}
