using System;
using System.IO;

namespace Luxcinder.FlowTests;

internal static class RepositoryTestPaths
{
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(directory))
        {
            if (File.Exists(Path.Combine(directory, "tmodproject.json")))
                return directory;

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Failed to locate repo root (tmodproject.json not found).");
    }
}
