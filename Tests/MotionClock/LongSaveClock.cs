using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

static class LongSaveClock {
    // Same production clock and kinematic consumer as ElasticMotion52.Begin.
    // Model a standing, visible body with no optional submitted pose, walking
    // .04 cells per tick on level ground. The renderer's input origin is supplied.
    static (float First, float Next, ElasticSignal52 Signal) Walk(int tick) {
        var manager = Find.TickManager = new TickManager { TicksGame = tick };
        Time.realtimeSinceStartupAsDouble = 0;
        var signal = new ElasticSignal52();
        float first = BodyPartMotion.Clock;
        signal.Sample(first / 60, 0, 0, 0, true);
        manager.TicksGame++;
        Time.realtimeSinceStartupAsDouble = 1.0 / 60;
        float next = BodyPartMotion.Clock;
        signal.Sample(next / 60, .04f, 0, 0, true);
        return (first, next, signal);
    }

    internal static int Compare() {
        var young = Walk(120);
        // A genuine pause keeps the integer tick fixed and must hold the last sample.
        Find.TickManager.Paused = true;
        Time.realtimeSinceStartupAsDouble += 30;
        float held = BodyPartMotion.Clock;
        float liveAmount = young.Signal.Amount;
        young.Signal.Sample(held / 60, .04f, 0, 0, true);
        bool pauseHeld = held == young.Next && young.Signal.Amount == liveAmount;
        var boundary = Walk((1 << 24) - 1);
        var old = Walk(1 << 24);
        Console.WriteLine($"Young 120 -> 121, clock {young.First:R} -> {young.Next:R}, amount {young.Signal.Amount:R}");
        Console.WriteLine($"Boundary 16777215 -> 16777216, clock {boundary.First:R} -> {boundary.Next:R}");
        Console.WriteLine($"Old 16777216 -> 16777217, clock {old.First:R} -> {old.Next:R}, amount {old.Signal.Amount:R}");
        if (!pauseHeld || young.Next != young.First + 1 || young.Signal.Amount >= 0 || boundary.Next <= boundary.First) {
            Console.Error.WriteLine("Inconclusive young, boundary or pause control.");
            return 2;
        }
        Console.WriteLine("PASS the preceding two integer clock samples differ; paused redraws hold the last sample");
        bool advanced = old.Next > old.First && old.Signal.Amount < 0;
        Console.WriteLine((advanced ? "PASS " : "FAIL ") + "one active tick in a late save advances the body signal");
        return advanced ? 0 : 1;
    }
}
