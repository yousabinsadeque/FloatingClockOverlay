using System.Windows.Threading;

namespace FloatingClockOverlay;

public enum TimerRunState { Idle, Running, Paused, Finished }
public enum StopwatchRunState { Idle, Running, Paused }

// Timer and stopwatch state, shared by every clock window. Uses clock arithmetic
// rather than counting ticks, so it stays accurate. Port of TimeController.swift.
public sealed class TimeController
{
    public static TimeController Shared { get; } = new();

    public TimerRunState TimerState { get; private set; } = TimerRunState.Idle;
    public TimeSpan TimerRemaining { get; private set; }
    public StopwatchRunState StopwatchState { get; private set; } = StopwatchRunState.Idle;
    public TimeSpan StopwatchElapsed { get; private set; }
    public List<TimeSpan> Laps { get; } = new();

    /// <summary>Raised every tick while something runs, and after every control action.</summary>
    public event Action? Changed;
    public event Action? TimerFinished;

    private Settings? _settings;
    private DateTime? _timerEnd;
    private TimeSpan _timerPausedRemaining;
    private DateTime? _stopwatchStart;
    private readonly DispatcherTimer _tick;

    private TimeController()
    {
        _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
    }

    public void Attach(Settings settings)
    {
        _settings = settings;
        _timerPausedRemaining = TimerRemaining = SettingsDuration;
    }

    private TimeSpan SettingsDuration => _settings == null
        ? TimeSpan.Zero
        : new TimeSpan(_settings.TimerHours, _settings.TimerMinutes, _settings.TimerSeconds);

    private void Tick()
    {
        bool changed = false;
        if (TimerState == TimerRunState.Running && _timerEnd is DateTime end)
        {
            var rem = end - DateTime.UtcNow;
            if (rem <= TimeSpan.Zero)
            {
                TimerRemaining = _timerPausedRemaining = TimeSpan.Zero;
                _timerEnd = null;
                TimerState = TimerRunState.Finished;
                TimerFinished?.Invoke();
            }
            else TimerRemaining = rem;
            changed = true;
        }
        if (StopwatchState == StopwatchRunState.Running && _stopwatchStart is DateTime start)
        {
            StopwatchElapsed = DateTime.UtcNow - start;
            changed = true;
        }
        if (changed) Changed?.Invoke();
    }

    // ── Timer ─────────────────────────────────────────────────

    public void TimerStart()
    {
        if (TimerState is not (TimerRunState.Idle or TimerRunState.Paused)) return;
        if (_timerPausedRemaining <= TimeSpan.Zero) return;
        _timerEnd = DateTime.UtcNow + _timerPausedRemaining;
        TimerState = TimerRunState.Running;
        Changed?.Invoke();
    }

    public void TimerPause()
    {
        if (TimerState != TimerRunState.Running || _timerEnd is not DateTime end) return;
        _timerPausedRemaining = end - DateTime.UtcNow;
        if (_timerPausedRemaining < TimeSpan.Zero) _timerPausedRemaining = TimeSpan.Zero;
        _timerEnd = null;
        TimerState = TimerRunState.Paused;
        Changed?.Invoke();
    }

    public void TimerStartPause()
    {
        if (TimerState == TimerRunState.Running) TimerPause();
        else if (TimerState == TimerRunState.Finished) { TimerReset(); TimerStart(); }
        else TimerStart();
    }

    public void TimerReset()
    {
        _timerEnd = null;
        _timerPausedRemaining = TimerRemaining = SettingsDuration;
        TimerState = TimerRunState.Idle;
        Changed?.Invoke();
    }

    /// <summary>Call after the hours/minutes/seconds change; only applies while idle or finished.</summary>
    public void UpdateTimerDuration()
    {
        if (TimerState is not (TimerRunState.Idle or TimerRunState.Finished)) return;
        _timerPausedRemaining = TimerRemaining = SettingsDuration;
        TimerState = TimerRunState.Idle;
        Changed?.Invoke();
    }

    // ── Stopwatch ─────────────────────────────────────────────

    public void StopwatchStart()
    {
        if (StopwatchState == StopwatchRunState.Running) return;
        _stopwatchStart = DateTime.UtcNow - StopwatchElapsed;
        StopwatchState = StopwatchRunState.Running;
        Changed?.Invoke();
    }

    public void StopwatchPause()
    {
        if (StopwatchState != StopwatchRunState.Running || _stopwatchStart is not DateTime start) return;
        StopwatchElapsed = DateTime.UtcNow - start;
        _stopwatchStart = null;
        StopwatchState = StopwatchRunState.Paused;
        Changed?.Invoke();
    }

    public void StopwatchStartPause()
    {
        if (StopwatchState == StopwatchRunState.Running) StopwatchPause(); else StopwatchStart();
    }

    public void StopwatchReset()
    {
        _stopwatchStart = null;
        StopwatchElapsed = TimeSpan.Zero;
        Laps.Clear();
        StopwatchState = StopwatchRunState.Idle;
        Changed?.Invoke();
    }

    public void StopwatchLap()
    {
        if (StopwatchState != StopwatchRunState.Running) return;
        Laps.Add(StopwatchElapsed);
        Changed?.Invoke();
    }

    public static string Hms(TimeSpan t)
    {
        long s = Math.Max(0, (long)t.TotalSeconds);
        return $"{s / 3600:00}:{s % 3600 / 60:00}:{s % 60:00}";
    }

    public static string MmSs(TimeSpan t)
    {
        long s = Math.Max(0, (long)t.TotalSeconds);
        return s < 3600 ? $"{s / 60:00}:{s % 60:00}" : Hms(t);
    }
}
