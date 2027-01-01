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
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(450);
    private readonly object _gate = new();
    private Dispatcher? _dispatcher;
    private Window? _window;
    private TextBlock? _status;
    private string _stage = TextUi.ShaderCompilationPreparing;
    private bool _disposed;
    private bool _shown;

    private ShaderCompilationProgress()
    {
        _ = ShowAfterDelayAsync();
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

    private async Task ShowAfterDelayAsync()
    {
        await Task.Delay(DisplayDelay).ConfigureAwait(false);

        lock (_gate)
            if (_disposed || _shown)
                return;

        var thread = new Thread(ShowWindowThread)
        {
            IsBackground = true,
            Name = "Node shader compilation progress"
        };
        thread.SetApartmentState(ApartmentState.STA);

        lock (_gate)
        {
            if (_disposed || _shown)
                return;
            _shown = true;
        }

        try
        {
            thread.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            lock (_gate)
                _shown = false;
            Debug.WriteLine($"[ShaderCompilationProgress] Could not start the progress UI thread: {ex}");
        }
    }

    private void ShowWindowThread()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        Window? window = null;

        try
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    dispatcher.InvokeShutdown();
                    return;
                }

                var status = new TextBlock
                {
                    Text = _stage,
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

                window = new Window
                {
                    Title = TextUi.ShaderCompilationProgressTitle,
                    Content = panel,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    ShowActivated = true,
                    Topmost = true,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };

                _dispatcher = dispatcher;
                _window = window;
                _status = status;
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
