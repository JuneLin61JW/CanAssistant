using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CanAssistant.Helpers;

public static class HexUtil
{
    private static readonly Regex NonHex = new("[^0-9A-Fa-f]", RegexOptions.Compiled);

    public static bool TryParseId(string? text, out uint id)
    {
        id = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var t = text.Trim();
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            t = t[2..];
        t = t.Replace(" ", "");
        return uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
    }

    public static bool TryParseData(string? text, out byte[] data, out string error)
    {
        data = Array.Empty<byte>();
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        var hex = NonHex.Replace(text, "");
        if (hex.Length == 0)
            return true;
        if (hex.Length % 2 != 0)
        {
            error = "数据长度必须为偶数个十六进制字符。";
            return false;
        }

        var n = hex.Length / 2;
        if (n > 8)
        {
            error = "CAN 数据最多 8 字节。";
            return false;
        }

        data = new byte[n];
        for (var i = 0; i < n; i++)
            data[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return true;
    }

    public static string ToHex(byte[]? data, int length)
    {
        if (data is null || length <= 0)
            return string.Empty;
        length = Math.Min(length, data.Length);
        var sb = new StringBuilder(length * 3);
        for (var i = 0; i < length; i++)
        {
            if (i > 0)
                sb.Append(' ');
            sb.Append(data[i].ToString("X2"));
        }
        return sb.ToString();
    }

    public static string FormatId(uint id, bool extended)
        => extended ? id.ToString("X8") : id.ToString("X3");
}
