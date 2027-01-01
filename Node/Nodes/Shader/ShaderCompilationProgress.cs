using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Node.Localize;

namespace Node.Nodes.Shader;

/// <summary>
///     Displays the progress window on the host application's WPF Dispatcher so it inherits
///     the application's actual resources and styles. A native fallback is used only when the
///     synchronous video processor has blocked that Dispatcher.
/// </summary>
internal sealed class ShaderCompilationProgress : IDisposable
{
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
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan NativeFallbackDelay = TimeSpan.FromMilliseconds(900);

    private static readonly object ClassRegistrationGate = new();
    private static bool _windowClassRegistered;
    private static readonly WindowProcedureDelegate WindowProcedure = HandleWindowMessage;
    private readonly Dispatcher? _dispatcher;

    private readonly object _gate = new();
    private readonly Thread _thread;
    private DispatcherTimer? _displayTimer;
    private bool _disposed;
    private bool _fallbackDisplayed;
    private bool _fallbackStarting;
    private string _stage = TextUi.ShaderCompilationPreparing;
    private IntPtr _statusHandle;
    private IntPtr _windowHandle;
    private bool _wpfAttempting;
    private bool _wpfDisplayed;
    private TextBlock? _wpfStatus;
    private Window? _wpfWindow;

    private ShaderCompilationProgress()
    {
        _dispatcher = Application.Current?.Dispatcher;
        if (_dispatcher is not null &&
            !_dispatcher.HasShutdownStarted &&
            !_dispatcher.HasShutdownFinished)
            try
            {
                // Create the WPF window on the application's own Dispatcher.
                // This lets it use the exact same Application.Resources, implicit
                // styles, theme dictionaries, and theme-change notifications.
                _dispatcher.BeginInvoke(
                    new Action(ScheduleWpfWindow),
                    DispatcherPriority.Normal);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine("[ShaderCompilationProgress] Could not schedule the host WPF dialog: " + ex);
            }

        // The main Dispatcher can be synchronously blocked by the host's video
        // processor. Keep a native fallback for that case; it never touches WPF.
        _thread = new Thread(ShowWindowThread)
        {
            IsBackground = true,
            Name = "Node shader compilation fallback"
        };

        try
        {
            _thread.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine("[ShaderCompilationProgress] Could not start the native fallback thread: " + ex);
        }
    }

    public void Dispose()
    {
        IntPtr window;
        Window? wpfWindow;
        Dispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            window = _windowHandle;
            wpfWindow = _wpfWindow;
            dispatcher = _dispatcher;
            _wpfWindow = null;
            _wpfStatus = null;
        }

        if (window != IntPtr.Zero)
            PostMessage(window, MessageClose, IntPtr.Zero, IntPtr.Zero);

        if (dispatcher is not null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished)
            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    _displayTimer?.Stop();
                    _displayTimer = null;
                    try
                    {
                        wpfWindow?.Close();
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
                    {
                        // The window may have been closed by the user or its native handle
                        // may already be unavailable during application shutdown.
                        Debug.WriteLine("[ShaderCompilationProgress] Could not close the WPF dialog: " + ex);
                    }
                }), DispatcherPriority.Send);
            }
            catch (InvalidOperationException)
            {
                // The host application is shutting down.
            }
    }

    internal static ShaderCompilationProgress Begin()
    {
        return new ShaderCompilationProgress();
    }

    private void ScheduleWpfWindow()
    {
        if (_dispatcher is null || !_dispatcher.CheckAccess())
            return;

        try
        {
            lock (_gate)
            {
                if (_disposed || _wpfDisplayed || _fallbackStarting || _fallbackDisplayed)
                    return;
            }

            _displayTimer = new DispatcherTimer
            {
                Interval = DisplayDelay
            };
            _displayTimer.Tick += (_, _) =>
            {
                _displayTimer?.Stop();
                _displayTimer = null;
                ShowWpfWindow();
            };
            _displayTimer.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine("[ShaderCompilationProgress] Could not schedule the host WPF dialog: " + ex);
        }
    }

    private void ShowWpfWindow()
    {
        if (_dispatcher is null || !_dispatcher.CheckAccess())
            return;

        Window? window = null;
        string stage;
        try
        {
            lock (_gate)
            {
                if (_disposed || _wpfDisplayed || _fallbackStarting || _fallbackDisplayed)
                    return;
                _wpfAttempting = true;
                stage = _stage;
            }

            var application = Application.Current;
            var owner = application?.MainWindow;
            window = new Window
            {
                Title = TextUi.ShaderCompilationProgressTitle,
                Width = 440,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = true,
                Topmost = false,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };

            if (owner is { IsVisible: true, WindowState: not WindowState.Minimized } &&
                !ReferenceEquals(owner, window))
            {
                // The owner and dialog share the same Dispatcher, so sharing its
                // ResourceDictionary and Style instances is thread-safe and retains
                // window-scoped YMM styles in addition to Application.Resources.
                window.Resources.MergedDictionaries.Add(owner.Resources);
                if (owner.Style is { } ownerStyle &&
                    ownerStyle.TargetType.IsAssignableFrom(typeof(Window)))
                    window.Style = ownerStyle;

                window.Background = owner.Background;
                window.Foreground = owner.Foreground;
                window.FontFamily = owner.FontFamily;
                window.FontSize = owner.FontSize;
                window.FontWeight = owner.FontWeight;
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            var status = new TextBlock
            {
                Text = stage,
                Margin = new Thickness(0, 0, 0, 14),
                TextWrapping = TextWrapping.Wrap
            };
            var progress = new ProgressBar
            {
                IsIndeterminate = true,
                Height = 6,
                MinWidth = 300
            };
            var panel = new StackPanel { Margin = new Thickness(22) };
            panel.Children.Add(status);
            panel.Children.Add(progress);
            window.Content = panel;

            window.Closed += (_, _) =>
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_wpfWindow, window))
                    {
                        _wpfWindow = null;
                        _wpfStatus = null;
                    }
                }
            };

            var cancelled = false;
            lock (_gate)
            {
                cancelled = _disposed || _fallbackStarting || _fallbackDisplayed;
                if (!cancelled)
                {
                    _wpfWindow = window;
                    _wpfStatus = status;
                }
            }

            if (cancelled)
            {
                window.Close();
                return;
            }

            window.Show();

            lock (_gate)
            {
                _wpfDisplayed = true;
                _wpfAttempting = false;
            }

            Debug.WriteLine("[ShaderCompilationProgress] WPF progress window shown on the host Dispatcher.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine("[ShaderCompilationProgress] Could not display the host-styled WPF dialog: " + ex);
            if (window is { IsVisible: true })
                try
                {
                    window.Close();
                }
                catch (InvalidOperationException)
                {
                }

            lock (_gate)
            {
                _wpfWindow = null;
                _wpfStatus = null;
                _wpfAttempting = false;
            }
        }
    }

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
        Dispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
                return;

            _stage = message;
            status = _statusHandle;
            dispatcher = _dispatcher;
        }

        if (status != IntPtr.Zero)
            SetWindowText(status, message);

        // Every WPF object is accessed only through its owning application Dispatcher.
        if (dispatcher is not null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished)
            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    lock (_gate)
                    {
                        if (!_disposed && _wpfStatus is not null)
                            _wpfStatus.Text = _stage;
                    }
                }), DispatcherPriority.Background);
            }
            catch (InvalidOperationException)
            {
                // The application may be shutting down while the progress window closes.
            }
    }

    private void ShowWindowThread()
    {
        var window = IntPtr.Zero;
        try
        {
            // If the host Dispatcher is responsive, its WPF dialog appears first.
            // Fall back only when that Dispatcher is blocked or WPF initialization fails.
            Thread.Sleep(NativeFallbackDelay);

            string stage;
            while (true)
            {
                bool waitForWpf;
                lock (_gate)
                {
                    if (_disposed || _wpfDisplayed || _fallbackStarting || _fallbackDisplayed)
                        return;

                    waitForWpf = _wpfAttempting;
                    if (!waitForWpf)
                        _fallbackStarting = true;
                }

                if (!waitForWpf)
                    break;

                Thread.Sleep(50);
            }

            lock (_gate)
            {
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
                throw new Win32Exception(Marshal.GetLastWin32Error(),
                    "Could not create the shader progress status control.");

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
                if (_disposed || _wpfDisplayed || _fallbackDisplayed)
                {
                    _fallbackStarting = false;
                    DestroyWindow(window);
                    window = IntPtr.Zero;
                    return;
                }

                _windowHandle = window;
                _statusHandle = status;
                _fallbackStarting = false;
                _fallbackDisplayed = true;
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

                if (!_fallbackDisplayed)
                    _fallbackStarting = false;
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
            Debug.WriteLine(
                "[ShaderCompilationProgress] The native marquee control is unavailable; showing status text only.");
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
}