using System.Collections.Generic;

namespace Luxcinder.Functions.Features.Dialogue.Core;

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
        foreach (var kv in _translations)
        {
            if (kv.Key == langCode)
                return kv.Value;
        }
        // 回退到第一个出现的语言
        return _translations.Count > 0 ? _translations[0].Value : "";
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
