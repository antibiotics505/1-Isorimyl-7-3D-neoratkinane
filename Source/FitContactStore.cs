#nullable enable
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace RatkinFacePlaybackTest.ClothingCache;

public sealed partial class FitStore {
    // SHA256(header + body), RKS1/RKL1, encoding byte, epoch, vertex count, binary key, body.
    // An empty body is a proved identity result. Changed straps contain positions and normals; lining reuses the original normals.
    const int ContactHeader = 49, ContactDigest = 32;
    internal long ContactCommits;

    static int Stride(bool positionsOnly)=>positionsOnly?12:24;

    static bool ContactSize(string key,int count,bool positionsOnly) =>
        KeyValid(key) && count>0 && (long)Stride(positionsOnly)*count<=Array.MaxLength-ContactHeader-ContactDigest;

    string ContactPath(string key,bool positionsOnly) {
        var path=Path.Combine(root,key+(positionsOnly?".lining":".strap"));
        NoLink(path);
        return path;
    }

    long ReadContactEpoch() {
        NoLink(Path.GetDirectoryName(root)!);
        NoLink(root);
        NoLink(epochPath);
        try {
            using var file=new FileStream(epochPath,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(file.Length is <=0 or >20) throw new InvalidDataException("Invalid fit epoch");
            Span<byte> marker=stackalloc byte[(int)file.Length];
            file.ReadExactly(marker);
            return long.Parse(Encoding.ASCII.GetString(marker),NumberStyles.None,CultureInfo.InvariantCulture);
        } catch(FileNotFoundException){return 0;}
          catch(DirectoryNotFoundException){return 0;}
    }

    // Last-chance renderer reads can overlap a worker committing another key. Completed files and
    // the epoch marker are replaced atomically. Do not wait on its named mutex or block Clear.
    internal byte[]? ReadContact(string key,int expected,out long epoch,bool positionsOnly=false) {
        epoch=-1;
        if(!ContactSize(key,expected,positionsOnly))return null;
        try {
            long start=ReadContactEpoch();
            var result=LoadContact(key,start,expected,positionsOnly);
            if(result!=null && ReadContactEpoch()!=start)return null;
            epoch=start;
            return result;
        } catch(Exception error) when(StorageError(error)||error is InvalidDataException or OverflowException){
            return null;
        }
    }

    internal byte[]? ReadContact(string key,long epoch,int expected,bool positionsOnly=false) {
        var result=ReadContact(key,expected,out var actual,positionsOnly);
        return actual==epoch?result:null;
    }

    static bool FiniteContact(ReadOnlySpan<byte> vectors) {
        for(int i=0;i<vectors.Length;i+=4)
            if((BinaryPrimitives.ReadUInt32LittleEndian(vectors[i..])&0x7f800000u)==0x7f800000u)return false;
        return true;
    }

    byte[]? LoadContact(string key,long epoch,int expected,bool positionsOnly) {
        var path=ContactPath(key,positionsOnly);
        FileStream file;
        try{file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        using(file) {
            int length=checked(Stride(positionsOnly)*expected);
            if(file.Length<ContactDigest+ContactHeader || file.Length>(long)ContactDigest+ContactHeader+length)return null;
            Span<byte> digest=stackalloc byte[ContactDigest];
            Span<byte> header=stackalloc byte[ContactHeader];
            file.ReadExactly(digest);
            file.ReadExactly(header);
            if(!header[..4].SequenceEqual(positionsOnly?"RKL1"u8:"RKS1"u8) || header[4]>1 ||
                BinaryPrimitives.ReadInt64LittleEndian(header[5..])!=epoch ||
                BinaryPrimitives.ReadInt32LittleEndian(header[13..])!=expected ||
                !header[17..].SequenceEqual(Convert.FromHexString(key)))return null;
            int bodyLength=(int)(file.Length-ContactDigest-ContactHeader);
            if(header[4]==0 && bodyLength!=0 && bodyLength!=length || header[4]==1 && bodyLength==0)return null;
            var body=new byte[bodyLength];
            file.ReadExactly(body);
            using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            sha.AppendData(header);
            sha.AppendData(body);
            if(!sha.GetHashAndReset().AsSpan().SequenceEqual(digest))return null;
            if(header[4]==0)return FiniteContact(body)?body:null;
            var raw=new byte[length];
            using var decoder=new BrotliDecoder();
            if(decoder.Decompress(body,raw,out int consumed,out int written)!=System.Buffers.OperationStatus.Done ||
                consumed!=body.Length || written!=raw.Length || !FiniteContact(raw))return null;
            return raw;
        }
    }

    internal bool WriteContact(string key,long epoch,int expected,byte[] packed,CancellationToken token,bool positionsOnly=false) {
        token.ThrowIfCancellationRequested();
        if(epoch<0 || !ContactSize(key,expected,positionsOnly) ||
            (packed.Length!=0 && packed.Length!=(long)Stride(positionsOnly)*expected) || !FiniteContact(packed))return false;
        // Compression and hashing run on the producer, outside the publication lock. Keep raw when
        // compression would not save bytes. Storage grows with distinct geometry, independently of slots.
        var body=packed;
        int size=body.Length;
        byte codec=0;
        if(size>0){
            var compressed=new byte[size];
            if(BrotliEncoder.TryCompress(packed,compressed,out var used,1,22) && used<size){
                codec=1; body=compressed; size=used;
            }
        }
        token.ThrowIfCancellationRequested();
        var header=new byte[ContactHeader];
        (positionsOnly?"RKL1"u8:"RKS1"u8).CopyTo(header);
        header[4]=codec;
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(5),epoch);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(13),expected);
        Convert.FromHexString(key).CopyTo(header,17);
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(header);
        sha.AppendData(body,0,size);
        var digest=sha.GetHashAndReset();
        try {
            return Locked(()=>{
                token.ThrowIfCancellationRequested();
                if(CurrentEpoch()!=epoch)throw new OperationCanceledException("Fit cache was cleared");
                // Another process or a replacement execution may have committed since our miss.
                if(LoadContact(key,epoch,expected,positionsOnly)!=null)return true;
                Atomic(ContactPath(key,positionsOnly),file=>{
                    file.Write(digest);
                    file.Write(header);
                    file.Write(body,0,size);
                },token);
                Interlocked.Increment(ref ContactCommits);
                return true;
            });
        } catch(Exception error) when(StorageError(error)||error is InvalidDataException or OverflowException){
            Interlocked.Increment(ref Failures);
            return false;
        }
    }

    IEnumerable<FileInfo> ExtraClearEntries() {
        if(!Directory.Exists(root))yield break;
        var directory=new DirectoryInfo(root);
        foreach(var file in directory.EnumerateFiles("*.strap").Concat(directory.EnumerateFiles("*.lining")).Concat(directory.EnumerateFiles("*.outfit"))){
            if(KeyValid(Path.GetFileNameWithoutExtension(file.Name)) && (file.Attributes&FileAttributes.ReparsePoint)==0)
                yield return file;
        }
        foreach(var hint in directory.EnumerateFiles("*.fit-hints"))
            if(HintFileName(hint))yield return hint;
        var cursor=new FileInfo(Path.Combine(root,"warm-cursor.v1"));
        if(cursor.Exists && (cursor.Attributes&FileAttributes.ReparsePoint)==0)yield return cursor;
    }
}
