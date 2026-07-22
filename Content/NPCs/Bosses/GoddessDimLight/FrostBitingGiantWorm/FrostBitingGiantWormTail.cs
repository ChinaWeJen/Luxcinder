namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.FrostBitingGiantWorm;

internal sealed class FrostBitingGiantWormTail : FrostBitingGiantWormBody
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/FrostBitingGiantWorm/FrostBitingGiantWormTail";

    protected override int ContactDamage => 24;
    protected override int SegmentDefense => 0;
    protected override int SegmentHeight => 18;
}
