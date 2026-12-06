using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

static class LongSaveClock {
    // Same production clock and kinematic consumer as ElasticMotion52.Begin.
    // Model a standing, visible body with no optional submitted pose, walking
    // .04 cells per tick on level ground. The renderer's input origin is supplied.
#if LEGACY_CLOCK
    static double Clock => BodyPartMotion.Clock;
    static void Sample(ElasticSignal52 signal,double tick,float x) => signal.Sample((float)tick/60,x,0,0,true);
#else
    static double Clock => BodyPartMotion.PreciseClock;
    static void Sample(ElasticSignal52 signal,double tick,float x) => signal.SamplePrecise(tick/60,x,0,0,true);
#endif
    static (double First, double Next, ElasticSignal52 Signal) Walk(int tick) {
        var manager = Find.TickManager = new TickManager { TicksGame = tick };
        Time.realtimeSinceStartupAsDouble = 0;
        var signal = new ElasticSignal52();
        double first = Clock;
        Sample(signal,first,0);
        manager.TicksGame++;
        Time.realtimeSinceStartupAsDouble = 1.0 / 60;
        double next = Clock;
        Sample(signal,next,.04f);
        return (first, next, signal);
    }

    internal static int Compare() {
        var young = Walk(120);
        // A genuine pause keeps the integer tick fixed and must hold the last sample.
        Find.TickManager.Paused = true;
        Time.realtimeSinceStartupAsDouble += 30;
        double held = Clock;
        float liveAmount = young.Signal.Amount;
        Sample(young.Signal,held,.04f);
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
