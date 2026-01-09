#nullable enable
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using Luxcinder.Common.Lifecycle;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Common;

public enum LuxTuningValueType
{
    Float = 0,
    Int = 1,
    Bool = 2,
}

public static class LuxTuning
{
    public const int ApiVersion = 1;

    private static readonly Dictionary<string, Entry> Entries = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, object?> LoadedOverrides = new(StringComparer.Ordinal);

    private static bool _loaded;
    private static string? _filePath;
    private static int _cleanupRegistered;

    public static string FilePath
    {
        get
        {
            _filePath ??= Path.Combine(Main.SavePath, "Mods", "Luxcinder", "tuning.json");
            return _filePath;
        }
        set => _filePath = value;
    }

    public static TunableFloat Float(string key, float defaultValue, float? min = null, float? max = null, string? note = null)
        => new(key, defaultValue, min, max, note);

    public static TunableInt Int(string key, int defaultValue, int? min = null, int? max = null, string? note = null)
        => new(key, defaultValue, min, max, note);

    public static TunableBool Bool(string key, bool defaultValue, string? note = null)
        => new(key, defaultValue, note);

    public static bool TryGet(string key, out TagCompound info)
    {
        EnsureLoaded();
        if (!Entries.TryGetValue(key, out Entry? entry))
        {
            info = new TagCompound
            {
                ["ok"] = false,
                ["error"] = "not_found",
                ["key"] = key,
            };
            return false;
        }

        info = entry.ToTag();
        info["ok"] = true;
        return true;
    }

    public static List<TagCompound> List(string? prefix = null)
    {
        EnsureLoaded();
        List<TagCompound> list = new();
        foreach (Entry entry in Entries.Values)
        {
            if (!string.IsNullOrEmpty(prefix) && !entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            list.Add(entry.ToTag());
        }
        return list;
    }

    public static bool TrySet(string key, object? value, out string? error)
    {
        EnsureLoaded();
        if (!Entries.TryGetValue(key, out Entry? entry))
        {
            error = "not_found";
            return false;
        }

        bool ok = entry.TrySetFromObject(value, out error);
        return ok;
    }

    public static bool TryReset(string key, out string? error)
    {
        EnsureLoaded();
        if (!Entries.TryGetValue(key, out Entry? entry))
        {
            error = "not_found";
            return false;
        }

        entry.ResetToDefault();
        error = null;
        return true;
    }

    public static void ResetAllToDefault()
    {
        EnsureLoaded();
        foreach (Entry entry in Entries.Values)
            entry.ResetToDefault();
    }

    public static bool ReloadFromDisk(out string? error)
    {
        EnsureDirectoryExists();

        foreach (Entry entry in Entries.Values)
            entry.ResetToDefault();

        LoadedOverrides.Clear();
        _loaded = false;
        return EnsureLoaded(out error);
    }

    public static bool SaveOverridesToDisk(out string? error)
    {
        EnsureLoaded();
        EnsureDirectoryExists();

        try
        {
            using FileStream stream = File.Open(FilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            using Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true });

            writer.WriteStartObject();
            foreach (Entry entry in Entries.Values)
            {
                if (entry.IsDefault)
                    continue;
                writer.WritePropertyName(entry.Key);
                entry.WriteJsonValue(writer);
            }
            writer.WriteEndObject();
            writer.Flush();

            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name;
            TryLog($"[LuxTuning] SaveOverridesToDisk failed: {ex}");
            return false;
        }
    }

    internal static FloatEntry GetOrRegisterFloat(string key, float defaultValue, float? min, float? max, string? note)
    {
        EnsureLoaded();
        if (Entries.TryGetValue(key, out Entry? existing))
        {
            if (existing is not FloatEntry fe)
                throw new InvalidOperationException($"LuxTuning key '{key}' registered with different type.");
            fe.TryUpdateMeta(defaultValue, min, max, note);
            return fe;
        }

        FloatEntry entry = new(key, defaultValue, min, max, note);
        Entries[key] = entry;
        ApplyLoadedOverrideIfAny(entry);
        return entry;
    }

    internal static IntEntry GetOrRegisterInt(string key, int defaultValue, int? min, int? max, string? note)
    {
        EnsureLoaded();
        if (Entries.TryGetValue(key, out Entry? existing))
        {
            if (existing is not IntEntry ie)
                throw new InvalidOperationException($"LuxTuning key '{key}' registered with different type.");
            ie.TryUpdateMeta(defaultValue, min, max, note);
            return ie;
        }

        IntEntry entry = new(key, defaultValue, min, max, note);
        Entries[key] = entry;
        ApplyLoadedOverrideIfAny(entry);
        return entry;
    }

    internal static BoolEntry GetOrRegisterBool(string key, bool defaultValue, string? note)
    {
        EnsureLoaded();
        if (Entries.TryGetValue(key, out Entry? existing))
        {
            if (existing is not BoolEntry be)
                throw new InvalidOperationException($"LuxTuning key '{key}' registered with different type.");
            be.TryUpdateMeta(defaultValue, note);
            return be;
        }

        BoolEntry entry = new(key, defaultValue, note);
        Entries[key] = entry;
        ApplyLoadedOverrideIfAny(entry);
        return entry;
    }

    private static bool EnsureLoaded() => EnsureLoaded(out _);

    private static bool EnsureLoaded(out string? error)
    {
        EnsureCleanupRegistered();

        if (_loaded)
        {
            error = null;
            return true;
        }

        EnsureDirectoryExists();
        LoadedOverrides.Clear();

        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
                    {
                        string key = prop.Name;
                        JsonElement valueEl = prop.Value;

                        object? value = valueEl.ValueKind switch
                        {
                            JsonValueKind.Number => valueEl.TryGetInt32(out int i) ? i : valueEl.GetDouble(),
                            JsonValueKind.True => true,
                            JsonValueKind.False => false,
                            JsonValueKind.String => valueEl.GetString(),
                            JsonValueKind.Null => null,
                            _ => null,
                        };

                        LoadedOverrides[key] = value;
                    }
                }
            }

            foreach (Entry entry in Entries.Values)
                ApplyLoadedOverrideIfAny(entry);

            _loaded = true;
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            _loaded = true; // 避免反复刷屏；需要手动 Reload 才会再次尝试读盘
            error = ex.GetType().Name;
            TryLog($"[LuxTuning] Load failed ({FilePath}): {ex}");
            return false;
        }
    }

    private static void EnsureCleanupRegistered()
    {
        if (Interlocked.Exchange(ref _cleanupRegistered, 1) == 1)
            return;

        LuxLifecycle.RegisterCleanup("LuxTuning.Clear", ClearForUnload);
    }

    internal static void ClearForUnload()
    {
        try
        {
            Entries.Clear();
            LoadedOverrides.Clear();
            _filePath = null;
            _loaded = false;
            Interlocked.Exchange(ref _cleanupRegistered, 0);
        }
        catch
        {
        }
    }

    private static void ApplyLoadedOverrideIfAny(Entry entry)
    {
        if (!LoadedOverrides.TryGetValue(entry.Key, out object? value))
            return;

        if (!entry.TrySetFromObject(value, out string? err))
            TryLog($"[LuxTuning] Override ignored: key='{entry.Key}' err='{err}' value='{value}'");
    }

    private static void EnsureDirectoryExists()
    {
        string? dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    private static void TryLog(string message)
    {
        try
        {
            if (ModLoader.TryGetMod("Luxcinder", out Mod? mod))
                mod.Logger.Warn(message);
            else
                Console.WriteLine(message);
        }
        catch
        {
            // ignore
        }
    }

    internal abstract class Entry
    {
        protected Entry(string key, string? note)
        {
            Key = key;
            Note = note;
        }

        public string Key { get; }
        public string? Note { get; protected set; }

        public abstract LuxTuningValueType Type { get; }
        public abstract bool IsDefault { get; }

        public abstract void ResetToDefault();
        public abstract bool TrySetFromObject(object? value, out string? error);
        public abstract void WriteJsonValue(Utf8JsonWriter writer);

        public TagCompound ToTag()
        {
            TagCompound tag = new()
            {
                ["key"] = Key,
                ["type"] = Type.ToString(),
            };

            if (!string.IsNullOrEmpty(Note))
                tag["note"] = Note!;

            WriteTagValues(tag);
            return tag;
        }

        protected abstract void WriteTagValues(TagCompound tag);

        protected static bool TryCoerceNumber(object? value, out double number)
        {
            switch (value)
            {
                case null:
                    number = 0;
                    return false;
                case byte b:
                    number = b;
                    return true;
                case sbyte sb:
                    number = sb;
                    return true;
                case short s:
                    number = s;
                    return true;
                case ushort us:
                    number = us;
                    return true;
                case int i:
                    number = i;
                    return true;
                case uint ui:
                    number = ui;
                    return true;
                case long l:
                    number = l;
                    return true;
                case ulong ul:
                    number = ul;
                    return true;
                case float f:
                    number = f;
                    return true;
                case double d:
                    number = d;
                    return true;
                case decimal m:
                    number = (double)m;
                    return true;
                case string str when double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed):
                    number = parsed;
                    return true;
                default:
                    number = 0;
                    return false;
            }
        }
    }

    internal sealed class FloatEntry : Entry
    {
        public FloatEntry(string key, float defaultValue, float? min, float? max, string? note)
            : base(key, note)
        {
            DefaultValue = defaultValue;
            Value = defaultValue;
            Min = min;
            Max = max;
        }

        public override LuxTuningValueType Type => LuxTuningValueType.Float;
        public float DefaultValue { get; private set; }
        public float Value { get; private set; }
        public float? Min { get; private set; }
        public float? Max { get; private set; }
        public override bool IsDefault => Value.Equals(DefaultValue);

        public void TryUpdateMeta(float defaultValue, float? min, float? max, string? note)
        {
            if (!DefaultValue.Equals(defaultValue) && IsDefault)
            {
                DefaultValue = defaultValue;
                Value = defaultValue;
            }

            Min ??= min;
            Max ??= max;
            Note ??= note;
        }

        public override void ResetToDefault() => Value = DefaultValue;

        public override bool TrySetFromObject(object? value, out string? error)
        {
            if (value is null)
            {
                ResetToDefault();
                error = null;
                return true;
            }

            if (!TryCoerceNumber(value, out double number))
            {
                error = "type_mismatch";
                return false;
            }

            float v = (float)number;
            if (Min.HasValue)
                v = MathF.Max(Min.Value, v);
            if (Max.HasValue)
                v = MathF.Min(Max.Value, v);

            Value = v;
            error = null;
            return true;
        }

        public override void WriteJsonValue(Utf8JsonWriter writer) => writer.WriteNumberValue(Value);

        protected override void WriteTagValues(TagCompound tag)
        {
            tag["value"] = Value;
            tag["default"] = DefaultValue;
            if (Min.HasValue) tag["min"] = Min.Value;
            if (Max.HasValue) tag["max"] = Max.Value;
        }
    }

    internal sealed class IntEntry : Entry
    {
        public IntEntry(string key, int defaultValue, int? min, int? max, string? note)
            : base(key, note)
        {
            DefaultValue = defaultValue;
            Value = defaultValue;
            Min = min;
            Max = max;
        }

        public override LuxTuningValueType Type => LuxTuningValueType.Int;
        public int DefaultValue { get; private set; }
        public int Value { get; private set; }
        public int? Min { get; private set; }
        public int? Max { get; private set; }
        public override bool IsDefault => Value == DefaultValue;

        public void TryUpdateMeta(int defaultValue, int? min, int? max, string? note)
        {
            if (DefaultValue != defaultValue && IsDefault)
            {
                DefaultValue = defaultValue;
                Value = defaultValue;
            }

            Min ??= min;
            Max ??= max;
            Note ??= note;
        }

        public override void ResetToDefault() => Value = DefaultValue;

        public override bool TrySetFromObject(object? value, out string? error)
        {
            if (value is null)
            {
                ResetToDefault();
                error = null;
                return true;
            }

            if (value is bool)
            {
                error = "type_mismatch";
                return false;
            }

            if (value is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return TrySetFromInt(parsed, out error);
            }

            if (!TryCoerceNumber(value, out double number))
            {
                error = "type_mismatch";
                return false;
            }

            int v = (int)Math.Round(number);
            return TrySetFromInt(v, out error);
        }

        private bool TrySetFromInt(int v, out string? error)
        {
            if (Min.HasValue) v = Math.Max(Min.Value, v);
            if (Max.HasValue) v = Math.Min(Max.Value, v);
            Value = v;
            error = null;
            return true;
        }

        public override void WriteJsonValue(Utf8JsonWriter writer) => writer.WriteNumberValue(Value);

        protected override void WriteTagValues(TagCompound tag)
        {
            tag["value"] = Value;
            tag["default"] = DefaultValue;
            if (Min.HasValue) tag["min"] = Min.Value;
            if (Max.HasValue) tag["max"] = Max.Value;
        }
    }

    internal sealed class BoolEntry : Entry
    {
        public BoolEntry(string key, bool defaultValue, string? note)
            : base(key, note)
        {
            DefaultValue = defaultValue;
            Value = defaultValue;
        }

        public override LuxTuningValueType Type => LuxTuningValueType.Bool;
        public bool DefaultValue { get; private set; }
        public bool Value { get; private set; }
        public override bool IsDefault => Value == DefaultValue;

        public void TryUpdateMeta(bool defaultValue, string? note)
        {
            if (DefaultValue != defaultValue && IsDefault)
            {
                DefaultValue = defaultValue;
                Value = defaultValue;
            }

            Note ??= note;
        }

        public override void ResetToDefault() => Value = DefaultValue;

        public override bool TrySetFromObject(object? value, out string? error)
        {
            if (value is null)
            {
                ResetToDefault();
                error = null;
                return true;
            }

            if (value is bool b)
            {
                Value = b;
                error = null;
                return true;
            }

            if (value is string s && bool.TryParse(s, out bool parsed))
            {
                Value = parsed;
                error = null;
                return true;
            }

            error = "type_mismatch";
            return false;
        }

        public override void WriteJsonValue(Utf8JsonWriter writer) => writer.WriteBooleanValue(Value);

        protected override void WriteTagValues(TagCompound tag)
        {
            tag["value"] = Value;
            tag["default"] = DefaultValue;
        }
    }
}

public sealed class TunableFloat
{
    private readonly string _key;
    private readonly float _defaultValue;
    private readonly float? _min;
    private readonly float? _max;
    private readonly string? _note;
    private LuxTuning.FloatEntry? _entry;

    internal TunableFloat(string key, float defaultValue, float? min, float? max, string? note)
    {
        _key = key;
        _defaultValue = defaultValue;
        _min = min;
        _max = max;
        _note = note;
    }

    public string Key => _key;
    public float Value => (_entry ??= LuxTuning.GetOrRegisterFloat(_key, _defaultValue, _min, _max, _note)).Value;
}

public sealed class TunableInt
{
    private readonly string _key;
    private readonly int _defaultValue;
    private readonly int? _min;
    private readonly int? _max;
    private readonly string? _note;
    private LuxTuning.IntEntry? _entry;

    internal TunableInt(string key, int defaultValue, int? min, int? max, string? note)
    {
        _key = key;
        _defaultValue = defaultValue;
        _min = min;
        _max = max;
        _note = note;
    }

    public string Key => _key;
    public int Value => (_entry ??= LuxTuning.GetOrRegisterInt(_key, _defaultValue, _min, _max, _note)).Value;
}

public sealed class TunableBool
{
    private readonly string _key;
    private readonly bool _defaultValue;
    private readonly string? _note;
    private LuxTuning.BoolEntry? _entry;

    internal TunableBool(string key, bool defaultValue, string? note)
    {
        _key = key;
        _defaultValue = defaultValue;
        _note = note;
    }

    public string Key => _key;
    public bool Value => (_entry ??= LuxTuning.GetOrRegisterBool(_key, _defaultValue, _note)).Value;
}
