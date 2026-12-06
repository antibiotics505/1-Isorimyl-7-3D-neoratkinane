
using System;
using System.IO;

namespace RatkinSettingsEntryProof;

internal static class PhotoBakeWire {
    internal static byte[] Decode(byte[] packet,int width,int height,int channels){
        if(width<1||height<1||channels is not (1 or 4))throw new ArgumentException("Invalid preview format");
        int stride=checked(width*channels),count=checked(width*height);
        var result=new byte[checked(stride*height)];
        int read=0, remaining=count, x=0, write=result.Length-stride;
        while(read<packet.Length){
            if(packet.Length-read<channels+1)throw new InvalidDataException("Truncated preview run");
            int run=packet[read++];
            if(run==0||run>remaining)throw new InvalidDataException("Invalid preview run length");
            remaining-=run;
            for(int i=0;i<run;i++){
                for(int c=0;c<channels;c++)result[write+c]=packet[read+c];
                write+=channels;
                if(++x==width){x=0;write-=2*stride;}
            }
            read+=channels;
        }
        if(remaining!=0)throw new InvalidDataException("Incomplete preview packet");
        return result;
    }
}

