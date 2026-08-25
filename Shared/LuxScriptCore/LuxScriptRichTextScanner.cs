#nullable enable
using System.Collections.Generic;

namespace Luxcinder.Functions.Scripting.LuxScript;

public static class LuxScriptRichTextScanner
{
    private const char EscapedDollar = '\uE000';

    public static IEnumerable<string> ScanFunctions(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            yield break;

        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            if (c == EscapedDollar)
            {
                i++;
                continue;
            }
            if (c != '$')
            {
                i++;
                continue;
            }

            i++;
            string name = ReadIdent(raw, ref i);
            if (name.Length == 0)
                continue;

            SkipWs(raw, ref i);
            if (i < raw.Length && raw[i] == '(')
                yield return name;
        }
    }

    private static void SkipWs(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
            i++;
    }

    private static string ReadIdent(string s, ref int i)
    {
        int start = i;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '.')
            {
                i++;
                continue;
            }
            break;
        }
        return i > start ? s[start..i] : string.Empty;
    }
}

