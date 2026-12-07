using System;
using System.Diagnostics;
using System.Threading;
using Verse;

namespace RatkinFacePlaybackTest;

// Closed-loop, load-adaptive frame-pacing governor for background outfit solving
// and main-thread mesh installation. Deliberately trades total solve duration
// for gameplay frame smoothness under load (never a fixed sleep, never a runtime
// timeout or synchronous fallback).
internal static class SolvePacer59 {
    internal sealed class ScheduleSnapshot {
        public readonly bool InPlay;
        public readonly bool Paused;
        public readonly int TimeSpeed;
        public readonly bool HasVisibleWork;
        public readonly double EmaFrameMs;
        public readonly double BaselineFrameMs;
        public readonly double RecentPeakMs;
        public readonly double LastFrameMs;
        public readonly bool LastFrameHadGc;
        public readonly int GcCooldownFrames;
        public readonly double LoadPressure;
        public readonly double SpikePressure;
        public readonly bool ShouldStartOffscreenCold;
        public readonly bool PauseOffscreenWorker;
        public readonly double VisibleQuantumMs;
        public readonly int VisibleYieldMs;
        public readonly double OffscreenQuantumMs;
        public readonly int OffscreenYieldMs;

        public ScheduleSnapshot(
            bool inPlay, bool paused, int timeSpeed, bool hasVisibleWork,
            double emaFrameMs, double baselineFrameMs, double recentPeakMs, double lastFrameMs,
            bool lastFrameHadGc, int gcCooldownFrames, double loadPressure, double spikePressure,
            bool shouldStartOffscreenCold, bool pauseOffscreenWorker,
            double visibleQuantumMs, int visibleYieldMs, double offscreenQuantumMs, int offscreenYieldMs) {
            InPlay = inPlay;
            Paused = paused;
            TimeSpeed = timeSpeed;
            HasVisibleWork = hasVisibleWork;
            EmaFrameMs = emaFrameMs;
            BaselineFrameMs = baselineFrameMs;
            RecentPeakMs = recentPeakMs;
            LastFrameMs = lastFrameMs;
            LastFrameHadGc = lastFrameHadGc;
            GcCooldownFrames = gcCooldownFrames;
            LoadPressure = loadPressure;
            SpikePressure = spikePressure;
            ShouldStartOffscreenCold = shouldStartOffscreenCold;
            PauseOffscreenWorker = pauseOffscreenWorker;
            VisibleQuantumMs = visibleQuantumMs;
            VisibleYieldMs = visibleYieldMs;
            OffscreenQuantumMs = offscreenQuantumMs;
            OffscreenYieldMs = offscreenYieldMs;
        }
    }

    internal sealed class PacerCore {
        readonly object wakeLock = new();
        int wakeEpoch;

        // Owner-thread (main thread) mutable state; published lock-free via immutable ScheduleSnapshot.
        bool inPlay;
        bool paused;
        int timeSpeed;
        bool hasVisibleWork;
        double emaFrameMs = 8.0;
        double baselineFrameMs = 10.0;
        double recentPeakMs = 8.0;
        double lastFrameMs = 8.0;
        bool lastFrameHadGc;
        int gcCooldownFrames;
        int visibleSkipStreak;
        int visibleSkipCooldown;
        int currentFrameId = int.MinValue;
        bool frameSliceConsumed;
        bool frameVisibleDeferralEvaluated;
        bool frameVisibleDeferred;

        volatile ScheduleSnapshot snapshot = CreateUnrestrictedSnapshot();

        long workerYields;
        long workerYieldMs;
        long workerOvershootYields;
        long offscreenPauseSlices;
        long mainDeferredVisible;
        long mainDeferredOffscreen;
        long mainBudgetSkippedSameFrame;
        long offscreenColdDeferrals;

        static ScheduleSnapshot CreateUnrestrictedSnapshot() => new(
            inPlay: false, paused: true, timeSpeed: 0, hasVisibleWork: false,
            emaFrameMs: 8.0, baselineFrameMs: 10.0, recentPeakMs: 8.0, lastFrameMs: 8.0,
            lastFrameHadGc: false, gcCooldownFrames: 0, loadPressure: 0.0, spikePressure: 0.0,
            shouldStartOffscreenCold: true, pauseOffscreenWorker: false,
            visibleQuantumMs: double.PositiveInfinity, visibleYieldMs: 0,
            offscreenQuantumMs: double.PositiveInfinity, offscreenYieldMs: 0);

        public ScheduleSnapshot CurrentSnapshot => snapshot;
        public double LoadPressure => snapshot.LoadPressure;
        public double EmaFrameMs => snapshot.EmaFrameMs;
        public double BaselineFrameMs => snapshot.BaselineFrameMs;
        public double RecentPeakMs => snapshot.RecentPeakMs;
        public long WorkerYields => Interlocked.Read(ref workerYields);
        public long WorkerYieldMs => Interlocked.Read(ref workerYieldMs);
        public long WorkerOvershootYields => Interlocked.Read(ref workerOvershootYields);
        public long OffscreenPauseSlices => Interlocked.Read(ref offscreenPauseSlices);
        public long MainDeferredVisible => Interlocked.Read(ref mainDeferredVisible);
        public long MainDeferredOffscreen => Interlocked.Read(ref mainDeferredOffscreen);
        public long MainBudgetSkippedSameFrame => Interlocked.Read(ref mainBudgetSkippedSameFrame);
        public long OffscreenColdDeferrals => Interlocked.Read(ref offscreenColdDeferrals);

        public void RecordOffscreenColdDeferral() => Interlocked.Increment(ref offscreenColdDeferrals);

        public void ObserveFrame(bool isPlaying, bool isPaused, int speed, double frameMs, bool visibleWorkActive, bool anyGcThisFrame) =>
            ObserveFrame(isPlaying, isPaused, speed, frameMs, visibleWorkActive, anyGcThisFrame, unchecked(currentFrameId + 1));

        public void ObserveFrame(bool isPlaying, bool isPaused, int speed, double frameMs, bool visibleWorkActive, bool anyGcThisFrame, int frameId) {
            bool wasBusyOffscreen = snapshot.PauseOffscreenWorker;
            bool wasYieldingVisible = snapshot.VisibleYieldMs > 0;
            inPlay = isPlaying;
            paused = isPaused;
            timeSpeed = speed;
            hasVisibleWork = visibleWorkActive;
            lastFrameHadGc = anyGcThisFrame;
            currentFrameId = frameId;
            frameSliceConsumed = false;
            frameVisibleDeferralEvaluated = false;
            frameVisibleDeferred = false;

            bool shouldWake = false;
            ScheduleSnapshot next;
            if (!isPlaying || isPaused) {
                emaFrameMs = 8.0;
                baselineFrameMs = 10.0;
                recentPeakMs = 8.0;
                lastFrameMs = 8.0;
                gcCooldownFrames = 0;
                visibleSkipStreak = 0;
                visibleSkipCooldown = 0;
                next = CreateUnrestrictedSnapshot();
                shouldWake = wasBusyOffscreen || wasYieldingVisible;
            } else {
                double clamped = double.IsFinite(frameMs) ? Math.Clamp(frameMs, 1.0, 250.0) : 16.0;
                lastFrameMs = clamped;
                emaFrameMs = emaFrameMs * 0.85 + clamped * 0.15;
                // Slow scene baseline distinguishes steady late-game frame times (e.g. 25-30ms) from transient spikes.
                double baselineSample = Math.Clamp(clamped, 6.0, 45.0);
                baselineFrameMs = baselineFrameMs * 0.96 + baselineSample * 0.04;
                recentPeakMs = Math.Max(clamped, recentPeakMs * 0.92);
                if (anyGcThisFrame) gcCooldownFrames = 3;
                else if (gcCooldownFrames > 0) gcCooldownFrames--;
                if (visibleSkipCooldown > 0) visibleSkipCooldown--;

                double headroomTerm = Math.Clamp((emaFrameMs - 11.0) / 14.0, 0.0, 1.0);
                double excessPeakMs = Math.Max(0.0, recentPeakMs - Math.Max(16.0, baselineFrameMs));
                double spikeTerm = Math.Clamp(excessPeakMs / 24.0, 0.0, 1.0);
                double speedTerm = timeSpeed >= 4 ? 0.55 : timeSpeed == 3 ? 0.30 : timeSpeed == 2 ? 0.10 : 0.0;
                double gcTerm = gcCooldownFrames > 0 ? 0.45 : 0.0;

                // Overall pressure governs offscreen gating (strictly respects constrained headroom).
                double loadPressure = Math.Clamp(Math.Max(headroomTerm, spikeTerm * 0.85) + speedTerm * 0.65 + gcTerm * 0.50, 0.0, 1.0);

                // Visible worker pressure keeps steady dense late-game responsive (~42% duty) while
                // throttling deeply (~16-20% duty) on genuine spikes, Ultrafast, or post-GC cooldown.
                double steadyLateGameTerm = headroomTerm * 0.45;
                double visiblePressure = Math.Clamp(Math.Max(steadyLateGameTerm, spikeTerm * 0.90) + speedTerm * 0.65 + gcTerm * 0.50, 0.0, 1.0);

                double visQuantum = 8.0 - 5.0 * visiblePressure;
                int visYield = (int)Math.Round(2.0 + 14.0 * visiblePressure);

                bool pauseOffscreen = hasVisibleWork || timeSpeed >= 3 || gcCooldownFrames > 0 || loadPressure >= 0.40 || emaFrameMs > 18.0;
                bool startOffscreenCold = !hasVisibleWork && timeSpeed <= 2 && gcCooldownFrames == 0 && loadPressure < 0.30 && emaFrameMs <= 16.5;
                double offQuantum = pauseOffscreen ? 0.0 : 2.5;
                int offYield = pauseOffscreen ? 25 : (int)Math.Round(18.0 + 22.0 * loadPressure);

                next = new ScheduleSnapshot(
                    inPlay: true, paused: false, timeSpeed: timeSpeed, hasVisibleWork: hasVisibleWork,
                    emaFrameMs: emaFrameMs, baselineFrameMs: baselineFrameMs, recentPeakMs: recentPeakMs, lastFrameMs: lastFrameMs,
                    lastFrameHadGc: lastFrameHadGc, gcCooldownFrames: gcCooldownFrames,
                    loadPressure: loadPressure, spikePressure: spikeTerm,
                    shouldStartOffscreenCold: startOffscreenCold, pauseOffscreenWorker: pauseOffscreen,
                    visibleQuantumMs: visQuantum, visibleYieldMs: visYield,
                    offscreenQuantumMs: offQuantum, offscreenYieldMs: offYield);

                if (wasBusyOffscreen && !pauseOffscreen) shouldWake = true;
            }

            snapshot = next;
            if (shouldWake) PulseWake();
        }

        public void NotifyVisiblePromotion() => PulseWake();

        public int WakeEpoch => Volatile.Read(ref wakeEpoch);

        void PulseWake() {
            lock (wakeLock) {
                Interlocked.Increment(ref wakeEpoch);
                Monitor.PulseAll(wakeLock);
            }
        }

        // Single unified per-frame main-thread install/pump budget (main-thread only, zero locks).
        // Prevents StrapPreparation + PumpAsyncOutfits from stacking on the same frame or double-incrementing skip streaks.
        public bool TryReserveMainThreadSlice(bool visiblePriority) =>
            TryReserveMainThreadSlice(visiblePriority, currentFrameId);

        public bool TryReserveMainThreadSlice(bool visiblePriority, int frameId) {
            if (frameId != currentFrameId) {
                currentFrameId = frameId;
                frameSliceConsumed = false;
                frameVisibleDeferralEvaluated = false;
                frameVisibleDeferred = false;
            }
            if (frameSliceConsumed) {
                Interlocked.Increment(ref mainBudgetSkippedSameFrame);
                return false;
            }
            var s = snapshot;
            if (!s.InPlay || s.Paused) {
                visibleSkipStreak = 0;
                frameSliceConsumed = true;
                return true;
            }
            if (visiblePriority) {
                if (!frameVisibleDeferralEvaluated) {
                    frameVisibleDeferralEvaluated = true;
                    // Defer only on GC or a genuine spike above the scene's steady baseline,
                    // capped at 1 consecutive frame with a 2-allowed-frame cooldown (3 ObserveFrame decrements)
                    // so chronic heavy/late-game spikes defer at most 1 out of 3 frames and never starve.
                    double heavyThreshold = Math.Max(22.0, s.BaselineFrameMs + 8.0);
                    bool frameHeavy = s.LastFrameHadGc || s.LastFrameMs > heavyThreshold;
                    if (frameHeavy && visibleSkipStreak < 1 && visibleSkipCooldown == 0) {
                        visibleSkipStreak++;
                        visibleSkipCooldown = 3;
                        frameVisibleDeferred = true;
                        Interlocked.Increment(ref mainDeferredVisible);
                    } else {
                        visibleSkipStreak = 0;
                        frameVisibleDeferred = false;
                    }
                }
                if (frameVisibleDeferred) return false;
                frameSliceConsumed = true;
                return true;
            }
            bool ok = !s.HasVisibleWork && s.LoadPressure < 0.25 && s.EmaFrameMs <= 16.5 && s.LastFrameMs <= 16.5 && !s.LastFrameHadGc && s.TimeSpeed <= 2;
            if (!ok) {
                Interlocked.Increment(ref mainDeferredOffscreen);
                return false;
            }
            frameSliceConsumed = true;
            return true;
        }

        public bool AllowMainThreadInstall(bool visiblePriority) => TryReserveMainThreadSlice(visiblePriority, currentFrameId);

        public bool ShouldStartOffscreenColdSolve() => snapshot.ShouldStartOffscreenCold;

        public void ComputeWorkerSchedule(bool visibleJob, out double quantumMs, out int yieldMs, out bool pauseOffscreen) {
            var s = snapshot;
            if (!s.InPlay || s.Paused) {
                quantumMs = double.PositiveInfinity;
                yieldMs = 0;
                pauseOffscreen = false;
                return;
            }
            if (visibleJob) {
                pauseOffscreen = false;
                quantumMs = s.VisibleQuantumMs;
                yieldMs = s.VisibleYieldMs;
            } else {
                pauseOffscreen = s.PauseOffscreenWorker;
                quantumMs = s.OffscreenQuantumMs;
                yieldMs = s.OffscreenYieldMs;
            }
        }

        public void WaitCooperative(int ms, int observedEpoch, CancellationToken token) {
            if (ms <= 0) return;
            token.ThrowIfCancellationRequested();
            using var reg = token.CanBeCanceled ? token.Register(PulseWake) : default;
            lock (wakeLock) {
                if (Volatile.Read(ref wakeEpoch) != observedEpoch) return;
                token.ThrowIfCancellationRequested();
                Monitor.Wait(wakeLock, ms);
            }
            token.ThrowIfCancellationRequested();
        }

        // Compensate when an un-checkpointed solver burst exceeds quantumMs so actual duty cycle
        // matches the target curve instead of drifting to ~70-80% under Ultrafast load.
        // Bounded at 36ms max and still wakes in <10ms on promotion, pause, or cancellation.
        public static int ComputeEffectiveYieldMs(double elapsedMs, double quantumMs, int baseYieldMs, out bool overshot) {
            overshot = false;
            if (baseYieldMs <= 0 || !double.IsFinite(quantumMs) || quantumMs <= 0.0) return baseYieldMs;
            double ratio = elapsedMs / Math.Max(1.0, quantumMs);
            if (ratio <= 1.25) return baseYieldMs;
            overshot = true;
            double clampedRatio = Math.Clamp(ratio, 1.0, 3.5);
            return Math.Clamp((int)Math.Round(baseYieldMs * clampedRatio), baseYieldMs, 36);
        }

        public void RecordYield(int ms, bool isOffscreenPause, bool overshot = false) {
            if (isOffscreenPause) Interlocked.Increment(ref offscreenPauseSlices);
            else Interlocked.Increment(ref workerYields);
            if (overshot) Interlocked.Increment(ref workerOvershootYields);
            Interlocked.Add(ref workerYieldMs, ms);
        }
    }

    internal static readonly PacerCore Core = new();

    [ThreadStatic] static Func<bool> currentJobVisible;
    [ThreadStatic] static CancellationToken currentWorkerToken;
    [ThreadStatic] static long workerSliceStartTick;
    static int lastObservedFrame = -1;
    static int lastGc0, lastGc1, lastGc2;

    internal readonly struct WorkerScope : IDisposable {
        readonly Func<bool> previous;
        readonly CancellationToken previousToken;
        readonly long previousStart;
        internal WorkerScope(Func<bool> visibleCheck, CancellationToken token) {
            previous = currentJobVisible;
            previousToken = currentWorkerToken;
            previousStart = workerSliceStartTick;
            currentJobVisible = visibleCheck;
            currentWorkerToken = token;
            workerSliceStartTick = Stopwatch.GetTimestamp();
        }
        public void Dispose() {
            currentJobVisible = previous;
            currentWorkerToken = previousToken;
            workerSliceStartTick = previousStart;
        }
    }

    internal static WorkerScope EnterWorkerScope(Func<bool> visibleCheck, CancellationToken token = default) => new(visibleCheck, token);

    internal static void ObserveFrame(bool hasVisibleWork) {
        int frame = UnityEngine.Time.frameCount;
        if (frame == lastObservedFrame) return;
        lastObservedFrame = frame;

        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        bool anyGc = g0 != lastGc0 || g1 != lastGc1 || g2 != lastGc2;
        lastGc0 = g0; lastGc1 = g1; lastGc2 = g2;

        bool playing = Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null;
        var tm = playing ? Find.TickManager : null;
        bool isPaused = !playing || tm == null || tm.Paused;
        int speed = tm == null ? 0 : (int)tm.CurTimeSpeed;
        double frameMs = UnityEngine.Time.unscaledDeltaTime * 1000.0;
        Core.ObserveFrame(playing, isPaused, speed, frameMs, hasVisibleWork, anyGc, frame);
    }

    internal static void NotifyVisiblePromotion() => Core.NotifyVisiblePromotion();
    internal static bool AllowMainThreadInstall(bool visiblePriority) => Core.TryReserveMainThreadSlice(visiblePriority, UnityEngine.Time.frameCount);
    internal static bool TryReserveMainThreadSlice(bool visiblePriority) => Core.TryReserveMainThreadSlice(visiblePriority, UnityEngine.Time.frameCount);
    internal static bool ShouldStartOffscreenColdSolve() => Core.ShouldStartOffscreenColdSolve();
    internal static void RecordOffscreenColdDeferral() => Core.RecordOffscreenColdDeferral();

    // Fast-path lock-free check on main thread or menu warm (currentJobVisible == null) and within active worker quantum.
    internal static void PaceWorker(CancellationToken token = default) {
        var visFn = currentJobVisible;
        if (visFn == null) return;
        var effectiveToken = token.CanBeCanceled ? token : currentWorkerToken;
        effectiveToken.ThrowIfCancellationRequested();

        while (true) {
            bool visible = visFn();
            Core.ComputeWorkerSchedule(visible, out double quantumMs, out int yieldMs, out bool pauseOffscreen);
            if (pauseOffscreen) {
                int epoch = Core.WakeEpoch;
                // Re-read visibility after capturing epoch so a concurrent promotion cannot be missed.
                if (visFn()) continue;
                Core.RecordYield(yieldMs, isOffscreenPause: true);
                Core.WaitCooperative(yieldMs, epoch, effectiveToken);
                workerSliceStartTick = Stopwatch.GetTimestamp();
                continue;
            }
            if (yieldMs <= 0 || double.IsPositiveInfinity(quantumMs)) return;
            long now = Stopwatch.GetTimestamp();
            if (workerSliceStartTick == 0) {
                workerSliceStartTick = now;
                return;
            }
            double elapsedMs = (now - workerSliceStartTick) * 1000.0 / Stopwatch.Frequency;
            if (elapsedMs < quantumMs) return;
            int effectiveYieldMs = PacerCore.ComputeEffectiveYieldMs(elapsedMs, quantumMs, yieldMs, out bool overshot);
            int yieldEpoch = Core.WakeEpoch;
            Core.RecordYield(effectiveYieldMs, isOffscreenPause: false, overshot: overshot);
            Core.WaitCooperative(effectiveYieldMs, yieldEpoch, effectiveToken);
            workerSliceStartTick = Stopwatch.GetTimestamp();
            return;
        }
    }

    internal static object Snapshot() => new {
        loadPressure = Math.Round(Core.LoadPressure, 3),
        emaFrameMs = Math.Round(Core.EmaFrameMs, 2),
        baselineFrameMs = Math.Round(Core.BaselineFrameMs, 2),
        recentPeakMs = Math.Round(Core.RecentPeakMs, 2),
        workerYields = Core.WorkerYields,
        workerYieldMs = Core.WorkerYieldMs,
        workerOvershootYields = Core.WorkerOvershootYields,
        offscreenPauseSlices = Core.OffscreenPauseSlices,
        mainDeferredVisible = Core.MainDeferredVisible,
        mainDeferredOffscreen = Core.MainDeferredOffscreen,
        mainBudgetSkippedSameFrame = Core.MainBudgetSkippedSameFrame,
        offscreenColdDeferrals = Core.OffscreenColdDeferrals
    };
}
