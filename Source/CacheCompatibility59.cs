namespace RatkinFacePlaybackTest;

// Explicit author-controlled cache compatibility versions.
// Compatible recompiles and unrelated mod changes keep valid cache entries;
// advance the relevant token only when solver semantics, output contracts,
// or cache payload formats change incompatibly.
internal static class CacheCompatibility59 {
    public const string PanelSolverVersion = "ratkin-panel-v1";
    public const string DrapeSheetVersion = "ratkin-drape-v1";
    public const string BodySurfaceVersion = "ratkin-body-surface-v1";
    public const string StrapContactVersion = "ratkin-strap-contact-v1";
    public const string StrapLiningVersion = "ratkin-strap-lining-v1";
    public const string FinalOutfitVersion = "ratkin-final-outfit-v1";
    public const string ShellHairVersion = "ratkin-shell-hair-v1";
    public const string WarmCursorVersion = "ratkin-warm-cursor-v1";

    // Runtime-evaluated so an explicit version bump in SharedFigureRuntime
    // takes effect without recompiling Ratkin, while compatible SharedFigureRuntime
    // recompiles keep the exact same token.
    public static string SharedSolverVersion =>
        SharedFigureRuntime.Contracts.ApparelContactV1.CacheCompatibilityVersion();

    public static string PanelEngineVersion => PanelSolverVersion + "/" + SharedSolverVersion;
    public static string ReceiptRuntimeVersion => DrapeSheetVersion + "/" + SharedSolverVersion;
    public static string ReadAheadHintScope => FinalOutfitVersion + "/" + SharedSolverVersion;

    public static string[] WarmCursorVersions => new[] {
        WarmCursorVersion,
        SharedSolverVersion,
        FinalOutfitVersion,
        BodySurfaceVersion,
        StrapContactVersion,
        StrapLiningVersion,
        DrapeSheetVersion,
        PanelSolverVersion,
        ClothingFitCache59.SolverRevision,
        PanelFitKernel59.Revision
    };
}
