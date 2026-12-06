using SharedFigureRuntime.Contracts;

int failures = 0;
void Check(string name, bool ok) {
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
    if (!ok) failures++;
}

// The native tick may have been observed already (e.g. by another figure), and
// this figure's next draw can land between ticks. Keep the host time local.
(float Main, float Delayed, float Start, float Packed) Trace(int last, double gap, bool dense) {
    var figure = new FigureFrame { Body = Matrix4x4.identity };
    Find.TickManager = new();
    int first = last - 308;
    void Draw(int tick, double fraction = 0) {
        Find.TickManager.TicksGame = tick;
        Time.realtimeSinceStartupAsDouble = (tick - first) / 60d;
        _ = BodyPartMotion.PreciseClock;
        Time.realtimeSinceStartupAsDouble += fraction / 60d;
        Time.frameCount++;
        ElasticMotion52.Begin(figure);
        if (BodyPartMotion.PreciseClock != tick + fraction)
            throw new Exception("Host did not deliver the requested native tick and render fraction");
    }
    for (int tick = first; tick <= last; tick++) Draw(tick);
    var idle = ElasticMotion52.Idle(figure.Pawn);
    if (idle.Pulses != 1 || idle.Amount == 0 || idle.Secondary == 0)
        throw new Exception("Need a visible pulse in both channels before skipping a draw");
    int end = last + (int)Math.Floor(gap);
    if (dense) for (int tick = last + 1; tick < end; tick++) Draw(tick);
    Draw(end, gap - Math.Floor(gap));
    return (idle.Amount, idle.Secondary, idle.Start, ElasticMotion52.Current.x);
}

double fraction = Math.ScaleB(1d, -20);
foreach (int last in new[] {466, 60 * (1 << 24) - 13}) {
    // The old-save integer clock has fewer representable fractional bits.
    double ulp = Math.BitIncrement((double)(last + 15)) - (last + 15);
    foreach (var (label, gap, continuous) in new[] {
        ("14", 14d, true), ("15", 15d, true), ("16", 16d, false),
        ("just below 15", 15d - fraction, true), ("just above 15", 15d + fraction, false),
        ("last representable before 15", 15d - ulp, true),
        ("first representable after 15", 15d + ulp, false) }) {
        var sparse = Trace(last, gap, false);
        var dense = Trace(last, gap, true);
        if (dense.Main == 0 || dense.Delayed == 0 || dense.Packed == 0)
            throw new Exception("Dense reference should have a visible pose");
        Console.WriteLine($"last={last} gap={gap:R} dense={dense} sparse={sparse}");
        Check($"native figure gap {label} after tick {last} preserves its boundary behavior",
            continuous ? sparse == dense : sparse == (0f, 0f, -1f, 0f));
    }
}

// Existing V1 consumers can still supply game seconds. At an integer tick they
// should retain the same queued pulse as the native entry, including across 8 s.
foreach (int ticks in new[] {14, 15, 16}) {
    var state = new IdleMotionV1();
    var before = state.SamplePrecise(466 / 60d, true, true, 17);
    var after = state.SamplePrecise((466 + ticks) / 60d, true, true, 17);
    Check($"V1 seconds caller classifies a gap of {ticks} ticks",
        ticks <= 15 ? after.Next == before.Next : after.Next != before.Next);
}

// Preview callers also own clocks in seconds, independent of the world tick grid.
double startSeconds = 507d / 64;
double deadline = startSeconds + .25d;
foreach (var (label, next, continuous) in new[] {
    ("before", Math.BitDecrement(deadline), true), ("at", deadline, true),
    ("after", Math.BitIncrement(deadline), false) }) {
    var state = new IdleMotionV1();
    var before = state.SamplePrecise(startSeconds, true, true, 17);
    var after = state.SamplePrecise(next, true, true, 17);
    Check($"V1 external seconds clock {label} its quarter-second deadline",
        continuous ? after.Next == before.Next : after.Next != before.Next);
}

return failures == 0 ? 0 : 1;
