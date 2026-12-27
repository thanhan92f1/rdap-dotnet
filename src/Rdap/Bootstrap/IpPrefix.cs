using System.Globalization;
using System.Net;

namespace Rdap.Bootstrap;

/// <summary>
/// An IPv4 or IPv6 prefix such as <c>192.0.2.0/24</c>.
/// </summary>
internal readonly struct IpPrefix
{
    private readonly byte[] _bytes;

    private IpPrefix(byte[] bytes, int length)
    {
        _bytes = bytes;
        Length = length;
    }

    public int Length { get; }

    public int AddressBits => _bytes.Length * 8;

    public static bool TryParse(string? text, out IpPrefix prefix)
    {
        prefix = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        var addressText = slash < 0 ? text : text[..slash];
        if (!IPAddress.TryParse(addressText.Trim(), out var address))
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        var length = bytes.Length * 8;
        if (slash >= 0
            && (!int.TryParse(text.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out length)
                || length < 0
                || length > bytes.Length * 8))
        {
            return false;
        }

        prefix = new IpPrefix(Mask(bytes, length), length);
        return true;
    }

    public static IpPrefix FromAddress(IPAddress address, int length)
    {
        var bytes = address.GetAddressBytes();
        if (length < 0 || length > bytes.Length * 8)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "The prefix length does not fit the address family.");
        }

        return new IpPrefix(Mask(bytes, length), length);
    }

    /// <summary>Whether <paramref name="other"/> lies entirely inside this prefix.</summary>
    public bool Contains(IpPrefix other)
    {
        if (other._bytes is null || _bytes is null || other._bytes.Length != _bytes.Length || other.Length < Length)
        {
            return false;
        }

        var fullBytes = Length / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (_bytes[i] != other._bytes[i])
            {
                return false;
            }
        }

        var remainingBits = Length % 8;
        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (_bytes[fullBytes] & mask) == (other._bytes[fullBytes] & mask);
    }

    public override string ToString() =>
        new IPAddress(_bytes).ToString() + "/" + Length.ToString(CultureInfo.InvariantCulture);

    private static byte[] Mask(byte[] bytes, int length)
    {
        var result = (byte[])bytes.Clone();
        for (var i = 0; i < result.Length; i++)
        {
            var bitsInByte = Math.Clamp(length - (i * 8), 0, 8);
            result[i] &= (byte)(0xFF << (8 - bitsInByte));
        }

        return result;
    }
}
