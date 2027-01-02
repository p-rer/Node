using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace Node.Editor.ViewModel;

/// <summary>
/// Persistent graph-space state for a port endpoint. It contains no editor control,
/// command, tooltip, or value-binding objects and survives WPF view virtualization.
/// </summary>
internal sealed class PortEndpointState : INotifyPropertyChanged
{
    private Point _position;
    private bool _hasPosition;
    private string _color = "SlateGray";

    public Point Position => _position;
    public bool HasPosition => _hasPosition;
    public string Color => _color;

    internal void SetPosition(Point position)
    {
        if (_position != position)
        {
            _position = position;
            OnPropertyChanged(nameof(Position));
        }

        if (!_hasPosition)
        {
            _hasPosition = true;
            OnPropertyChanged(nameof(HasPosition));
        }
    }

    internal void ResetPosition()
    {
        if (!_hasPosition)
            return;

        _hasPosition = false;
        OnPropertyChanged(nameof(HasPosition));
    }

    internal void TranslatePosition(Vector delta)
    {
        if (!_hasPosition || delta.LengthSquared < 1e-12)
            return;

        _position += delta;
        OnPropertyChanged(nameof(Position));
    }

    internal void SetColor(string color)
    {
        if (string.Equals(_color, color, StringComparison.Ordinal))
            return;

        _color = color;
        OnPropertyChanged(nameof(Color));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
