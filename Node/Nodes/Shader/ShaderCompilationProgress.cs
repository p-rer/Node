using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Node.Localize;

namespace Node.Nodes.Shader;

/// <summary>
/// Displays shader-generation progress independently of the host UI dispatcher.
/// The video processor may synchronously block that dispatcher while awaiting graph evaluation.
/// </summary>
internal sealed class ShaderCompilationProgress : IDisposable
{
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(120);
    private readonly object _gate = new();
    private Dispatcher? _dispatcher;
    private Window? _window;
    private TextBlock? _status;
    private string _stage = TextUi.ShaderCompilationPreparing;
    private bool _disposed;
    private bool _shown;

    private ShaderCompilationProgress()
    {
        var thread = new Thread(ShowWindowThread)
        {
            IsBackground = true,
            Name = "Node shader compilation progress"
        };
        try
        {
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            // Progress UI is optional and must never fail shader evaluation.
            Debug.WriteLine($"[ShaderCompilationProgress] Could not start the progress UI thread: {ex}");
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
            "validating shader output graph" => TextUi.ShaderCompilationFinishing,
            _ => TextUi.ShaderCompilationFinishing
        };

        Dispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
                return;

            _stage = message;
            dispatcher = _dispatcher;
        }

        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        try
        {
            dispatcher.BeginInvoke(() =>
            {
                lock (_gate)
                {
                    if (_disposed || !_shown || _status is null)
                        return;
                    _status.Text = _stage;
                }
            }, DispatcherPriority.Background);
        }
        catch (InvalidOperationException)
        {
            // The short-lived progress window may be closing while a stage update is queued.
        }
    }

    private void ShowWindowThread()
    {
        // Do not use Task.Delay here. Its continuation requires a ThreadPool worker,
        // while shader compilation itself also runs on the ThreadPool and can starve it.
        Thread.Sleep(DisplayDelay);

        var dispatcher = Dispatcher.CurrentDispatcher;
        Window? window = null;

        try
        {
            lock (_gate)
            {
                if (_disposed)
                    return;

                // The host application may install implicit WPF styles whose Style objects
                // belong to its main Dispatcher. This window has a different STA Dispatcher,
                // so give every child an explicitly local Style instead of resolving styles
                // through Application.Current.Resources on the foreign UI thread.
                var status = new TextBlock
                {
                    Text = _stage,
                    Margin = new Thickness(0, 0, 0, 14),
                    TextWrapping = TextWrapping.Wrap,
                    Style = new Style(typeof(TextBlock))
                };
                var progress = new ProgressBar
                {
                    IsIndeterminate = true,
                    Height = 6,
                    MinWidth = 300,
                    Style = new Style(typeof(ProgressBar))
                };
                var panel = new StackPanel
                {
                    Margin = new Thickness(22),
                    Style = new Style(typeof(StackPanel))
                };
                panel.Children.Add(status);
                panel.Children.Add(progress);

                window = new Window
                {
                    Title = TextUi.ShaderCompilationProgressTitle,
                    Content = panel,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = true,
                    ShowActivated = true,
                    Topmost = true,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };

                _dispatcher = dispatcher;
                _window = window;
                _status = status;
                _shown = true;
                window.Closed += (_, _) =>
                {
                    if (!dispatcher.HasShutdownStarted)
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                };
            }

            window.Show();
            Dispatcher.Run();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine($"[ShaderCompilationProgress] Could not display the progress window: {ex}");
            if (!dispatcher.HasShutdownStarted)
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_dispatcher, dispatcher))
                {
                    _dispatcher = null;
                    _window = null;
                    _status = null;
                    _shown = false;
                }
            }
        }
    }

    public void Dispose()
    {
        Dispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            dispatcher = _dispatcher;
        }

        if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        try
        {
            dispatcher.BeginInvoke(() =>
            {
                try
                {
                    _window?.Close();
                }
                finally
                {
                    if (!dispatcher.HasShutdownStarted)
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }, DispatcherPriority.Send);
        }
        catch (InvalidOperationException)
        {
            // The progress window has already completed its dispatcher shutdown.
        }
    }
}
