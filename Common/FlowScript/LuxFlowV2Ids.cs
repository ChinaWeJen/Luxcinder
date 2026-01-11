#nullable enable
using System;
using System.Security.Cryptography;
using System.Text;

namespace Luxcinder.Functions.Flow.Scripting;

public static class LuxFlowV2Ids
{
    public static string AutoIdFromContent(string scopeHint, string content)
    {
        string s = (scopeHint ?? string.Empty).Trim();
        string c = Canonicalize(content);
        string input = $"{s}|{c}";
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        byte[] hash = SHA1.HashData(bytes);
        string prefix = string.IsNullOrWhiteSpace(s) ? "auto" : s;
        return $"{prefix}.{ToHex(hash.AsSpan(0, 4))}";
    }

    private static string Canonicalize(string s)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;

        var sb = new StringBuilder(s.Length);
        bool pendingSpace = false;
        foreach (char c in s.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string ToHex(ReadOnlySpan<byte> bytes)
    {
        const string hex = "0123456789abcdef";
        var chars = new char[bytes.Length * 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            chars[i * 2] = hex[b >> 4];
            chars[i * 2 + 1] = hex[b & 0xF];
        }
        return new string(chars);
    }
}
