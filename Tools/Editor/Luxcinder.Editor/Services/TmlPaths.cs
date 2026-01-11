using System;
using System.IO;

namespace Luxcinder.Editor.Services;

public static class TmlPaths
{
    public static string GetDefaultTmlSavePath()
    {
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Path.Combine(docs, "My Games", "Terraria", "tModLoader");
    }
}

