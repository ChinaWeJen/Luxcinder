using System.Collections.Generic;

namespace Luxcinder.Editor.Models;

public sealed record TargetGroup(string Name, IReadOnlyList<TargetItem> Items);

