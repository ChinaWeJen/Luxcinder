namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public enum RuinsSiteId : byte
{
    AncientRomanGate = 0,
    FateEntrustedStatue = 1,
    SpeechlessSeaRuins = 2,
}

internal static class RuinsSiteIdentity
{
    // These names are shared by blueprint assets and world saves.
    internal static string GetStableName(RuinsSiteId id) => id switch
    {
        RuinsSiteId.AncientRomanGate => nameof(RuinsSiteId.AncientRomanGate),
        RuinsSiteId.FateEntrustedStatue => nameof(RuinsSiteId.FateEntrustedStatue),
        RuinsSiteId.SpeechlessSeaRuins => nameof(RuinsSiteId.SpeechlessSeaRuins),
        _ => throw new System.ArgumentOutOfRangeException(nameof(id)),
    };
}
