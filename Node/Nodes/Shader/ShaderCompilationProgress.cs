using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Node.Localize;

namespace Node.Nodes.Shader;

/// <summary>
/// Displays the current shader-generation stage only when processing takes long enough
/// to warrant a window. Native D3DCompile does not expose progress or safe cancellation.
/// </summary>
internal sealed class ShaderCompilationProgress : IDisposable
{
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(450);
    private readonly Dispatcher _dispatcher;
    private readonly object _gate = new();
    private Window? _window;
    private TextBlock? _status;
    private string _stage = TextUi.Key.ShaderCompilationPreparing;
    private bool _disposed;
    private bool _shown;

    private ShaderCompilationProgress(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _ = ShowAfterDelayAsync();
    }

    internal static ShaderCompilationProgress Begin()
    {
        var dispatcher = Application.Current?.Dispatcher;
        return new ShaderCompilationProgress(
            dispatcher is { HasShutdownStarted: false, HasShutdownFinished: false }
                ? dispatcher
                : Dispatcher.CurrentDispatcher);
    }

    internal void Report(string stage)
    {
        var message = stage switch
        {
            "reading shader inputs" => TextUi.Key.ShaderCompilationPreparing,
            "compiling HLSL shader" => TextUi.Key.ShaderCompilationCompiling,
            "creating Direct2D shader effect" => TextUi.Key.ShaderCompilationCreatingEffect,
            "checking CPU fallback budget" or "rasterizing CPU shader fallback" or
                "uploading CPU shader bitmap" => TextUi.Key.ShaderCompilationCpuFallback,
            _ => TextUi.Key.ShaderCompilationFinishing
        };

        lock (_gate)
        {
            if (_disposed)
                return;
            _stage = message;
        }

        _dispatcher.BeginInvoke(() =>
        {
            lock (_gate)
            {
                if (_disposed || !_shown || _status is null)
                    return;
                _status.Text = _stage;
            }
        }, DispatcherPriority.Background);
    }

    private async Task ShowAfterDelayAsync()
    {
        await Task.Delay(DisplayDelay).ConfigureAwait(false);
        if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
            return;

        await _dispatcher.InvokeAsync(() =>
        {
            lock (_gate)
            {
                if (_disposed || _shown)
                    return;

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

                var window = new Window
                {
                    Title = TextUi.Key.ShaderCompilationProgressTitle,
                    Content = panel,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                var owner = Application.Current?.MainWindow;
                if (owner is { IsVisible: true } && !ReferenceEquals(owner, window))
                    window.Owner = owner;
                else
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

                _status = status;
                _window = window;
                _shown = true;
                window.Show();
            }
        }, DispatcherPriority.Background);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
        }

        if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            lock (_gate)
            {
                _window?.Close();
                _window = null;
                _status = null;
            }
        }, DispatcherPriority.Background);
    }
}
