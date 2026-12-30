using System.Security.Cryptography;

namespace Node.Coordinator;

/// <summary>
/// Immutable, transport-neutral representation of a shared graph revision.
/// The coordinator deliberately treats the payload as opaque bytes; graph
/// serialization remains the responsibility of the Node integration layer.
/// </summary>
public sealed class SharedGraphSnapshot
{
    private readonly byte[] _payload;

    public long Revision { get; }

    public ReadOnlyMemory<byte> Payload => _payload;

    public string ContentHash { get; }

    public SharedGraphSnapshot(long revision, ReadOnlySpan<byte> payload)
    {
        if (revision < 0)
            throw new ArgumentOutOfRangeException(nameof(revision));

        Revision = revision;
        _payload = payload.ToArray();
        ContentHash = Convert.ToHexString(SHA256.HashData(_payload));
    }

    internal byte[] CopyPayload() => (byte[])_payload.Clone();

    internal bool HasSameContent(SharedGraphSnapshot other) =>
        CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(ContentHash),
            Convert.FromHexString(other.ContentHash));
}
