#nullable enable
namespace RatkinFacePlaybackTest.ClothingCache;

public sealed partial class FitStore {
    // Preserve the original constructor for external callers. Capacity was a disk quota
    // in v1; new stores grow on demand and use the actual installed mod as their owner.
    public FitStore(string saveDataRoot,long capacity=48*1024*1024)
        :this(PlaybackMod.Pack?.RootDir??throw new IOException("Mod installation is not ready"),saveDataRoot){}
}
