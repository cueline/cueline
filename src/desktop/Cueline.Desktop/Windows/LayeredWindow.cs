using System.Runtime.InteropServices;

namespace Cueline.Desktop;

/// <summary>
/// A partly transparent window over the screen that Cueline paints pixel by pixel — the light, the
/// click ring and the redaction covers. Layered so it can be partly transparent, never activated,
/// transparent to the mouse and above everything: ffmpeg records the screen, so it records the window.
/// <para>
/// A window belongs to the thread that made it: create, paint, pump and dispose it on one thread, the
/// one running its frame loop (<see cref="FrameMs"/> between frames).
/// </para>
/// </summary>
internal sealed class LayeredWindow : IDisposable
{
    /// <summary>How long a frame loop waits between frames: about sixty a second.</summary>
    public const int FrameMs = 16;

    // Kept in a static field: a delegate the garbage collector frees while Windows still calls it is a
    // crash with no stack.
    private static readonly Native.WindowProcedure Procedure = (window, message, wParam, lParam)
        => Native.DefWindowProc(window, message, wParam, lParam);

    private static readonly HashSet<string> Registered = new(StringComparer.Ordinal);

    private readonly IntPtr _screen;
    private readonly IntPtr _memory;
    private readonly IntPtr _bitmap;
    private readonly IntPtr _previous;
    private readonly IntPtr _bits;
    private readonly int _width;
    private readonly int _height;

    private bool _shown;

    private LayeredWindow(IntPtr window, int width, int height)
    {
        Handle = window;
        _width = width;
        _height = height;
        Pixels = new int[width * height];

        _screen = Native.GetDC(IntPtr.Zero);
        _memory = Native.CreateCompatibleDC(_screen);

        var header = new Native.BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<Native.BitmapInfoHeader>(),
            Width = width,
            Height = -height, // top-down rows, as every picture painted here is drawn
            Planes = 1,
            BitCount = 32,
        };

        _bitmap = Native.CreateDIBSection(_memory, ref header, 0, out _bits, IntPtr.Zero, 0);
        _previous = Native.SelectObject(_memory, _bitmap);
    }

    /// <summary>The window's handle.</summary>
    public IntPtr Handle { get; }

    /// <summary>The picture to paint, in premultiplied ARGB, row by row from the top. Painted by <see cref="Commit"/>.</summary>
    public int[] Pixels { get; }

    /// <summary>
    /// Makes a window of this size at this place on the screen, in physical pixels, not shown yet — or
    /// <c>null</c> when Windows would not make one.
    /// </summary>
    /// <param name="className">The window class, one per kind of window; registered on first use.</param>
    /// <param name="left">Where the window's left edge is on the screen.</param>
    /// <param name="top">Where the window's top edge is on the screen.</param>
    /// <param name="width">How wide the window is.</param>
    /// <param name="height">How tall the window is.</param>
    public static LayeredWindow? Create(string className, int left, int top, int width, int height)
    {
        var instance = Native.GetModuleHandle(null);

        Register(instance, className);

        var window = Native.CreateWindowEx(
            Native.WsExLayered | Native.WsExTopmost | Native.WsExToolWindow | Native.WsExNoActivate | Native.WsExTransparent,
            className,
            null,
            Native.WsPopup,
            left,
            top,
            width,
            height,
            IntPtr.Zero,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);

        return window == IntPtr.Zero ? null : new LayeredWindow(window, width, height);
    }

    /// <summary>Hands <see cref="Pixels"/> to the window's picture; seen at the next <see cref="Present"/>.</summary>
    public void Commit() => Marshal.Copy(Pixels, 0, _bits, Pixels.Length);

    /// <summary>
    /// Shows the committed picture at this place on the screen, at this opacity, and the window itself
    /// the first time.
    /// </summary>
    /// <param name="left">Where the window's left edge goes on the screen.</param>
    /// <param name="top">Where the window's top edge goes on the screen.</param>
    /// <param name="alpha">How opaque the whole picture is, from 0 to 255.</param>
    /// <returns>Whether this was the first time the window was shown.</returns>
    public bool Present(int left, int top, byte alpha)
    {
        var position = new Native.Point { X = left, Y = top };
        var extent = new Native.Size { Width = _width, Height = _height };
        var origin = new Native.Point();
        var blend = new Native.BlendFunction
        {
            Operation = Native.AlphaSourceOver,
            SourceConstantAlpha = alpha,
            AlphaFormat = Native.AlphaFromSource,
        };

        Native.UpdateLayeredWindow(Handle, _screen, ref position, ref extent, _memory, ref origin, 0, ref blend, Native.UpdateAlpha);

        if (_shown)
            return false;

        Native.ShowWindow(Handle, Native.ShowNoActivate);
        _shown = true;

        return true;
    }

    /// <summary>Handles whatever Windows sent this thread's windows since the last frame.</summary>
    public static void PumpMessages()
    {
        while (Native.PeekMessage(out var message, IntPtr.Zero, 0, 0, Native.PeekRemove))
        {
            Native.TranslateMessage(ref message);
            Native.DispatchMessage(ref message);
        }
    }

    /// <summary>Destroys the window and lets go of its picture.</summary>
    public void Dispose()
    {
        Native.DestroyWindow(Handle);
        Native.SelectObject(_memory, _previous);
        Native.DeleteObject(_bitmap);
        Native.DeleteDC(_memory);

        // Nothing is left to do when a release fails on the way out.
        _ = Native.ReleaseDC(IntPtr.Zero, _screen);
    }

    private static void Register(IntPtr instance, string className)
    {
        lock (Registered)
        {
            if (Registered.Contains(className))
                return;

            var windowClass = new Native.WindowClass
            {
                Size = (uint)Marshal.SizeOf<Native.WindowClass>(),
                Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
                Instance = instance,
                ClassName = className,
            };

            Native.RegisterClassEx(ref windowClass);
            Registered.Add(className);
        }
    }
}
