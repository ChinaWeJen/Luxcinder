using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.BossIntroductions;

public sealed class BossIntroGlobalNPC : GlobalNPC
{
    private BossIntroClock _clock;
    internal BossIntroClock Clock => _clock;
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => lateInstantiation && (entity.boss || entity.ModNPC?.Mod == Mod);

    public override void SetDefaults(NPC npc) => _clock.Reset();

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || npc.IsABestiaryIconDummy
            || (npc.realLife >= 0 && npc.realLife != npc.whoAmI)
            || !BossIntroRegistry.TryGet(npc.type, out _))
            return;
        _clock.Apply(BossIntroSystem.NextToken(), 0);
        npc.netUpdate = true;
    }

    public override void PostAI(NPC npc)
    {
        // A nest resident is visible before the fight. Keep its entrance clock at zero until awakened.
        if (npc.ModNPC is global::Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang fang && fang.IsNestPassive)
            return;
        if (_clock.Token == 0 || !BossIntroRegistry.TryGet(npc.type, out BossIntroProfile profile))
            return;
        int lifetime = BossIntroTimeline.LifetimeTicks(profile.PlaybackRate);
        if (_clock.ElapsedTicks >= lifetime)
            return;
        if (!Main.dedServ && !Main.gameMenu)
            BossIntroSystem.Observe(npc, this, profile);
        _clock.Advance(lifetime);
        if (Main.netMode == NetmodeID.Server && (_clock.ElapsedTicks % 30 == 0 || _clock.ElapsedTicks == lifetime))
            npc.netUpdate = true;
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(_clock.Token != 0);
        if (_clock.Token == 0)
            return;
        binaryWriter.Write(_clock.Token);
        binaryWriter.Write((ushort)_clock.ElapsedTicks);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        if (!bitReader.ReadBit())
            return;
        uint token = binaryReader.ReadUInt32();
        int elapsed = binaryReader.ReadUInt16();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            _clock.Apply(token, elapsed);
    }
}
