int failures = 0;
void Check(string label, bool ok) {
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {label}");
    if (!ok) failures++;
}

(float Main,float Delayed) Capture(double last, double next, bool dense) {
    var actor = new SettingsActor();
    for (int i = 0; i <= 154; i++) actor.Frame(i / 20d);
    var before = actor.Frame(last);
    if (before.Main == 0 || before.Delayed == 0) throw new Exception("Need a live portrait pulse");
    if (dense) actor.Frame(last + .125);
    return actor.Frame(next);
}
// The two ordinary millisecond starts round in opposite directions in a float.
foreach (var (label, last) in new[] {("A", 7.753), ("B", 7.754)}) {
    double deadline = last + .25;
    if (deadline - last != .25) throw new Exception("Fixture needs an exact quarter second");
    // Millisecond endpoints and one 100 ns timer step to either side. The
    // host supplies these timestamps; this fixture does not measure the OS.
    double timerStep = 1d / TimeSpan.TicksPerSecond;
    foreach (var (name,next,continuous) in new[] {
        ("before", deadline - timerStep, true), ("at", deadline, true),
        ("after", deadline + timerStep, false) }) {
        var sparse = Capture(last, next, false);
        var dense = Capture(last, next, true);
        Console.WriteLine($"portrait at {last:R} {name} gap={next-last:R} dense={dense} sparse={sparse}");
        Check($"portrait {label} {name} its deadline samples both visible channels",
              dense.Main != 0 && dense.Delayed != 0 && (continuous ? sparse == dense : sparse == (0f,0f)));
    }
}
return failures == 0 ? 0 : 1;
