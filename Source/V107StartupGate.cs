using System;

namespace SettingsPresentation;

[Flags]
public enum V107StartupSignal
{
    None = 0,
    HostInitialized = 1,
    RequiredAssets = 2,
    SettingsBound = 4,
    PreviewPresented = 8,
    TargetFrame = 16,
    PreviewUnavailable = 32
}

public enum V107StartupOutcome { Loading, Ready, ReadyWithoutPreview, Failed, Closed }

public sealed class V107StartupGate
{
    readonly long ticket;
    readonly bool needsPreview;
    V107StartupSignal observed;
    int firstPaintFrame = -1;
    bool started;

    public V107StartupGate(long ticket, bool needsPreview)
    {
        this.ticket = ticket;
        this.needsPreview = needsPreview;
    }

    public int Total => needsPreview ? 5 : 4;
    public V107StartupOutcome Outcome { get; private set; }

    public void Paint(long sourceTicket, int frame)
    {
        if (sourceTicket == ticket && frame >= 0 && firstPaintFrame < 0 && Outcome == V107StartupOutcome.Loading)
            firstPaintFrame = frame;
    }

    public bool Begin(long sourceTicket, int frame)
    {
        if (sourceTicket != ticket || Outcome != V107StartupOutcome.Loading || started ||
            firstPaintFrame < 0 || frame <= firstPaintFrame)
            return false;
        started = true;
        return true;
    }

    public bool Record(long sourceTicket, V107StartupSignal completed)
    {
        const V107StartupSignal allowed = V107StartupSignal.HostInitialized | V107StartupSignal.RequiredAssets |
            V107StartupSignal.SettingsBound | V107StartupSignal.PreviewPresented | V107StartupSignal.TargetFrame |
            V107StartupSignal.PreviewUnavailable;
        if (sourceTicket != ticket || !started || Outcome != V107StartupOutcome.Loading ||
            completed == V107StartupSignal.None || (completed & ~allowed) != 0)
            return false;
        if (needsPreview)
        {
            // Preview states are mutually exclusive. Retained fallback can never attest a current photo.
            var preview = (observed | completed) & (V107StartupSignal.PreviewPresented | V107StartupSignal.PreviewUnavailable);
            if (preview == (V107StartupSignal.PreviewPresented | V107StartupSignal.PreviewUnavailable))
                return false;
        }
        observed |= completed;
        if (Completed == Total)
            Outcome = V107StartupOutcome.Ready;
        else if (needsPreview && Has(V107StartupSignal.PreviewUnavailable) && Has(V107StartupSignal.TargetFrame) &&
            Completed == 3)
            Outcome = V107StartupOutcome.ReadyWithoutPreview;
        return true;
    }

    public int Completed
    {
        get
        {
            if (!Has(V107StartupSignal.HostInitialized)) return 0;
            if (!Has(V107StartupSignal.RequiredAssets)) return 1;
            if (!Has(V107StartupSignal.SettingsBound)) return 2;
            if (needsPreview && !Has(V107StartupSignal.PreviewPresented)) return 3;
            return Total - (Has(V107StartupSignal.TargetFrame) ? 0 : 1);
        }
    }

    public void Fail(long sourceTicket)
    {
        if (sourceTicket == ticket && Outcome == V107StartupOutcome.Loading)
            Outcome = V107StartupOutcome.Failed;
    }

    public void Close() => Outcome = V107StartupOutcome.Closed;
    bool Has(V107StartupSignal flag) => (observed & flag) != 0;
}
