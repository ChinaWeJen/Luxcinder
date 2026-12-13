using System.Collections.Generic;

namespace Luxcinder.Content.MainDialogueSystem.Core;

/// <summary>
/// 多语言文本容器
/// </summary>
public class LocalizedText
{
    private readonly List<KeyValuePair<string, string>> _translations = new();

    /// <summary>
    /// 添加翻译
    /// </summary>
    public void Add(string langCode, string text)
    {
        _translations.Add(new KeyValuePair<string, string>(langCode, text));
    }

    /// <summary>
    /// 获取指定语言的文本，如果不存在则回退到第一个语言
    /// </summary>
    public string Get(string langCode = "zh")
    {
        string exact = Find(langCode);
        if (exact != null)
            return exact;

        string neutral = langCode switch
        {
            "zh-Hans" or "zh-Hant" => "zh",
            "en-US" => "en",
            "ja-JP" => "ja",
            _ => langCode,
        };
        return Find(neutral) ?? Find("en") ?? (_translations.Count > 0 ? _translations[0].Value : "");
    }

    private string Find(string langCode)
    {
        foreach (var entry in _translations)
        {
            if (string.Equals(entry.Key, langCode, System.StringComparison.OrdinalIgnoreCase))
                return entry.Value;
        }

        return null;
    }

    /// <summary>
    /// 是否有任何翻译
    /// </summary>
    public bool HasAny => _translations.Count > 0;

    /// <summary>
    /// 获取第一个语言代码
    /// </summary>
    public string FirstLanguage => _translations.Count > 0 ? _translations[0].Key : null;
}
