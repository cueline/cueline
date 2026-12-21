using System.Runtime.InteropServices;

// Every DLL this assembly imports is a Windows one in System32: load it from there only, never from
// the application's folder or the current one, where a planted copy would be found first.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Cueline.Desktop;

/// <summary>
/// The handful of Win32 calls UI Automation does not cover: moving the real pointer, pressing real
/// keys, placing a window, and a plain coloured window for the clapperboard.
/// </summary>
internal static class Native
{
    public const uint InputMouse = 0;
    public const uint InputKeyboard = 1;
    public const uint MouseLeftDown = 0x0002;
    public const uint MouseLeftUp = 0x0004;
    public const uint KeyUnicode = 0x0004;
    public const uint KeyUp = 0x0002;

    public const uint WsPopup = 0x80000000;
    public const uint WsVisible = 0x10000000;
    public const uint WsExTopmost = 0x00000008;

    /// <summary>SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE: only the place in the order changes.</summary>
    public const uint OrderOnly = 0x0002 | 0x0001 | 0x0010;
    public const uint WsExToolWindow = 0x00000080;
    public const uint WsExNoActivate = 0x08000000;
    public const uint WsExTransparent = 0x00000020;
    public const uint WsExLayered = 0x00080000;
    public const int ShowNoActivate = 4;
    public const uint UpdateAlpha = 0x00000002;
    public const uint PeekRemove = 0x0001;
    public const byte AlphaSourceOver = 0x00;
    public const byte AlphaFromSource = 0x01;
    public const uint WmClose = 0x0010;
    public const uint WmDestroy = 0x0002;

    /// <summary>Per-monitor DPI awareness, version 2: coordinates are physical pixels everywhere.</summary>
    public static readonly IntPtr PerMonitorAwareV2 = new(-4);

    public delegate IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint attach, uint attachTo, bool doAttach);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr window);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool repaint);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern ushort RegisterClassEx(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateWindowEx(
        uint exStyle, string className, string? title, uint style,
        int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    public static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll")]
    public static extern void PostQuitMessage(int exitCode);

    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern int GetMessage(out Message message, IntPtr window, uint min, uint max);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref Message message);

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessage(ref Message message);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateSolidBrush(uint colourRef);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        IntPtr window, IntPtr screen, ref Point position, ref Size size, IntPtr source, ref Point sourcePosition,
        uint key, ref BlendFunction blend, uint flags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out Message message, IntPtr window, uint min, uint max, uint remove);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr window, IntPtr context);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr context);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr context);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateDIBSection(IntPtr context, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr context, IntPtr item);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr item);

    // ── Photographing the screen, for stills, insets and the failure picture ────────────────────

    /// <summary>SRCCOPY: the source copied as it is.</summary>
    public const uint SourceCopy = 0x00CC0020;

    /// <summary>
    /// CAPTUREBLT: layered windows included. Without it the covers, the light and the click ring —
    /// all layered windows — are left out of the picture, and a covered control is photographed bare.
    /// </summary>
    public const uint CaptureBlt = 0x40000000;

    [DllImport("gdi32.dll", SetLastError = true)]
    public static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);

    // ── Reading what is on the screen, for the frame guard ──────────────────────────────────────

    public const int GwlExStyle = -20;
    public const uint GwOwner = 4;
    public const int DwmExtendedFrameBounds = 9;
    public const int DwmCloaked = 14;
    public const uint LayeredAlpha = 0x00000002;
    public const uint EventSystemForeground = 0x0003;
    public const uint EventObjectShow = 0x8002;
    public const uint EventObjectReorder = 0x8004;
    public const uint WinEventOutOfContext = 0x0000;
    public const uint WinEventSkipOwnProcess = 0x0002;
    public const uint WmTimer = 0x0113;
    public const uint WmQuit = 0x0012;
    public const uint SnapshotProcesses = 0x00000002;

    public delegate bool EnumWindowsProcedure(IntPtr window, IntPtr parameter);

    public delegate void WinEventProcedure(
        IntPtr hook, uint eventType, IntPtr window, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProcedure procedure, IntPtr parameter);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr window, int index);

    /// <summary>A window's long value; a 32-bit user32 exports no GetWindowLongPtr, only GetWindowLong.</summary>
    public static IntPtr GetWindowLongPtr(IntPtr window, int index)
        => IntPtr.Size == 8 ? GetWindowLongPtr64(window, index) : new IntPtr(GetWindowLong32(window, index));

    public const uint GaRoot = 2;

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    public static extern bool GetLayeredWindowAttributes(IntPtr window, out uint key, out byte alpha, out uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr window, char[] name, int max);

    /// <summary>
    /// A window's title as Windows keeps it, without sending the window a message — so a program
    /// that has stopped answering cannot hold up whoever asks.
    /// </summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int InternalGetWindowText(IntPtr window, char[] text, int max);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint min, uint max, IntPtr module, WinEventProcedure procedure, uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    public static extern UIntPtr SetTimer(IntPtr window, UIntPtr id, uint ms, IntPtr procedure);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr window, UIntPtr id);

    [DllImport("user32.dll")]
    public static extern bool PostThreadMessage(uint thread, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint process);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ProcessEntry
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public IntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Size
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BlendFunction
    {
        public byte Operation;
        public byte Flags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WindowClass
    {
        public uint Size;
        public uint Style;
        public IntPtr Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        public string? MenuName;
        public string ClassName;
        public IntPtr SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message
    {
        public IntPtr Window;
        public uint Value;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Point;
    }

    /// <summary>Presses or releases the left button where the pointer already is.</summary>
    public static void Mouse(uint flags)
    {
        var input = new Input { Type = InputMouse, Data = new InputUnion { Mouse = new MouseInput { Flags = flags } } };

        Send([input], "a mouse button");
    }

    /// <summary>Types one character as the keyboard would, whatever the keyboard layout is.</summary>
    public static void Character(char character)
    {
        var down = new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { Scan = character, Flags = KeyUnicode } } };
        var up = new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { Scan = character, Flags = KeyUnicode | KeyUp } } };

        Send([down, up], "a key");
    }

    /// <summary>
    /// Sends input and throws when Windows did not take all of it: on a secure desktop (a UAC prompt,
    /// the lock screen) nothing reaches the application, and a story that played on would film a
    /// click or a word that never happened.
    /// <para>
    /// Input Windows takes may still be dropped on the way to a window of higher integrity (an
    /// application run as administrator), which Windows does not report; running the story at the
    /// same level as the application is the only remedy.
    /// </para>
    /// </summary>
    private static void Send(Input[] inputs, string what)
    {
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());

        if (sent != inputs.Length)
        {
            var error = Marshal.GetLastPInvokeError();

            throw new CuelineException(
                $"Windows did not accept {what} sent to the application (SendInput sent {sent} of {inputs.Length} events, error {error}). " +
                "The desktop may be locked or showing a UAC prompt.");
        }
    }

    /// <summary>
    /// Puts the window in front and says whether it got there. Windows keeps the foreground from a
    /// process that did not receive the last input, so a run started in the background (a script, a
    /// scheduled render) would leave whatever was in front over the recording. First the plain call; then
    /// the same with this thread's input attached to the thread in front, which needs no key; only last a
    /// lone Alt tap, which counts as input (an application may take it as a move to its menu bar).
    /// </summary>
    public static bool BringToFront(IntPtr window)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (attempt == 0)
            {
                SetForegroundWindow(window);
            }
            else if (attempt < 6)
            {
                var front = GetWindowThreadProcessId(GetForegroundWindow(), out _);
                var ours = GetCurrentThreadId();
                var attached = front != 0 && front != ours && AttachThreadInput(ours, front, true);

                try
                {
                    BringWindowToTop(window);
                    SetForegroundWindow(window);
                }
                finally
                {
                    if (attached)
                        AttachThreadInput(ours, front, false);
                }
            }
            else
            {
                var down = new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = AltKey } } };
                var up = new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = AltKey, Flags = KeyUp } } };
                // Best effort: the tap is only a way to earn the foreground, and whether it worked is
                // read from the foreground window just below.
                _ = SendInput(2, [down, up], Marshal.SizeOf<Input>());
                SetForegroundWindow(window);
            }

            Thread.Sleep(150);

            if (GetForegroundWindow() == window)
                return true;
        }

        return false;
    }

    /// <summary>VK_MENU, the Alt key.</summary>
    private const ushort AltKey = 0x12;
}
