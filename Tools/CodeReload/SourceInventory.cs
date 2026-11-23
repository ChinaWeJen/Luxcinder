internal sealed class SourceInventory(string root, HashSet<string> baseline, string extraSources, string replacedSource)
{
    private const string ToolsProject = "Tools/LuxcinderDevTools/";
    private readonly Dictionary<string, DateTime> _buildInputs = BuildInputs(root).ToDictionary(
        path => path, File.GetLastWriteTimeUtc, baseline.Comparer);

    internal bool Includes(string path)
    {
        string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
        if (relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative)) return false;
        string[] parts = relative.Split('/');
        if (parts.Any(part => part.StartsWith('.') || part.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
            part.Equals("obj", StringComparison.OrdinalIgnoreCase))) return false;
        if (relative.StartsWith(ToolsProject, StringComparison.OrdinalIgnoreCase))
            return parts.Length > 2 && !relative.StartsWith(ToolsProject + "Tools/", StringComparison.OrdinalIgnoreCase);
        return parts[0] is not ("Tools" or "Documents" or "设计方案") && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
    }

    internal string FindChanges()
    {
        var changes = new List<string>();
        foreach (string source in EnumerateSources(root, isRoot: true))
            if (Includes(source) && !baseline.Contains(source) && !baseline.Comparer.Equals(source, replacedSource))
                changes.Add("Added: " + Path.GetRelativePath(root, source));
        if (extraSources != null)
            foreach (string source in Directory.GetFiles(extraSources, "*.cs"))
                if (!baseline.Contains(source)) changes.Add("Added: " + Path.GetRelativePath(root, source));
        foreach (string source in baseline)
            if (!File.Exists(source)) changes.Add("Removed: " + Path.GetRelativePath(root, source));
        foreach (string path in BuildInputs(root).Concat(_buildInputs.Keys).Distinct(baseline.Comparer))
            if (File.GetLastWriteTimeUtc(path) != _buildInputs.GetValueOrDefault(path))
                changes.Add("Changed: " + Path.GetRelativePath(root, path));
        changes.Sort(StringComparer.Ordinal);
        return string.Join(Environment.NewLine, changes);
    }

    private static IEnumerable<string> BuildInputs(string root)
    {
        foreach (string name in new[] { "Luxcinder.csproj", "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "build.txt" })
            yield return Path.Combine(root, name);

        string tools = Path.Combine(root, ToolsProject);
        foreach (string path in EnumerateSources(tools, isRoot: false)) yield return path;
        yield return Path.Combine(tools, "LuxcinderDevTools.csproj");
        yield return Path.Combine(tools, "build.txt");
        foreach (string path in Directory.GetFiles(Path.Combine(root, "lib"), "*.dll")) yield return path;
    }

    private static IEnumerable<string> EnumerateSources(string directory, bool isRoot)
    {
        foreach (string path in Directory.GetFiles(directory, "*.cs")) yield return path;
        foreach (string child in Directory.GetDirectories(directory))
        {
            string name = Path.GetFileName(child);
            if (name.StartsWith('.') || name is "bin" or "obj" or "Tools" || (isRoot && name is "Documents" or "设计方案")) continue;
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
            foreach (string path in EnumerateSources(child, isRoot: false)) yield return path;
        }
    }
}
