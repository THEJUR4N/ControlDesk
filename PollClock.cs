using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// One-shot timer scoped to this worker. No global timer tweak, spin, or helper process.
internal sealed class PollClock : IDisposable
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, IntPtr callback, IntPtr argument, bool resume);
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CancelWaitableTimer(SafeWaitHandle timer);

    private sealed class TimerHandle : WaitHandle
    {
        public TimerHandle(SafeWaitHandle handle) { SafeWaitHandle = handle; }
    }
    private TimerHandle timer;
    private WaitHandle[] handles;
    private ManualResetEvent stop;

    public PollClock(ManualResetEvent stopEvent)
    {
        stop = stopEvent;
        SafeWaitHandle handle = null;
        try
        {
            // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION; TIMER_MODIFY_STATE | SYNCHRONIZE.
            handle = CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x100002);
            if (handle == null || handle.IsInvalid) return;
            timer = new TimerHandle(handle);
            handle = null; // ownership transferred to timer
            handles = new WaitHandle[] {stop, timer};
        }
        catch (EntryPointNotFoundException) { }
        finally { if (handle != null) handle.Dispose(); }
    }

    public bool PreciseAvailable { get { return timer != null; } }
    public string Mode(bool precise) { return precise && PreciseAvailable ? "preciso" : "estándar"; }

    // Align healthy calls to their start times. Never race to catch up if a call ate the interval.
    internal static double Due(double start, double now, int interval, bool stalled)
    {
        return stalled || start + interval < now + 4 ? now + interval : start + interval;
    }

    public void Wait(double delay, bool precise)
    {
        delay = Math.Max(1, delay);
        if (precise && timer != null)
        {
            long ticks = -(long)Math.Ceiling(delay * 10000.0);
            if (SetWaitableTimer(timer.SafeWaitHandle, ref ticks, 0, IntPtr.Zero, IntPtr.Zero, false))
            {
                WaitHandle.WaitAny(handles);
                return;
            }
            DisposeTimer();
        }
        stop.WaitOne((int)Math.Ceiling(delay));
    }

    private void DisposeTimer()
    {
        if (timer == null) return;
        CancelWaitableTimer(timer.SafeWaitHandle);
        timer.Dispose();
        timer = null;
        handles = null;
    }
    public void Dispose() { DisposeTimer(); }
}

internal sealed class PollStats
{
    private readonly double[] interval = new double[256], jitter = new double[256], api = new double[256];
    private int count;
    public void Push(double dt, double late, double call)
    {
        if (count >= interval.Length) return;
        interval[count] = dt; jitter[count] = Math.Max(0, late); api[count++] = call;
    }
    private double Percentile(double[] values, double p)
    {
        Array.Sort(values, 0, count);
        return values[(int)Math.Ceiling(p * count) - 1];
    }
    private static string Ms(double n) { return n.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms"; }
    public string ReadReset()
    {
        string s = count == 0 ? "; sin muestras conectadas" :
            "; lecturas=" + count + "; intervalo mediano=" + Ms(Percentile(interval,.50)) +
            "; atraso del reloj p95=" + Ms(Percentile(jitter,.95)) + "; API p95=" + Ms(Percentile(api,.95));
        count = 0;
        return s;
    }
}
