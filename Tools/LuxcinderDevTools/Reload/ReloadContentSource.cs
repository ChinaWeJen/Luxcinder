using System.IO;
using ReLogic.Content.Sources;

namespace LuxcinderDevTools.Reload;

internal sealed class ReloadContentSource : ContentSource
{
    private readonly byte[] _bytes;
    internal ReloadContentSource(string path, byte[] bytes)
    {
        _bytes = bytes;
        SetAssetNames(new[] { path });
    }
    public override Stream OpenStream(string assetName) => new MemoryStream(_bytes, false);
}
