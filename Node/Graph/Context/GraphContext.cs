using System.Globalization;

namespace Node.Graph.Context;

/// <summary>
///     グラフの評価中だけ保持される、名前付きで任意型の値の集まり。
///     NodeGraph が1つ保持し、スナップショットには含まれないためシリアライズされない。
///     値の書き込みは <see cref="BeginScope" /> で得た <see cref="Scope" /> 経由に限られ、
///     スコープを閉じると、そのスコープで書き換えた名前は元の状態（値または未設定）へ戻る。
///     スコープは入れ子にでき、必ず開いた順の逆（後入れ先出し）で閉じること。
/// </summary>
public sealed class GraphContext
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);

    /// <summary>現在設定されているコンテキストの数。</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _values.Count;
            }
        }
    }

    public bool Contains(string name)
    {
        lock (_gate)
        {
            return _values.ContainsKey(name);
        }
    }

    /// <summary>型変換をせず、保持している値をそのまま取得する。</summary>
    public bool TryGetValue(string name, out object? value)
    {
        lock (_gate)
        {
            return _values.TryGetValue(name, out value);
        }
    }

    /// <summary>
    ///     値を T として取得する。名前が未設定、値が null、または T へ変換できない場合は false。
    ///     変換は、T への代入可能性、列挙型、IConvertible どうし（数値・文字列・真偽値）の順に試す。
    /// </summary>
    public bool TryGet<T>(string name, out T? value)
    {
        if (TryGetValue(name, out var raw) && TryConvert(raw, out value))
            return true;

        value = default;
        return false;
    }

    public T? GetValueOrDefault<T>(string name, T? fallback = default)
    {
        return TryGet<T>(name, out var value) ? value : fallback;
    }

    /// <summary>現在の内容の複製を返す（デバッグ・表示用）。</summary>
    public IReadOnlyDictionary<string, object?> Snapshot()
    {
        lock (_gate)
        {
            return new Dictionary<string, object?>(_values, StringComparer.Ordinal);
        }
    }

    /// <summary>
    ///     コンテキストへ書き込むためのスコープを開く。
    ///     スコープを Dispose すると、そのスコープで書き換えた名前が元の状態へ戻る。
    /// </summary>
    public Scope BeginScope()
    {
        return new Scope(this);
    }

    /// <summary>
    ///     raw を T へ変換する。raw が null、または変換できない場合は false。
    /// </summary>
    public static bool TryConvert<T>(object? raw, out T? value)
    {
        if (raw is T typed)
        {
            value = typed;
            return true;
        }

        value = default;
        if (raw is null) return false;

        var target = typeof(T);
        try
        {
            if (target.IsEnum && raw is IConvertible)
            {
                value = (T)Enum.ToObject(target, Convert.ToInt64(raw, CultureInfo.InvariantCulture));
                return true;
            }

            if (raw is IConvertible && typeof(IConvertible).IsAssignableFrom(target))
            {
                value = (T)Convert.ChangeType(raw, target, CultureInfo.InvariantCulture);
                return true;
            }
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            // 変換できない値は「取得できなかった」として扱う。
        }

        value = default;
        return false;
    }

    /// <summary>
    ///     <see cref="GraphContext" /> への書き込みスコープ。Dispose で書き換えた名前を元の状態へ戻す。
    /// </summary>
    public sealed class Scope : IDisposable
    {
        private readonly GraphContext _owner;
        private readonly Dictionary<string, (bool Existed, object? Previous)> _saved = new(StringComparer.Ordinal);
        private bool _disposed;

        internal Scope(GraphContext owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (_owner._gate)
            {
                foreach (var (name, (existed, previous)) in _saved)
                    if (existed)
                        _owner._values[name] = previous;
                    else
                        _owner._values.Remove(name);
            }
        }

        /// <summary>このスコープの間だけ有効な値を設定する。同じ名前の既存の値は、スコープを閉じると戻る。</summary>
        public void Set(string name, object? value)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            ObjectDisposedException.ThrowIf(_disposed, this);

            lock (_owner._gate)
            {
                if (!_saved.ContainsKey(name))
                    _saved[name] = (_owner._values.TryGetValue(name, out var previous), previous);
                _owner._values[name] = value;
            }
        }
    }
}