using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Luxcinder.Tools.SourceNavigation;

internal sealed class SourceIndex
{
    private const string Scope = "Content/World/OlympusRange";
    private const string Data = "Documents/Navigation";
    private static readonly Regex Word = new(@"[A-Z]+(?=[A-Z][a-z]|\b)|[A-Z]?[a-z]+|[0-9]+|\p{IsCJKUnifiedIdeographs}+", RegexOptions.CultureInvariant);
    private static readonly Regex Space = new(@"\s+", RegexOptions.CultureInvariant);
    private readonly string _root;
    private readonly Dictionary<string, string> _paths;
    private readonly Dictionary<string, SourceChunk[]> _byPath = new(StringComparer.Ordinal);
    private readonly Lazy<IndexedChunk[]> _wholeFiles;
    private readonly IndexedChunk[] _symbols;
    private readonly Topic[] _topics;

    internal MigrationFile[] Files { get; }
    internal int TopicCount => _topics.Length;

    internal SourceIndex(string root)
    {
        _root = Path.GetFullPath(root);
        string[] sourcePaths = Directory.GetFiles(Absolute(Scope), "*.cs", SearchOption.AllDirectories);
        _paths = sourcePaths.ToDictionary(path => Path.GetFileName(path)!, Relative, StringComparer.OrdinalIgnoreCase);
        Files = ReadRows("olympus-range-files.tsv", 3).Select(row => new MigrationFile(
            ResolveFile(row[0]), $"{Scope}/{row[1]}/{row[0]}")).ToArray();
        if (Files.Length != sourcePaths.Length || Files.Select(file => file.ActualPath).Distinct().Count() != sourcePaths.Length)
            throw new InvalidDataException("The migration table must cover every OlympusRange C# file exactly once.");

        var owners = Files.ToDictionary(file => file.ActualPath, file =>
            Path.GetDirectoryName(file.TargetPath)![(Scope.Length + 1)..].Replace('\\', '/'));
        _topics = ReadRows("olympus-range-topics.tsv", 4).Select(row => new Topic(
            row[0], Split(row[1]), Split(row[2]).Select(ResolveReference).ToArray(),
            Split(row[3]).Select(ResolveReference).ToArray())).ToArray();
        foreach (string path in Files.Select(file => file.ActualPath).Concat(_byPath.Keys).Distinct().ToArray())
        {
            SourceChunk[] chunks = ReadChunks(path);
            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                continue;

            string owner = owners.GetValueOrDefault(path, Path.GetDirectoryName(path)!.Replace('\\', '/'));
            _byPath[path] = chunks.Select(chunk => chunk with { Owner = owner }).ToArray();
        }

        _wholeFiles = new Lazy<IndexedChunk[]>(() => _byPath
            .Where(entry => entry.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(entry =>
            {
                SourceText text = ReadSource(entry.Key);
                string owner = owners.GetValueOrDefault(entry.Key, Path.GetDirectoryName(entry.Key)!.Replace('\\', '/'));
                return new IndexedChunk(new SourceChunk(entry.Key, owner, Path.GetFileNameWithoutExtension(entry.Key),
                    "", "file", 1, text.Lines.Count, text.ToString()));
            }).ToArray());
        _symbols = _byPath.Values.SelectMany(chunks => chunks).Select(chunk => new IndexedChunk(chunk)).ToArray();

        SourceChunk AddOwner(SourceChunk chunk) => _byPath[chunk.Path].First(current =>
            current.Symbol == chunk.Symbol && current.StartLine == chunk.StartLine);
        for (int i = 0; i < _topics.Length; i++)
        {
            Topic topic = _topics[i];
            _topics[i] = topic with
            {
                Entries = topic.Entries.Select(AddOwner).ToArray(),
                Related = topic.Related.Select(AddOwner).ToArray()
            };
        }
    }

    internal void CheckMigration()
    {
        foreach (MigrationFile file in Files)
        {
            if (file.ActualPath != file.TargetPath)
                throw new InvalidDataException($"Unexpected path for {file.ActualPath}. Expected {file.TargetPath}.");
        }
        _ = Queries(technical: false);
        _ = Queries(technical: true);
    }

    internal QueryCase[] Queries(bool technical)
    {
        string file = technical ? "olympus-range-technical-queries.tsv" : "olympus-range-queries.tsv";
        return ReadRows(file, 3).Select(row => new QueryCase(row[0], row[1], ResolveFile(row[2]))).ToArray();
    }

    internal IEnumerable<ExportEntry> Export()
    {
        var topicsByChunk = _topics.SelectMany(topic => topic.Entries.Select(entry => (entry, topic)))
            .ToLookup(item => item.entry, item => item.topic);
        foreach (IndexedChunk item in _symbols)
        {
            Topic[] topics = topicsByChunk[item.Chunk].ToArray();
            var links = topics.SelectMany(topic => topic.Related)
                .Select(chunk => new SourceLink(chunk.Path, chunk.Symbol, chunk.StartLine)).Distinct().ToArray();
            yield return new ExportEntry(item.Chunk, topics.Select(topic => topic.Title).ToArray(),
                topics.SelectMany(topic => topic.Aliases).Distinct().ToArray(), links);
        }
    }

    internal SourceChunk[] SearchWholeFiles(string query, int top)
    {
        HashSet<string> terms = Terms(query);
        return Rank(_wholeFiles.Value, item => 4 * terms.Count(item.NameTerms.Contains) + terms.Count(item.TextTerms.Contains), top);
    }

    internal SearchResult Search(string query, int top)
    {
        query = query.Trim();
        string queryPath = query.Replace('\\', '/');
        SourceChunk[] fileMatches = _byPath
            .Where(entry => entry.Key.Equals(queryPath, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(entry.Key).Equals(queryPath, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .SelectMany(entry => entry.Value.Take(1))
            .Take(top)
            .ToArray();
        if (fileMatches.Length > 0)
        {
            Topic[] fileTopics = _topics.Where(topic => topic.Entries.Any(entry =>
                fileMatches.Any(hit => hit.Path == entry.Path))).ToArray();
            return new SearchResult(fileMatches, fileTopics);
        }

        HashSet<string> terms = Terms(query);
        Topic[] topics = _topics.Select(candidate => (Topic: candidate, Score: candidate.Aliases
                .Where(alias => Matches(query, alias)).Sum(alias => alias.Length)))
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Score)
            .Select(match => match.Topic)
            .ToArray();
        var entryScores = new Dictionary<SourceChunk, int>();
        foreach (Topic topic in topics)
        {
            for (int i = 0; i < topic.Entries.Length; i++)
            {
                SourceChunk entry = topic.Entries[i];
                int score = 28 + topic.Entries.Length - i;
                if (topics.Length > 1 && i == 0)
                    score += 8;
                entryScores[entry] = Math.Max(entryScores.GetValueOrDefault(entry), score);
            }
        }

        SourceChunk[] hits = Rank(_symbols, item =>
        {
            int routeScore = entryScores.GetValueOrDefault(item.Chunk);
            int exact = item.Chunk.Symbol.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                item.Chunk.Symbol.EndsWith("." + query, StringComparison.OrdinalIgnoreCase) ? 80 : 0;
            int name = terms.Count(item.NameTerms.Contains);
            int body = terms.Count(item.TextTerms.Contains);
            return routeScore + exact + 5 * name + body;
        }, top);
        return new SearchResult(hits, topics);
    }

    private static SourceChunk[] Rank(IEnumerable<IndexedChunk> candidates, Func<IndexedChunk, int> score, int top) =>
        candidates.Select(item => (item.Chunk, Score: score(item)))
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Chunk.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Chunk.StartLine)
            .DistinctBy(item => item.Chunk.Path)
            .Take(top)
            .Select(item => item.Chunk)
            .ToArray();

    private SourceChunk ResolveReference(string reference)
    {
        string[] parts = reference.Split('#', 2);
        string path = ResolveFile(parts[0]);
        SourceChunk[] chunks = ReadChunks(path);
        if (parts.Length == 1)
            return chunks.FirstOrDefault() ?? throw new InvalidDataException($"No declarations in {path}.");

        return Array.Find(chunks, chunk => chunk.Symbol == parts[1] ||
            chunk.Symbol.EndsWith("." + parts[1], StringComparison.Ordinal))
            ?? throw new InvalidDataException($"Unknown symbol {reference}.");
    }

    private SourceChunk[] ReadChunks(string path)
    {
        if (_byPath.TryGetValue(path, out SourceChunk[]? cached))
            return cached;

        SourceText source = ReadSource(path);
        string owner = Path.GetDirectoryName(path)!.Replace('\\', '/');
        SourceChunk[] chunks = path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            ? CSharpSyntaxTree.ParseText(source, path: path).GetRoot().DescendantNodes()
                .OfType<MemberDeclarationSyntax>()
                .SelectMany(node => DeclaredNames(node).Select(name => Chunk(path, owner, source, node, name))).ToArray()
            : [new SourceChunk(path, owner, Path.GetFileName(path), "", "resource", 1, source.Lines.Count, source.ToString())];
        _byPath.Add(path, chunks);
        return chunks;
    }

    private static SourceChunk Chunk(string path, string owner, SourceText source, MemberDeclarationSyntax node, string name)
    {
        string scope = string.Join(".", node.Ancestors().Reverse().Select(ancestor => ancestor switch
        {
            BaseNamespaceDeclarationSyntax ns => ns.Name.ToString(),
            BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
            _ => null
        }).OfType<string>());
        string symbol = scope.Length == 0 ? name : $"{scope}.{name}";
        string? declaringType = node is BaseTypeDeclarationSyntax ? symbol
            : node.Ancestors().Any(ancestor => ancestor is BaseTypeDeclarationSyntax) ? scope : null;
        int signatureEnd = node switch
        {
            BaseTypeDeclarationSyntax type when !type.OpenBraceToken.IsMissing && type.OpenBraceToken.RawKind != 0 => type.OpenBraceToken.SpanStart,
            BaseMethodDeclarationSyntax { Body: { } body } => body.SpanStart,
            BaseMethodDeclarationSyntax { ExpressionBody: { } expression } => expression.SpanStart,
            PropertyDeclarationSyntax { AccessorList: { } accessors } => accessors.SpanStart,
            PropertyDeclarationSyntax { ExpressionBody: { } expression } => expression.SpanStart,
            _ => node.Span.End
        };
        int end = node is BaseTypeDeclarationSyntax ? signatureEnd : node.Span.End;
        string signature = Space.Replace(source.ToString(TextSpan.FromBounds(node.SpanStart, signatureEnd)).Trim(), " ");
        return new SourceChunk(path, owner, symbol, signature, node.Kind().ToString(),
            source.Lines.GetLineFromPosition(node.SpanStart).LineNumber + 1,
            source.Lines.GetLineFromPosition(Math.Max(node.SpanStart, end - 1)).LineNumber + 1,
            source.ToString(TextSpan.FromBounds(node.SpanStart, end)).TrimEnd(), declaringType);
    }

    private static IEnumerable<string> DeclaredNames(MemberDeclarationSyntax node) => node switch
    {
        BaseTypeDeclarationSyntax type => [type.Identifier.ValueText],
        DelegateDeclarationSyntax declaration => [declaration.Identifier.ValueText],
        MethodDeclarationSyntax method => [method.Identifier.ValueText],
        ConstructorDeclarationSyntax constructor => [constructor.Identifier.ValueText],
        PropertyDeclarationSyntax property => [property.Identifier.ValueText],
        FieldDeclarationSyntax field => field.Declaration.Variables.Select(variable => variable.Identifier.ValueText),
        EventDeclarationSyntax declaration => [declaration.Identifier.ValueText],
        EventFieldDeclarationSyntax declaration => declaration.Declaration.Variables.Select(variable => variable.Identifier.ValueText),
        IndexerDeclarationSyntax => ["this"],
        EnumMemberDeclarationSyntax member => [member.Identifier.ValueText],
        _ => []
    };

    private SourceText ReadSource(string path) => SourceText.From(File.ReadAllText(Absolute(path)));

    private string ResolveFile(string file)
    {
        if (_paths.TryGetValue(file, out string? path))
            return path;
        string fullPath = Absolute(file);
        string relative = Relative(fullPath);
        if (!File.Exists(fullPath) || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative) ||
            Path.GetExtension(file) is not (".cs" or ".fx" or ".fxh"))
            throw new InvalidDataException($"Unresolved source file: {file}");
        return relative;
    }

    private IEnumerable<string[]> ReadRows(string name, int columns)
    {
        foreach (string line in File.ReadLines(Absolute($"{Data}/{name}")).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] row = line.Split('\t');
            if (row.Length != columns)
                throw new InvalidDataException($"Expected {columns} columns in {name}: {line}");
            yield return row;
        }
    }

    private string Absolute(string path) => Path.GetFullPath(path, _root);
    private string Relative(string path) => Path.GetRelativePath(_root, path).Replace('\\', '/');
    private static string[] Split(string field) => field.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static bool Matches(string query, string alias) => alias.All(character => character <= 127)
        ? Regex.IsMatch(query, $@"(?<![a-z0-9]){Regex.Escape(alias)}(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        : query.Contains(alias, StringComparison.OrdinalIgnoreCase);

    private static HashSet<string> Terms(string value)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in Word.Matches(value))
        {
            string word = match.Value;
            if (word[0] >= '\u4e00' && word[0] <= '\u9fff')
            {
                for (int i = 0; i < word.Length - 1; i++)
                    result.Add(word.Substring(i, 2));
            }
            else if (word.Length > 1)
                result.Add(word);
        }
        return result;
    }

    private sealed record IndexedChunk(SourceChunk Chunk)
    {
        internal HashSet<string> NameTerms { get; } = Terms($"{Path.GetFileNameWithoutExtension(Chunk.Path)} {Chunk.Symbol} {Chunk.Signature}");
        internal HashSet<string> TextTerms { get; } = Terms(Chunk.Text);
    }
}

internal sealed record MigrationFile(string ActualPath, string TargetPath);
internal sealed record Topic(string Title, string[] Aliases, SourceChunk[] Entries, SourceChunk[] Related);
internal sealed record QueryCase(string Id, string Question, string ExpectedPath);
internal sealed record SearchResult(SourceChunk[] Hits, Topic[] Topics);
internal sealed record SourceLink(string Path, string Symbol, int Line);
internal sealed record ExportEntry(SourceChunk Chunk, string[] Topics, string[] Aliases, SourceLink[] Related);
internal sealed record SourceChunk(
    string Path, string Owner, string Symbol, string Signature, string Kind, int StartLine, int EndLine,
    string Text, string? DeclaringType = null);
