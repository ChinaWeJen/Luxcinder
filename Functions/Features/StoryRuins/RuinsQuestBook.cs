using System;
using System.IO;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public abstract class RuinsQuestBook : ModItem
{
    internal Guid IssuingWorld { get; private set; }
    internal Guid Issue { get; private set; }
    internal bool AtPortal { get; set; }

    internal void Stamp(Guid world, Guid issue)
    {
        IssuingWorld = world;
        Issue = issue;
    }

    public override bool OnPickup(Player player)
    {
        AtPortal = false;
        return true;
    }

    public override void SaveData(TagCompound tag)
    {
        if (Issue == Guid.Empty)
            return;
        tag["world"] = IssuingWorld.ToString("N");
        tag["issue"] = Issue.ToString("N");
    }

    public override void LoadData(TagCompound tag)
    {
        if (Guid.TryParseExact(tag.GetString("world"), "N", out Guid world) &&
            Guid.TryParseExact(tag.GetString("issue"), "N", out Guid issue))
            Stamp(world, issue);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(IssuingWorld.ToByteArray());
        writer.Write(Issue.ToByteArray());
    }

    public override void NetReceive(BinaryReader reader)
        => Stamp(new Guid(reader.ReadBytes(16)), new Guid(reader.ReadBytes(16)));

    public override void UpdateInventory(Player player)
    {
        if (player.whoAmI == Main.myPlayer && RuinsBookRecoverySystem.IsExpired(this))
            Item.TurnToAir();
    }
}
