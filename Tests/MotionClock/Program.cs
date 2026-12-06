using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

if (args.Contains("--long-save"))
    return LongSaveClock.Compare();

int failures = 0;
void Check(string name, bool passes) {
    Console.WriteLine($"{(passes ? "PASS" : "FAIL")} {name}");
    if (!passes) failures++;
}
float At(double realTime) {
    Time.realtimeSinceStartupAsDouble = realTime;
    return BodyPartMotion.Clock;
}
bool Near(float a, float b) => MathF.Abs(a - b) < 1e-4f;

var manager = Find.TickManager = new TickManager { TicksGame = 120 };
var signal = new ElasticSignal52();
float first = At(0);
signal.Sample(first / 60, 0, 0, 0, true);
float running = At(.01);
signal.Sample(running / 60, .04f, 0, 0, true);
float pose = signal.Amount;
int resets = signal.Resets;
Check("running frames interpolate and drive a live body pose", Near(running, 120.6f) && MathF.Abs(pose) > 1e-5f);
manager.Paused = true;
float frozen = At(.012);
signal.Sample(frozen / 60, .04f, 0, 0, true);
Console.WriteLine($"pause clock {running:R} -> {frozen:R}, pose {pose:R} -> {signal.Amount:R}, resets {resets} -> {signal.Resets}");
Check("pause preserves the live body pose and reset count", signal.Amount == pose && signal.Resets == resets);
Check("paused redraws preserve the last fraction", frozen == running && At(45) == running);
manager.Paused = false;
Check("first resumed draw excludes all observed pause time", At(80) == running);
Check("interpolation continues from the held fraction", Near(At(80.003), running + .18f));
Check("interpolation cannot exceed the next simulation tick", Near(At(90), 121));
manager.TicksGame++;
Check("a real tick starts a new interval", At(91) == 121);
manager.Paused = true;
manager.TicksGame += 5;
Check("tick advanced during pause starts at the new tick", At(93) == 126);
manager.Paused = false;
At(95);
At(95.012);
manager = Find.TickManager = new TickManager { TicksGame = 126 };
Check("another game at the same tick starts at fraction zero", At(99) == 126);
manager.TicksGame = 3;
Check("an actual tick rewind resets the interval", At(100) == 3);
BodyPartMotion.ReviewTick = 22.25f;
Check("explicit review sampling preserves its requested time", At(101) == 22.25f);
return failures == 0 ? 0 : 1;

// Only host clock input is simulated. The signal and clock under test are production code.
namespace Verse {
    sealed class TickManager {
        public int TicksGame;
        public bool Paused;
    }
    static class Find {
        public static TickManager TickManager;
    }
}
namespace UnityEngine {
    static class Time {
        public static double realtimeSinceStartupAsDouble;
        public static float realtimeSinceStartup => (float)realtimeSinceStartupAsDouble;
    }
    static class Mathf {
        public static float Clamp01(float value) => Math.Clamp(value, 0, 1);
    }
}
// ElasticSignal52.Sample does not call its separate clip-forwarding API.
namespace RatkinFacePlaybackTest {
    static class SharedIdleMotion {
        public static float Clip(float time) => throw new NotSupportedException();
    }
}
