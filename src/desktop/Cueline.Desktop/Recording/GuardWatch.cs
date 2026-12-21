namespace Cueline.Desktop;

/// <summary>
/// Runs a <see cref="FrameGuard"/> for as long as a take is recorded: on a timer, and at once
/// whenever Windows says a window was shown, brought to the front or moved in the z-order.
/// <para>
/// Both, because each misses something on its own. The events arrive the moment a window appears,
/// before a single frame of it is likely to be filmed, but not every way onto the screen raises
/// one that reaches another process reliably. The timer catches whatever the events did not, a
/// tenth of a second later at most.
/// </para>
/// <para>
/// Its own thread with its own message loop, because out-of-context event hooks and timers are
/// delivered through the message queue of the thread that set them, and a test thread has none.
/// </para>
/// </summary>
internal sealed class GuardWatch : IDisposable
{
    /// <summary>How often the screen is looked at between events.</summary>
    public const int IntervalMs = 100;

    private readonly FrameGuard _guard;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();

    // Kept in a field for as long as the hooks live: a delegate the garbage collector frees while
    // Windows still calls it is a crash with no stack.
    private readonly Native.WinEventProcedure _onEvent;

    private uint _threadId;

    private GuardWatch(FrameGuard guard)
    {
        _guard = guard;
        _onEvent = (_, _, window, idObject, _, _, _) =>
        {
            // Whole windows only: a caret or a list item being shown inside some program is no
            // reason to look at the screen again.
            if (idObject == 0 && window != IntPtr.Zero && Native.GetAncestor(window, Native.GaRoot) == window)
                Look();
        };

        _thread = new Thread(Run) { IsBackground = true, Name = "Cueline frame guard" };
        _thread.Start();

        if (!_started.Wait(TimeSpan.FromSeconds(5)))
        {
            Dispose();
            throw new CuelineException("The frame guard did not start within five seconds.");
        }
    }

    /// <summary>Starts watching, after one look straight away.</summary>
    public static GuardWatch Start(FrameGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);

        return new GuardWatch(guard);
    }

    /// <summary>Stops watching and waits for the thread to finish.</summary>
    public void Dispose()
    {
        if (_threadId != 0)
            Native.PostThreadMessage(_threadId, Native.WmQuit, IntPtr.Zero, IntPtr.Zero);

        _thread.Join(TimeSpan.FromSeconds(5));
        _started.Dispose();
    }

    private void Run()
    {
        _threadId = Native.GetCurrentThreadId();

        var hooks = new[]
        {
            Native.SetWinEventHook(Native.EventSystemForeground, Native.EventSystemForeground, IntPtr.Zero, _onEvent, 0, 0, Hooked),
            Native.SetWinEventHook(Native.EventObjectShow, Native.EventObjectShow, IntPtr.Zero, _onEvent, 0, 0, Hooked),
            Native.SetWinEventHook(Native.EventObjectReorder, Native.EventObjectReorder, IntPtr.Zero, _onEvent, 0, 0, Hooked),
        };

        var timer = Native.SetTimer(IntPtr.Zero, UIntPtr.Zero, IntervalMs, IntPtr.Zero);

        Look();
        _started.Set();

        try
        {
            while (Native.GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                if (message.Value == Native.WmTimer)
                    Look();
                else
                    Native.DispatchMessage(ref message);
            }
        }
        finally
        {
            Native.KillTimer(IntPtr.Zero, timer);

            foreach (var hook in hooks.Where(h => h != IntPtr.Zero))
                Native.UnhookWinEvent(hook);
        }
    }

    /// <summary>
    /// Out of context, so nothing is injected into other programs; and not for this process's own
    /// windows, which never count — the click ring alone would raise one every click.
    /// </summary>
    private const uint Hooked = Native.WinEventOutOfContext | Native.WinEventSkipOwnProcess;

    private void Look()
    {
        // Anything at all: this runs on a thread of its own and inside a callback from Windows,
        // where an exception would take the whole test run down with no word about why. A window
        // that vanished while it was read is the usual cause; the next look sees the screen as it is.
#pragma warning disable CA1031 // Do not catch general exception types
        try
        {
            _guard.Check();
        }
        catch (Exception)
        {
            // Deliberately swallowed, see above: the next look checks the screen again.
        }
#pragma warning restore CA1031
    }
}
