using System.Collections;
using System.Reflection;
using ReLogic.Content;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private static FieldInfo _uiElementElementsField;
        private static PropertyInfo _uiElementElementsProperty;

        private static Type _uiModItemType;
        private static PropertyInfo _uiModItemModNameProperty;
        private static FieldInfo _uiModItemLocalModField;
        private static PropertyInfo _localModNameProperty;
        private static FieldInfo _localModNameField;
        private static PropertyInfo _localModEnabledProperty;
        private static FieldInfo _localModEnabledField;

        private static Type _uiModDownloadItemType;
        private static FieldInfo _uiModDownloadItemModDownloadField;
        private static FieldInfo _modDownloadItemModNameField;

        private static MethodInfo _uiTextGetTextMethod;
        private static PropertyInfo _uiTextTextProperty;
        private static FieldInfo _uiTextTextField;
        private static PropertyInfo _uiTextScaleProperty;
        private static FieldInfo _uiTextScaleField;
        private static PropertyInfo _uiTextIsLargeProperty;
        private static FieldInfo _uiTextIsLargeField;

        private static bool TryGetLuxcinderModListItem(UIElement element, out float extraIntensity)
        {
            extraIntensity = 1f;
            if (element == null)
                return false;

            if (_uiModItemType != null && _uiModItemType.IsInstanceOfType(element))
            {
                string modName = GetModNameFromModItem(element);
                if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                    return false;

                extraIntensity = element.IsMouseHovering ? 1.25f : 1f;
                return true;
            }

            if (_uiModDownloadItemType != null && _uiModDownloadItemType.IsInstanceOfType(element))
            {
                string modName = GetModNameFromDownloadItem(element);
                if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                    return false;

                extraIntensity = element.IsMouseHovering ? 1.25f : 1f;
                return true;
            }

            return false;
        }

        private static string GetModNameFromModItem(object modItem)
        {
            try
            {
                string modName = (string)_uiModItemModNameProperty?.GetValue(modItem);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                object localMod = _uiModItemLocalModField?.GetValue(modItem);
                if (localMod == null)
                    return null;

                modName = (string)_localModNameProperty?.GetValue(localMod);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                return (string)_localModNameField?.GetValue(localMod);
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetLuxcinderLocalModEnabled(object modItem, out bool enabled)
        {
            enabled = false;

            try
            {
                object localMod = _uiModItemLocalModField?.GetValue(modItem);
                if (localMod == null)
                    return false;

                object v = _localModEnabledProperty?.GetValue(localMod);
                if (v is bool b)
                {
                    enabled = b;
                    return true;
                }

                v = _localModEnabledField?.GetValue(localMod);
                if (v is bool bb)
                {
                    enabled = bb;
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private static string GetModNameFromDownloadItem(object downloadItem)
        {
            try
            {
                object modDownload = _uiModDownloadItemModDownloadField?.GetValue(downloadItem);
                return (string)_modDownloadItemModNameField?.GetValue(modDownload);
            }
            catch
            {
                return null;
            }
        }

        private static bool MightContainText(UIElement element)
        {
            if (element == null)
                return false;

            if (element is UIText)
                return true;

            string name = element.GetType().Name;
            return name.IndexOf("Text", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string SafeGetElementText(UIElement element)
        {
            try
            {
                if (element == null)
                    return null;

                if (element is UIText uiText)
                    return SafeGetUIText(uiText);

                Type t = element.GetType();

                // 常见：UITextPanel<T> / UITextPanel<string> / 一些自定义文本面板
                PropertyInfo textProp = t.GetProperty("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (textProp != null)
                {
                    object v = textProp.GetValue(element);
                    if (TryUnwrapTextValue(v, out string s))
                        return s;
                }

                FieldInfo textField = t.GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic) ?? t.GetField("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (textField != null)
                {
                    object v = textField.GetValue(element);
                    if (TryUnwrapTextValue(v, out string s))
                        return s;
                }

                // 少数情况：LocalizedText 走 Value
                PropertyInfo valueProp = t.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (valueProp != null && valueProp.PropertyType == typeof(string))
                {
                    string v = valueProp.GetValue(element) as string;
                    if (!string.IsNullOrWhiteSpace(v))
                        return v;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryUnwrapTextValue(object value, out string text)
        {
            text = null;
            if (value == null)
                return false;

            if (value is string s)
            {
                text = s;
                return true;
            }

            // Terraria.Localization.LocalizedText / 其它包装类：尽量只在类型名强相关时 ToString
            string typeName = value.GetType().FullName ?? value.GetType().Name;
            if (typeName.IndexOf("LocalizedText", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PropertyInfo vProp = value.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (vProp != null && vProp.PropertyType == typeof(string))
                {
                    string vv = vProp.GetValue(value) as string;
                    if (!string.IsNullOrWhiteSpace(vv))
                    {
                        text = vv;
                        return true;
                    }
                }

                string ts = value.ToString();
                if (!string.IsNullOrWhiteSpace(ts) && ts != value.GetType().FullName)
                {
                    text = ts;
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetElementTexture(UIElement element, out Texture2D texture)
        {
            texture = null;
            if (element == null)
                return false;

            object v = null;
            Type t = element.GetType();

            static bool TryUnwrapTexture(object value, out Texture2D tex)
            {
                tex = null;
                if (value == null)
                    return false;

                if (value is Texture2D t2)
                {
                    tex = t2;
                    return true;
                }

                if (value is Asset<Texture2D> a && a.Value != null && !a.Value.IsDisposed)
                {
                    tex = a.Value;
                    return true;
                }

                return false;
            }

            string[] memberNames = new[]
            {
                "Texture",
                "Image",
                "texture",
                "_texture",
                "_image",
                "Tex",
            };

            for (int i = 0; i < memberNames.Length; i++)
            {
                string name = memberNames[i];

                try
                {
                    PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (p != null)
                    {
                        v = p.GetValue(element);
                        if (TryUnwrapTexture(v, out texture))
                            return true;
                    }
                }
                catch
                {
                }

                try
                {
                    FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (f != null)
                    {
                        v = f.GetValue(element);
                        if (TryUnwrapTexture(v, out texture))
                            return true;
                    }
                }
                catch
                {
                }
            }

            return false;
        }

        private static string SafeGetUIText(UIText text)
        {
            try
            {
                if (text == null)
                    return null;

                if (_uiTextGetTextMethod != null)
                    return _uiTextGetTextMethod.Invoke(text, null) as string;

                if (_uiTextTextProperty != null)
                    return _uiTextTextProperty.GetValue(text) as string;

                if (_uiTextTextField != null)
                    return _uiTextTextField.GetValue(text) as string;

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static float SafeGetUITextScale(UIText text, float fallback)
        {
            try
            {
                if (text == null)
                    return fallback;

                object v = _uiTextScaleProperty?.GetValue(text);
                if (v is float f)
                    return f;

                v = _uiTextScaleField?.GetValue(text);
                if (v is float ff)
                    return ff;

                return fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private static bool SafeGetUITextIsLarge(UIText text)
        {
            try
            {
                if (text == null)
                    return false;

                object v = _uiTextIsLargeProperty?.GetValue(text);
                if (v is bool b)
                    return b;

                v = _uiTextIsLargeField?.GetValue(text);
                if (v is bool bb)
                    return bb;

                return false;
            }
            catch
            {
                return false;
            }
        }

        private static IEnumerable<UIElement> EnumerateChildren(UIElement element)
        {
            if (element == null)
                yield break;

            IEnumerable children = null;
            try
            {
                if (_uiElementElementsProperty != null)
                    children = _uiElementElementsProperty.GetValue(element) as IEnumerable;
            }
            catch
            {
            }

            if (children == null)
            {
                try
                {
                    children = _uiElementElementsField?.GetValue(element) as IEnumerable;
                }
                catch
                {
                }
            }

            if (children == null)
                yield break;

            foreach (object child in children)
            {
                if (child is UIElement uiChild)
                    yield return uiChild;
            }
        }
    }
}
