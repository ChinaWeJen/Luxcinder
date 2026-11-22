using System;
using System.IO;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private const int HitDialogueDuration = 240;
    private const int HitDialogueInterval = 360;
    private int _hitDialogueTicks;
    private int _hitDialogueCooldown;
    private byte _hitDialogueLine;

    public override void ModifyHitByItem(Player player, Item item, ref NPC.HitModifiers modifiers)
        => modifiers.FinalDamage *= 0.05f;

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if ((uint)projectile.owner < Main.maxPlayers && Main.player[projectile.owner].active)
            modifiers.FinalDamage *= 0.05f;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        // HitEffect also runs for synchronized player hits on the server. Ritual damage uses
        // a separate path while the encounter is active and must not trigger this response.
        if (Main.netMode == NetmodeID.MultiplayerClient || NPC.life <= 0 || !CanStartAuthoritySkill
            || _hitDialogueCooldown > 0 || global::Luxcinder.Functions.AuthoritySkill.AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI))
            return;
        _hitDialogueLine = (byte)Main.rand.Next(2);
        _hitDialogueTicks = HitDialogueDuration;
        _hitDialogueCooldown = HitDialogueInterval;
        NPC.netUpdate = true;
    }

    private void UpdateHitDialogue()
    {
        if (_hitDialogueTicks > 0) _hitDialogueTicks--;
        if (_hitDialogueCooldown > 0) _hitDialogueCooldown--;
    }

    internal bool TryGetHitDialogue(out byte line, out float opacity)
    {
        line = _hitDialogueLine;
        opacity = Math.Clamp((HitDialogueDuration - _hitDialogueTicks) / 12f, 0f, 1f)
            * Math.Clamp(_hitDialogueTicks / 18f, 0f, 1f);
        return _hitDialogueTicks > 0 && NPC.life > 0;
    }

    private void WriteHitDialogue(BinaryWriter writer)
    {
        writer.Write(_hitDialogueLine);
        writer.Write((ushort)_hitDialogueTicks);
        writer.Write((ushort)_hitDialogueCooldown);
    }

    private void ReadHitDialogue(BinaryReader reader)
    {
        _hitDialogueLine = reader.ReadByte();
        _hitDialogueTicks = Math.Clamp((int)reader.ReadUInt16(), 0, HitDialogueDuration);
        _hitDialogueCooldown = Math.Clamp((int)reader.ReadUInt16(), 0, HitDialogueInterval);
        if (_hitDialogueLine >= 2) _hitDialogueTicks = 0;
    }
}
