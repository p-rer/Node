using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Node.Localize;

namespace Node.Nodes.Shader;

/// <summary>
/// Displays shader compilation progress in a native Win32 window.
/// The host WPF dispatcher may be blocked by the synchronous video-effect contract, and
/// WPF theme-style lookup is not safe across the host's and this window's dispatchers.
/// </summary>
internal sealed class ShaderCompilationProgress : IDisposable
{
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(120);
    private const string WindowClassName = "NodeShaderCompilationProgressWindow";
    private const uint WindowExTopmost = 0x00000008;
    private const uint WindowCaption = 0x00C00000;
    private const uint WindowSystemMenu = 0x00080000;
    private const uint WindowChild = 0x40000000;
    private const uint WindowVisible = 0x10000000;
    private const uint StaticLeft = 0x00000000;
    private const uint ProgressMarquee = 0x00000008;
    private const uint MessageClose = 0x0010;
    private const uint MessageDestroy = 0x0002;
    private const uint ProgressSetMarquee = 0x040A;
    private const int CommonControlsProgress = 0x00000020;
    private const int ErrorClassAlreadyExists = 1410;
    private const int SystemMetricScreenWidth = 0;
    private const int SystemMetricScreenHeight = 1;
    private const int WindowWidth = 480;
    private const int WindowHeight = 142;

    private static readonly object ClassRegistrationGate = new();
    private static bool _windowClassRegistered;
    private static readonly WindowProcedureDelegate WindowProcedure = HandleWindowMessage;

    private readonly object _gate = new();
    private readonly Thread _thread;
    private string _stage = TextUi.ShaderCompilationPreparing;
    private IntPtr _windowHandle;
    private IntPtr _statusHandle;
    private bool _disposed;

    private ShaderCompilationProgress()
    {
        _thread = new Thread(ShowWindowThread)
        {
            IsBackground = true,
            Name = "Node shader compilation progress"
        };

        try
        {
            _thread.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine("[ShaderCompilationProgress] Could not start the progress UI thread: " + ex);
        }
    }

    internal static ShaderCompilationProgress Begin() => new();

    internal void Report(string stage)
    {
        var message = stage switch
        {
            "reading shader inputs" => TextUi.ShaderCompilationPreparing,
            "compiling HLSL shader" => TextUi.ShaderCompilationCompiling,
            "creating Direct2D shader effect" => TextUi.ShaderCompilationCreatingEffect,
            "checking CPU fallback budget" or "rasterizing CPU shader fallback" or
                "uploading CPU shader bitmap" => TextUi.ShaderCompilationCpuFallback,
            "rasterizing GPU shader output" => TextUi.ShaderCompilationRasterizingGpu,
            "validating shader output graph" => TextUi.ShaderCompilationFinishing,
            _ => TextUi.ShaderCompilationFinishing
        };

        IntPtr status;
        lock (_gate)
        {
            if (_disposed)
                return;

            _stage = message;
            status = _statusHandle;
        }

        // SetWindowText safely marshals WM_SETTEXT to the control's owning UI thread.
        // The native message loop is independent of the blocked YMM/WPF dispatcher.
        if (status != IntPtr.Zero)
            SetWindowText(status, message);
    }

    private void ShowWindowThread()
    {
        IntPtr window = IntPtr.Zero;
        try
        {
            // Keep the delay on this dedicated thread; never require a ThreadPool
            // continuation before the progress window becomes visible.
            Thread.Sleep(DisplayDelay);

            string stage;
            lock (_gate)
            {
                if (_disposed)
                    return;
                stage = _stage;
            }

            EnsureWindowClassRegistered();
            InitializeProgressControl();

            var instance = GetModuleHandle(null);
            var x = Math.Max(0, (GetSystemMetrics(SystemMetricScreenWidth) - WindowWidth) / 2);
            var y = Math.Max(0, (GetSystemMetrics(SystemMetricScreenHeight) - WindowHeight) / 2);
            window = CreateWindowEx(
                WindowExTopmost,
                WindowClassName,
                TextUi.ShaderCompilationProgressTitle,
                WindowCaption | WindowSystemMenu,
                x,
                y,
                WindowWidth,
                WindowHeight,
                IntPtr.Zero,
                IntPtr.Zero,
                instance,
                IntPtr.Zero);
            if (window == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the shader progress window.");

            var status = CreateWindowEx(
                0,
                "STATIC",
                stage,
                WindowChild | WindowVisible | StaticLeft,
                20,
                22,
                WindowWidth - 58,
                28,
                window,
                IntPtr.Zero,
                instance,
                IntPtr.Zero);
            if (status == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the shader progress status control.");

            var progress = CreateWindowEx(
                0,
                "msctls_progress32",
                "",
                WindowChild | WindowVisible | ProgressMarquee,
                20,
                68,
                WindowWidth - 58,
                16,
                window,
                IntPtr.Zero,
                instance,
                IntPtr.Zero);
            if (progress != IntPtr.Zero)
                SendMessage(progress, ProgressSetMarquee, new IntPtr(1), new IntPtr(35));

            lock (_gate)
            {
                if (_disposed)
                {
                    DestroyWindow(window);
                    window = IntPtr.Zero;
                    return;
                }

                _windowHandle = window;
                _statusHandle = status;
            }

            ShowWindow(window, 1);
            UpdateWindow(window);
            Debug.WriteLine("[ShaderCompilationProgress] Native progress window shown.");

            while (true)
            {
                var result = GetMessage(out var message, IntPtr.Zero, 0, 0);
                if (result == 0)
                    break;
                if (result < 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "The shader progress message loop failed.");

                TranslateMessage(ref message);
                DispatchMessage(ref message);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine("[ShaderCompilationProgress] Could not display the native progress window: " + ex);
        }
        finally
        {
            if (window != IntPtr.Zero && IsWindow(window))
                DestroyWindow(window);

            lock (_gate)
            {
                if (_windowHandle == window)
                {
                    _windowHandle = IntPtr.Zero;
                    _statusHandle = IntPtr.Zero;
                }
            }
        }
    }

    private static void EnsureWindowClassRegistered()
    {
        lock (ClassRegistrationGate)
        {
            if (_windowClassRegistered)
                return;

            var instance = GetModuleHandle(null);
            var windowClass = new WindowClass
            {
                Size = (uint)Marshal.SizeOf<WindowClass>(),
                WindowProcedure = Marshal.GetFunctionPointerForDelegate(WindowProcedure),
                Instance = instance,
                Cursor = LoadCursor(IntPtr.Zero, new IntPtr(32512)),
                BackgroundBrush = new IntPtr(6),
                ClassName = WindowClassName
            };

            if (RegisterClassEx(ref windowClass) == 0)
            {
                var error = Marshal.GetLastWin32Error();
                if (error != ErrorClassAlreadyExists)
                    throw new Win32Exception(error, "Could not register the shader progress window class.");
            }

            _windowClassRegistered = true;
        }
    }

    private static void InitializeProgressControl()
    {
        var controls = new InitCommonControls
        {
            Size = Marshal.SizeOf<InitCommonControls>(),
            Classes = CommonControlsProgress
        };
        if (!InitCommonControlsEx(ref controls))
            Debug.WriteLine("[ShaderCompilationProgress] The native marquee control is unavailable; showing status text only.");
    }

    private static IntPtr HandleWindowMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == MessageClose)
        {
            DestroyWindow(window);
            return IntPtr.Zero;
        }

        if (message == MessageDestroy)
        {
            PostQuitMessage(0);
            return IntPtr.Zero;
        }

        return DefWindowProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        IntPtr window;
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            window = _windowHandle;
        }

        if (window != IntPtr.Zero)
            PostMessage(window, MessageClose, IntPtr.Zero, IntPtr.Zero);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WindowProcedureDelegate(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size;
        public uint Style;
        public IntPtr WindowProcedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr BackgroundBrush;
        public IntPtr MenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ClassName;
        public IntPtr SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InitCommonControls
    {
        public int Size;
        public int Classes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr Window;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Position;
        public uint Private;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint extendedStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr parameter);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int exitCode);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetWindowText(IntPtr window, string text);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateWindow(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetMessage(out NativeMessage message, IntPtr window, uint minimum, uint maximum);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref NativeMessage message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref NativeMessage message);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr instance, IntPtr cursorName);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool InitCommonControlsEx(ref InitCommonControls controls);
}
