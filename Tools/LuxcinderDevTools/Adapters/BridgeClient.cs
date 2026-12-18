using System.Text.Json;
using Terraria.ModLoader;

namespace LuxcinderDevTools.Adapters;

internal sealed record BridgeReply(bool Ok, string Message, JsonElement Data);

internal static class BridgeClient
{
    internal const string Protocol = "Luxcinder.Dev.v1";
    internal static Mod Target { get; private set; }
    internal static string SourceRoot { get; private set; }
    internal static string Status { get; private set; } = "尚未连接开发桥接";
    internal static bool Connected => Target != null;
    internal static bool SupportsCrossing { get; private set; }

    internal static bool Connect()
    {
        Reset();
        if (!ModLoader.TryGetMod("Luxcinder", out Mod target))
        { Status = "未加载 Luxcinder；面板仍可打开"; return false; }
        try
        {
            if (!TryDecode(target.Call(Protocol, "hello"), out BridgeReply reply))
            {
                Status = "Luxcinder 本体缺少开发桥接；仅重建工具无效，请运行 Development 构建脚本";
                return false;
            }
            if (!reply.Ok || reply.Data.ValueKind != JsonValueKind.Object
                || !reply.Data.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out int value) || value != 1)
            { Status = "Luxcinder 开发桥接版本不兼容，请同时更新本体与工具"; return false; }
            if (!reply.Data.TryGetProperty("capabilities", out var available) || available.ValueKind != JsonValueKind.Array
                || available.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String))
            { Status = "Luxcinder 开发桥接未提供有效能力列表"; return false; }
            string[] capabilities = available.EnumerateArray().Select(x => x.GetString()).ToArray();
            if (!new[] { "resources", "tuning", "aquarius", "source-overrides" }.All(capabilities.Contains))
            { Status = "Luxcinder 开发桥接缺少所需能力，请同时更新本体与工具"; return false; }
            if (!reply.Data.TryGetProperty("sourceRoot", out var source) || source.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(source.GetString()))
            { Status = "Luxcinder 开发桥接未提供本地源码目录"; return false; }
            SourceRoot = source.GetString();
            SupportsCrossing = capabilities.Contains("crossing");
            Target = target;
            Status = "开发桥接 v1 已连接";
            return true;
        }
        catch (Exception ex)
        { Status = "开发桥接连接失败：" + ex.GetBaseException().Message; return false; }
    }

    internal static BridgeReply Send(string command, string payload = null)
    {
        if (!Connected) return new(false, Status, default);
        try
        {
            object result = payload == null ? Target.Call(Protocol, command) : Target.Call(Protocol, command, payload);
            return TryDecode(result, out BridgeReply reply) ? reply : new(false, "Invalid bridge response.", default);
        }
        catch (Exception ex) { return new(false, ex.GetBaseException().Message, default); }
    }

    internal static void Require(string command, string payload = null)
    {
        BridgeReply reply = Send(command, payload);
        if (!reply.Ok) throw new InvalidOperationException(reply.Message);
    }

    internal static bool TryDecode(object value, out BridgeReply reply)
    {
        reply = null;
        if (value is not string json || json.Length > 65536) return false;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("ok", out var ok)
                || ok.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("data", out var data)) return false;
            reply = new(ok.GetBoolean(), message.GetString(), data.Clone());
            return true;
        }
        catch (JsonException) { return false; }
    }

    internal static void Reset() { Target = null; SourceRoot = null; SupportsCrossing = false; Status = "尚未连接开发桥接"; }
}
