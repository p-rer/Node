using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Node.Localize;

namespace Node.Updater;

internal sealed class UpdateNotificationWindow : Window
{
    private readonly string _pluginDirectory;
    private readonly UpdateCheckResult _update;
    private bool _applyScheduled;
    private Button _cancelButton = null!;
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private long _lastProgressBytes;
    private Button _laterButton = null!;

    private ProgressBar _progressBar = null!;

    private Stopwatch? _progressStopwatch;
    private double _smoothedBytesPerSecond;
    private TextBlock _statusText = null!;
    private Button _updateButton = null!;

    public UpdateNotificationWindow(UpdateCheckResult update, string pluginDirectory)
    {
        _update = update;
        _pluginDirectory = pluginDirectory;

        Title = TextUi.UpdateWindowTitle;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = true;

        if (Application.Current?.MainWindow is { } main && !ReferenceEquals(main, this))
        {
            Owner = main;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        Content = BuildContent();

        Closing += OnClosing;
    }

    private UIElement BuildContent()
    {
        var root = new StackPanel { Margin = new Thickness(16) };

        root.Children.Add(new TextBlock
        {
            Text = string.Format(TextUi.UpdateAvailable, _update.LatestVersion),
            FontWeight = FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        });

        if (!string.IsNullOrWhiteSpace(_update.ReleaseNotes))
            root.Children.Add(new TextBox
            {
                Text = Truncate(_update.ReleaseNotes, 800),
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 160,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 8)
            });

        if (!string.IsNullOrWhiteSpace(_update.ReleasePageUrl))
        {
            var link = new Hyperlink(new Run(TextUi.OpenReleasePage));
            link.Click += (_, _) => OpenUrl(_update.ReleasePageUrl!);
            var linkText = new TextBlock { Margin = new Thickness(0, 0, 0, 8) };
            linkText.Inlines.Add(link);
            root.Children.Add(linkText);
        }

        _statusText = new TextBlock
        {
            Text = string.IsNullOrEmpty(_update.DownloadUrl) ? TextUi.UpdatePackageNotFound : "",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 0, 0, 8)
        };
        root.Children.Add(_statusText);

        _progressBar = new ProgressBar
        {
            IsIndeterminate = true,
            Minimum = 0,
            Maximum = 100,
            Height = 4,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 8)
        };
        root.Children.Add(_progressBar);

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        _cancelButton = new Button
        {
            Content = TextUi.UpdateCancel,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(12, 4, 12, 4),
            Visibility = Visibility.Collapsed
        };
        _cancelButton.Click += (_, _) => CancelDownload();

        _laterButton = new Button
        {
            Content = TextUi.UpdateLater,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(12, 4, 12, 4)
        };
        _laterButton.Click += (_, _) => Postpone();

        _updateButton = new Button
        {
            Content = TextUi.UpdateNow,
            Padding = new Thickness(12, 4, 12, 4),
            IsEnabled = !string.IsNullOrEmpty(_update.DownloadUrl)
        };
        _updateButton.Click += async (_, _) => await StartUpdateAsync().ConfigureAwait(true);

        buttonPanel.Children.Add(_cancelButton);
        buttonPanel.Children.Add(_laterButton);
        buttonPanel.Children.Add(_updateButton);
        root.Children.Add(buttonPanel);

        return root;
    }

    private async Task StartUpdateAsync()
    {
        if (_isBusy) return;
        _isBusy = true;

        _updateButton.IsEnabled = false;
        _laterButton.IsEnabled = false;
        _cancelButton.Visibility = Visibility.Visible;
        _progressBar.Visibility = Visibility.Visible;
        _progressBar.IsIndeterminate = true;
        _progressBar.Value = 0;

        ResetProgressStatistics();
        _statusText.Text = TextUi.UpdateDownloading;

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        var progress = new Progress<UpdateProgress>(UpdateProgressDisplay);

        string stagingDir;
        try
        {
            stagingDir = await PluginUpdateChecker
                .DownloadAndStageUpdateAsync(_update, token, progress)
                .ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            _statusText.Text = TextUi.UpdateCanceled;
            ResetToIdle();
            _isBusy = false;
            return;
        }
        catch (Exception)
        {
            _statusText.Text = TextUi.UpdateDownloadOrExtractFailed;
            ResetToIdle();
            _isBusy = false;
            return;
        }

        _cancelButton.Visibility = Visibility.Collapsed;
        _progressBar.IsIndeterminate = true;
        _statusText.Text = TextUi.UpdatePreparingApply;

        try
        {
            PluginUpdateChecker.ScheduleApplyOnNextExit(_update, stagingDir);
            _applyScheduled = true;

            _progressBar.Visibility = Visibility.Collapsed;
            _statusText.Text = TextUi.UpdateApplyScheduled;
            _laterButton.Content = TextUi.UpdateClose;
            _laterButton.IsEnabled = true;
        }
        catch (Exception)
        {
            _statusText.Text = TextUi.UpdateApplyScheduleFailed;
            ResetToIdle();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void UpdateProgressDisplay(UpdateProgress progress)
    {
        if (!_isBusy) return;

        switch (progress.Stage)
        {
            case UpdateStage.Downloading:
                UpdateTransferStatistics(progress.CompletedBytes);
                if (progress.TotalBytes is > 0)
                {
                    var percentage = Math.Clamp(progress.CompletedBytes * 100.0 / progress.TotalBytes.Value, 0, 100);

                    _progressBar.IsIndeterminate = false;
                    _progressBar.Value = percentage;

                    var details =
                        string.Format(TextUi.UpdateDownloadProgress, FormatBytes(progress.CompletedBytes),
                            FormatBytes(progress.TotalBytes.Value), percentage);

                    var speed = FormatTransferSpeed(_smoothedBytesPerSecond);
                    if (speed != null)
                        details += string.Format(TextUi.UpdateProgressSpeedSuffix, speed);

                    var remaining = FormatRemainingTime(progress.TotalBytes.Value - progress.CompletedBytes,
                        _smoothedBytesPerSecond);
                    if (remaining != null) details += string.Format(TextUi.UpdateProgressRemainingSuffix, remaining);
                    _statusText.Text = string.Format(TextUi.UpdateDownloadingDetails, details);
                }
                else
                {
                    _progressBar.IsIndeterminate = true;
                    var details = FormatBytes(progress.CompletedBytes);
                    var speed = FormatTransferSpeed(_smoothedBytesPerSecond);
                    if (speed != null)
                        details += string.Format(TextUi.UpdateProgressSpeedSuffix, speed);

                    _statusText.Text = string.Format(TextUi.UpdateDownloadingUnknownSize, details);
                }

                break;

            case UpdateStage.Extracting:
                if (progress.TotalBytes > 0)
                {
                    var percentage = Math.Clamp(progress.CompletedBytes * 100.0 / progress.TotalBytes.Value, 0, 100);

                    _progressBar.IsIndeterminate = false;
                    _progressBar.Value = percentage;
                }
                else
                {
                    _progressBar.IsIndeterminate = true;
                }

                var fileDetails = string.Format(TextUi.UpdateExtractingFileCount, progress.CompletedFiles,
                    progress.TotalFiles);
                if (progress.TotalBytes > 0)
                {
                    var percentage = progress.CompletedBytes * 100.0 / progress.TotalBytes.Value;
                    fileDetails +=
                        string.Format(TextUi.UpdateExtractingByteProgress, FormatBytes(progress.CompletedBytes),
                            FormatBytes(progress.TotalBytes.Value), percentage);
                }

                if (!string.IsNullOrEmpty(progress.CurrentFile))
                    fileDetails += string.Format(TextUi.UpdateExtractingCurrentFile,
                        Truncate(progress.CurrentFile, 48));
                _statusText.Text = string.Format(TextUi.UpdateExtractingDetails, fileDetails);
                break;

            case UpdateStage.PreparingApply:
                _progressBar.IsIndeterminate = true;
                _statusText.Text = TextUi.UpdatePreparingApply;
                break;
        }
    }

    private void UpdateTransferStatistics(long completedBytes)
    {
        Stopwatch.GetTimestamp();

        if (_progressStopwatch == null)
        {
            _progressStopwatch = Stopwatch.StartNew();
            _lastProgressBytes = completedBytes;
            return;
        }

        var elapsed = _progressStopwatch.Elapsed.TotalSeconds;
        if (elapsed <= 0)
            return;

        var deltaBytes = completedBytes - _lastProgressBytes;
        if (deltaBytes > 0)
        {
            var currentSpeed = deltaBytes / elapsed;

            _smoothedBytesPerSecond = _smoothedBytesPerSecond <= 0
                ? currentSpeed
                : _smoothedBytesPerSecond * 0.7 + currentSpeed * 0.3;

            _lastProgressBytes = completedBytes;
            _progressStopwatch.Restart();
        }
    }

    private void ResetProgressStatistics()
    {
        _progressStopwatch = null;
        _lastProgressBytes = 0;
        _smoothedBytesPerSecond = 0;
    }

    private static string FormatBytes(long bytes)
    {
        const double unit = 1024;
        if (bytes < unit)
            return string.Format(TextUi.UpdateBytesFormat, bytes);

        var value = (double)bytes;
        var units = new[] { "KB", "MB", "GB", "TB" };
        var index = -1;

        do
        {
            value /= unit;
            index++;
        } while (value >= unit && index < units.Length - 1);

        return string.Format(TextUi.UpdateScaledBytesFormat, value, units[index]);
    }

    private static string? FormatTransferSpeed(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0 || double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond)) return null;
        return string.Format(TextUi.UpdateTransferSpeedFormat, FormatBytes((long)bytesPerSecond));
    }

    private static string? FormatRemainingTime(long remainingBytes, double bytesPerSecond)
    {
        if (remainingBytes <= 0 || bytesPerSecond <= 0 ||
            double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond))
            return null;

        var seconds = remainingBytes / bytesPerSecond;
        if (seconds > 24 * 60 * 60) return null;

        var time = TimeSpan.FromSeconds(seconds);
        if (time.TotalMinutes >= 1)
            return string.Format(TextUi.UpdateRemainingMinutesSeconds, (int)time.TotalMinutes, time.Seconds);
        return string.Format(TextUi.UpdateRemainingSeconds, Math.Max(1, time.Seconds));
    }

    private void ResetToIdle()
    {
        _cancelButton.Visibility = Visibility.Collapsed;
        _progressBar.Visibility = Visibility.Collapsed;
        _progressBar.IsIndeterminate = true;
        _progressBar.Value = 0;
        _updateButton.IsEnabled = !string.IsNullOrEmpty(_update.DownloadUrl);
        _laterButton.IsEnabled = true;
    }

    private void CancelDownload()
    {
        if (_applyScheduled) return;
        _cts?.Cancel();
    }

    private void Postpone()
    {
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_isBusy && !_applyScheduled)
            _cts?.Cancel();

        _cts?.Dispose();
        _cts = null;

        if (!_applyScheduled)
            PluginUpdateChecker.PostponeCheck(_pluginDirectory);
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }
}