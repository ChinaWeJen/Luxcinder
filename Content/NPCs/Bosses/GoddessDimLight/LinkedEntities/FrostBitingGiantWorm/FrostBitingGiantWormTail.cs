namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed class FrostBitingGiantWormTail : FrostBitingGiantWormBody
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/FrostBitingGiantWormTail";

    protected override int ContactDamage => 24;
    protected override int SegmentDefense => 0;
    protected override int SegmentHeight => FrostBitingGiantWormHead.TailHeight;
    protected override int SegmentWidth => 46;
}
