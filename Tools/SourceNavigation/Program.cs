using System.Text;
using System.Text.Json;

namespace Luxcinder.Tools.SourceNavigation;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (args.Length == 0 || args[0] is "-h" or "--help")
            {
                Console.WriteLine("Run from the Luxcinder repository root.");
                Console.WriteLine("Commands: check | index | benchmark [--technical] | search <query> [--top N] [--related]");
                return args.Length == 0 ? 1 : 0;
            }

            var index = new SourceIndex(Directory.GetCurrentDirectory());
            switch (args[0])
            {
                case "check" when args.Length == 1:
                    index.CheckMigration();
                    Console.WriteLine($"Mapped files: {index.Files.Length}. Verified topics: {index.TopicCount}.");
                    return 0;
                case "index" when args.Length == 1:
                    var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
                    foreach (var entry in index.Export())
                        Console.WriteLine(JsonSerializer.Serialize(entry, json));
                    return 0;
                case "benchmark" when args.Length == 1 || (args.Length == 2 && args[1] == "--technical"):
                    RunBenchmark(index, args.Length == 2);
                    return 0;
                case "search" when args.Length >= 2:
                    return Search(index, args);
                default:
                    throw new ArgumentException("Invalid command. Run with --help for usage.");
            }
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static int Search(SourceIndex index, string[] args)
    {
        int top = 5;
        bool related = false;
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--related")
                related = true;
            else if (args[i] == "--top" && ++i < args.Length && int.TryParse(args[i], out int count) && count > 0)
                top = count;
            else
                throw new ArgumentException("Search options are --top N (positive integer) and --related.");
        }

        SearchResult result = index.Search(args[1], top);
        foreach (SourceChunk hit in result.Hits)
            Console.WriteLine($"{hit.Path}:{hit.StartLine}-{hit.EndLine}  {hit.Symbol}  [{hit.Owner}]");
        if (related)
        {
            foreach (Topic topic in result.Topics)
            {
                Console.WriteLine($"Related to {topic.Title}:");
                foreach (SourceChunk reference in topic.Related)
                    Console.WriteLine($"{reference.Path}:{reference.StartLine}  {reference.Symbol}");
            }
        }

        if (result.Hits.Length != 0)
            return 0;

        Console.WriteLine("No matches.");
        return 1;
    }

    private static void RunBenchmark(SourceIndex index, bool technical)
    {
        const int top = 5;
        int baselineHits = 0;
        int guidedHits = 0;
        var paired = new List<(int BaselineFiles, int GuidedFiles, int BaselineBytes, int GuidedBytes)>();
        Console.WriteLine("case  whole-file  symbol/topic  expected entry");
        QueryCase[] queries = index.Queries(technical);
        foreach (QueryCase query in queries)
        {
            SourceChunk[] baseline = index.SearchWholeFiles(query.Question, top);
            SourceChunk[] guided = index.Search(query.Question, top).Hits;
            int baselinePosition = Array.FindIndex(baseline, hit => hit.Path == query.ExpectedPath);
            int guidedPosition = Array.FindIndex(guided, hit => hit.Path == query.ExpectedPath);
            if (baselinePosition >= 0)
                baselineHits++;
            if (guidedPosition >= 0)
                guidedHits++;
            if (baselinePosition >= 0 && guidedPosition >= 0)
            {
                paired.Add((
                    baselinePosition + 1, guidedPosition + 1,
                    ReadBytes(baseline, baselinePosition), ReadBytes(guided, guidedPosition)));
            }

            static string Rank(int position) => position < 0 ? "miss" : $"#{position + 1}";
            Console.WriteLine($"{query.Id,-5} {Rank(baselinePosition),-11} {Rank(guidedPosition),-13} {query.ExpectedPath}");
        }

        Console.WriteLine($"Top {top} entry-file hits: {baselineHits}/{queries.Length} whole-file, {guidedHits}/{queries.Length} symbol/topic.");
        if (paired.Count > 0)
        {
            Console.WriteLine($"Median through hit ({paired.Count} queries found by both):");
            Console.WriteLine($"  Files opened: {Median(paired.Select(p => p.BaselineFiles))} -> {Median(paired.Select(p => p.GuidedFiles))}");
            Console.WriteLine($"  UTF-8 context bytes: {Median(paired.Select(p => p.BaselineBytes))} -> {Median(paired.Select(p => p.GuidedBytes))}");
        }
    }

    private static int ReadBytes(SourceChunk[] hits, int through) =>
        hits.Take(through + 1).Sum(hit => Encoding.UTF8.GetByteCount(hit.Text));

    private static double Median(IEnumerable<int> values)
    {
        int[] sorted = values.Order().ToArray();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0;
    }
}
