namespace Fixture;

static class Program {
    record struct Frame(Vector3 Left, Vector3 Right, bool Held, Vector3 Anchor) {
        public bool Matches(Frame other) => Near(Left, other.Left) && Near(Right, other.Right)
            && Held == other.Held && (!Held || Near(Anchor, other.Anchor));
    }

    static bool Near(Vector3 a, Vector3 b) => (a - b).magnitude < .00001f;
    static int failures;

    static Pawn Start(int tick, string job, bool holding = false) {
        Find.TickManager = new TickManager { TicksGame = tick };
        var pawn = new Pawn { thingIDNumber = 31, Spawned = true };
        pawn.CurJob = new Job { def = new Def { defName = job } };
        pawn.jobs.curDriver = new JobDriver { Current = new Toil {
            debugName = job == "Reading" ? "Reading" : "MakeNewToils",
            defaultCompleteMode = ToilCompleteMode.Delay
        }};
        if (holding) pawn.carryTracker.CarriedThing = new Thing();
        return pawn;
    }

    static Frame Render(Pawn pawn, Vector3 origin = default) {
        Time.frameCount++;
        DailyHands.BeginFigure(pawn);
        int mask = 0;
        Vector3 left = default, right = default;
        Graphics.OnSubmit = (mesh, submitted) => {
            if (mesh == 0) { left = submitted - origin; mask |= 1; }
            if (mesh == 2) { right = submitted - origin; mask |= 2; }
        };
        HandPoses.Draw(new FigureFrame { Pawn = pawn }, Matrix4x4.Translate(origin), new MaterialPropertyBlock());
        if (mask != 3) throw new Exception("Expected both visible hand meshes");
        Vector3 anchor = default;
        bool held = DailyHands.HeldAnchor(pawn, ref anchor);
        return new Frame(left, right, held, anchor - origin);
    }

    static Frame[] Read(int start) {
        var pawn = Start(start, "Reading", holding: true);
        var frames = new List<Frame> { Render(pawn) };
        Time.realtimeSinceStartupAsDouble += .5 / 60;
        frames.Add(Render(pawn));
        for (int i = 1; i <= 12; i++) {
            Find.TickManager.TicksGame = start + i;
            frames.Add(Render(pawn));
        }
        return frames.ToArray();
    }

    static void Check(string label, bool ok) {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + label);
        if (!ok) failures++;
    }

    static void CompareRead(Frame[] reference, int start) {
        var frames = Read(start);
        int first = Array.FindIndex(frames, sample => !sample.Held);
        Check($"tick {start} publishes the carried book on each two-hand pass", first == -1);
        int difference = Enumerable.Range(0, frames.Length).FirstOrDefault(i => !frames[i].Matches(reference[i]), -1);
        if (difference >= 0) Console.WriteLine($"reading start={start} first divergent draw={difference}");
        Check($"tick {start} matches the young reach and book anchor for half a tick and twelve ticks", difference == -1);
    }

    static Frame[] Release(int start) {
        var pawn = Start(start, "Reading", holding: true);
        Render(pawn);
        Find.TickManager.TicksGame += 12;
        var engaged = Render(pawn);
        if (!engaged.Held) throw new Exception("Both hands must own the book before release");
        pawn.jobs.curDriver = null;
        pawn.CurJob = null;
        var frames = new List<Frame> { Render(pawn) };
        for (int offset = 1; offset <= 18; offset++) {
            Find.TickManager.TicksGame++;
            frames.Add(Render(pawn));
        }
        return frames.ToArray();
    }

    static Frame[] Throw(int start) {
        var pawn = Start(start, "Play_Horseshoes");
        var frames = new List<Frame>();
        // Twenty ticks engage the hand fully before the native phase starts.
        for (int offset = 0; offset < 60; offset++) {
            Find.TickManager.TicksGame = start + offset;
            var frame = Render(pawn);
            if (offset >= 20) frames.Add(frame);
        }
        return frames.ToArray();
    }

    public static int Main() {
        const int boundary = 1 << 24;
        // The checked clearance is outside the idle hands, so the first
        // part of the normal reach is visible in the submitted coordinates.
        Clothing59.Fit.TransitLeftX = -.47f;
        Clothing59.Fit.TransitRightX = .51f;
        var young = Read(120);
        Check("young reading reaches between native ticks and advances on tick one",
            !young[0].Matches(young[1]) && !young[1].Matches(young[2]) && young.All(f => f.Held));
        CompareRead(young, boundary - 3);
        CompareRead(young, boundary);
        CompareRead(young, boundary + 3);

        var pawn = Start(boundary, "Reading", holding: true);
        Render(pawn);
        Find.TickManager.TicksGame += 4;
        var active = Render(pawn);
        Find.TickManager.Paused = true;
        Time.realtimeSinceStartupAsDouble += 1;
        var paused = Render(pawn);
        pawn.Map = new object();
        Time.realtimeSinceStartupAsDouble += 60;
        var moved = Render(pawn, new Vector3(5, 0, 8));
        Check("paused render and map transform retain local hands and book", active.Held && active.Matches(paused) && active.Matches(moved));
        pawn.jobs.curDriver = null;
        pawn.CurJob = null;
        var cancelled = Render(pawn);
        Check("same paused tick cancellation withdraws the book and restores native hands",
            !cancelled.Held && Near(cancelled.Left, young[0].Left) && Near(cancelled.Right, young[0].Right));

        var firstAfterLoad = Read(120)[0];
        Check("fresh pawn and tick manager after loading start at the normal first read pose", firstAfterLoad.Matches(young[0]));
        var shortRelease = Release(120);
        var longRelease = Release(boundary);
        Check("unpaused cancellation withdraws the prop immediately and keeps the normal fade",
            !shortRelease[0].Held && !shortRelease[5].Matches(shortRelease[18]) &&
            Near(shortRelease[18].Left, young[0].Left) && Near(shortRelease[18].Right, young[0].Right));
        int releaseMismatch = Enumerable.Range(0, longRelease.Length).FirstOrDefault(i => !longRelease[i].Matches(shortRelease[i]), -1);
        if (releaseMismatch >= 0) Console.WriteLine($"release first divergent tick={releaseMismatch}");
        Check("aged cancellation keeps all native fade samples", releaseMismatch == -1);

        var shortThrow = Throw(2 * 400 - 31 - 33 - 20);
        var longThrow = Throw((boundary / 400 + 1) * 400 - 31 - 33 - 20);
        Check("native horseshoes phase advances its submitted hand", !shortThrow[1].Matches(shortThrow[2]));
        int mismatch = Enumerable.Range(0, longThrow.Length).FirstOrDefault(i => !longThrow[i].Matches(shortThrow[i]), -1);
        if (mismatch >= 0) Console.WriteLine($"horseshoes first divergent phase tick={mismatch}");
        Check("aged horseshoes uses the same 400-tick stroke", mismatch == -1);
        return failures == 0 ? 0 : 1;
    }
}
