using RatkinFacePlaybackTest;

const int Seed = 17;
int failed = 0;
void Check(string name, bool passed) {
    Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name}");
    if (!passed) failed++;
}

var actor = new ElasticIdle52();
actor.Sample(1, true, false, Seed);
actor.Sample(1, true, true, Seed);
Check("adapter reports the same-time quiet edge and scheduled gap",
    actor.Quiet && actor.Next >= 5.5f && actor.Next <= 8.5f);

actor = new ElasticIdle52();
float t = 0;
for (int i = 0; i < 200; i++) {
    t = i * .05f;
    actor.Sample(t, true, true, Seed);
    if (MathF.Abs(actor.Amount) > .04f) break;
}
var held = (actor.Amount, actor.Secondary, actor.Start, actor.Pulses);
Check("adapter exposes the live pulse from the shared assembly",
    held.Pulses == 1 && held.Start >= 0 && MathF.Abs(held.Amount) > .04f);
actor.Sample(t, true, false, Seed);
Check("adapter reports the same-time cancellation and disarmed schedule",
    !actor.Quiet && float.IsPositiveInfinity(actor.Next));
actor.Sample(t, true, false, Seed);
Check("paused duplicate preserves the pulse time and both pose channels",
    held == (actor.Amount, actor.Secondary, actor.Start, actor.Pulses));
return failed == 0 ? 0 : 1;
