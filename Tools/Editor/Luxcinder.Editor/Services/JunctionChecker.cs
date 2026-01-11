using System;
using System.IO;

namespace Luxcinder.Editor.Services;

public static class JunctionChecker
{
    public static bool IsDirectoryLinkTo(string linkPath, string expectedTargetPath)
    {
        try
        {
            if (!Directory.Exists(linkPath))
                return false;

            var di = new DirectoryInfo(linkPath);
            if (!di.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return false;

            FileSystemInfo? resolved = di.ResolveLinkTarget(returnFinalTarget: true);
            if (resolved is not DirectoryInfo resolvedDir)
                return false;

            string actual = Path.GetFullPath(resolvedDir.FullName).TrimEnd(Path.DirectorySeparatorChar);
            string expected = Path.GetFullPath(expectedTargetPath).TrimEnd(Path.DirectorySeparatorChar);
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
