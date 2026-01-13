#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;

namespace Luxcinder.Common;

public static class ContentPathConventions
{
    private const string ContentNamespaceMarker = ".Content.";

    public const string EmbeddedContentRoot = "Content/";

    public static bool TryGetContentRelativeDirectory(
        Type type,
        [NotNullWhen(true)] out string? contentRelativeDirectory,
        out string? error
    )
    {
        contentRelativeDirectory = null;
        error = null;

        if (type == null)
        {
            error = "type is null.";
            return false;
        }

        string? ns = type.Namespace;
        if (string.IsNullOrWhiteSpace(ns))
        {
            error = $"Type namespace is empty: {type.FullName}";
            return false;
        }

        int idx = ns.IndexOf(ContentNamespaceMarker, StringComparison.Ordinal);
        if (idx < 0)
        {
            error = $"Type namespace does not contain '{ContentNamespaceMarker}': {ns}";
            return false;
        }

        string tail = ns[(idx + ContentNamespaceMarker.Length)..].Trim('.');
        if (string.IsNullOrWhiteSpace(tail))
        {
            error = $"Content namespace tail is empty: {ns}";
            return false;
        }

        contentRelativeDirectory = tail.Replace('.', '/');
        return true;
    }

    public static bool TryGetContentRelativePath(
        Type type,
        string fileName,
        [NotNullWhen(true)] out string? contentRelativePath,
        out string? error
    )
    {
        contentRelativePath = null;
        error = null;

        if (string.IsNullOrWhiteSpace(fileName))
        {
            error = "fileName is empty.";
            return false;
        }

        if (!TryGetContentRelativeDirectory(type, out string? dir, out error) || dir == null)
            return false;

        string f = fileName.Replace('\\', '/').TrimStart('/');
        contentRelativePath = $"{dir}/{f}";
        return true;
    }
}

