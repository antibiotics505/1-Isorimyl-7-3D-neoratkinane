
using System;

namespace RatkinSettingsEntryProof;

// Geometry and texture ownership live with the host; the compositor only owns pixels.
public sealed class PhotoWipePixels {
    readonly byte[][] masks;
    readonly byte[] current, snapshot;
    byte[] source, target;
    int phase;
    public PhotoWipePixels(byte[][] masks, byte[] initial) {
        ArgumentNullException.ThrowIfNull(initial);
        if (initial.Length == 0 || initial.Length % 4 != 0 || masks.Length < 2)
            throw new ArgumentException("Invalid wipe geometry");
        foreach (var mask in masks)
            if (mask.Length != initial.Length / 4) throw new ArgumentException("Mask bounds differ");
        this.masks = masks;
        for (int i=0;i<masks[0].Length;i++)
            if (masks[0][i]!=0 || masks[masks.Length-1][i]!=255) throw new ArgumentException("Wipe endpoints must be exact");
        current = (byte[])initial.Clone();
        snapshot = new byte[initial.Length];
        source = target = initial;
        phase = masks.Length-1;
    }
    public byte[] Current => current;
    public void Reset(byte[] pixels) {
        if(pixels.Length!=current.Length)throw new ArgumentException("Photo bounds differ",nameof(pixels));
        Buffer.BlockCopy(pixels,0,current,0,current.Length);
        source=target=pixels;phase=masks.Length-1;
    }
    public void Begin(byte[] next) {
        if (next.Length!=current.Length) throw new ArgumentException("Photo bounds differ",nameof(next));
        if (phase == masks.Length-1) source=target;
        else { Buffer.BlockCopy(current,0,snapshot,0,current.Length); source=snapshot; }
        target=next;
        phase=0; // Current already contains the first frame of the new transition.
    }
    public bool Present(int requestedPhase) {
        int next=Math.Clamp(requestedPhase,0,masks.Length-1);
        if(next==phase)return false;
        var mask=masks[next];
        var prev=masks[phase];
        for(int i=0,j=0;i<mask.Length;i++,j+=4){
            int t=mask[i];
            if(t==prev[i])continue;
            int inv=255-t;
            for(int c=0;c<4;c++)current[j+c]=(byte)((source[j+c]*inv+target[j+c]*t+127)/255);
        }
        phase=next;
        return true;
    }
}

