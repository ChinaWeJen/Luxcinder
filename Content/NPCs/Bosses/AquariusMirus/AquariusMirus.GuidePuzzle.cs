using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private int _guideReceiver;
    private readonly Vector2[] _guideNodes = new Vector2[4];
    private void PlanGuide(Player player)
    {
        BeginMechanism();
        _guideReceiver = Main.rand.Next(4);
        float side = NPC.Center.X < player.Center.X ? -1 : 1;
        if (player.Center.X < 560) side = 1;
        else if (player.Center.X > Main.maxTilesX * 16 - 560) side = -1;
        int index = 0;
        for (int slot = 0; slot < 4; slot++)
            if (slot == _guideReceiver) _guideNodes[slot] = player.Center + new Vector2(-side * 80, -72);
            else
            {
                _guideNodes[slot] = player.Center + new Vector2(side * (340 + index * 32), -240 + index * 65);
                _lockOrder[index++] = slot;
            }
        _lockOrder[3] = _lockOrder[0];
        for (int slot = 0; slot < 4; slot++)
            _guideNodes[slot] = Vector2.Clamp(_guideNodes[slot], new Vector2(64), new Vector2(Main.maxTilesX * 16 - 64, Main.maxTilesY * 16 - 64));
    }
    private Vector2 GuidePillarPosition(int slot)
    {
        Vector2 destination = _guideNodes[slot] + new Vector2(0, 44);
        if (_lockTick < LaserLockRules.LaunchEnd)
            return Vector2.Lerp(_lockPillarFrom[slot], destination,
                SideLaserRules.Smooth((_lockTick - LaserLockRules.ChargeEnd) / (float)(LaserLockRules.LaunchEnd - LaserLockRules.ChargeEnd)));
        float t = SideLaserRules.Smooth((_lockTick - LaserLockRules.ReturnStart(_lockFast)) / (float)LaserLockRules.ReturnTicks);
        return Vector2.Lerp(destination, _lockOrigin + FloatingStonePillar.GetFormationOffset(slot), t);
    }
    private void WriteGuide(BinaryWriter w)
    { w.Write(_guideReceiver); for (int i = 0; i < 4; i++) { w.Write(_guideNodes[i].X); w.Write(_guideNodes[i].Y); } }
    private void ReadGuide(BinaryReader r)
    { _guideReceiver = r.ReadInt32(); for (int i = 0; i < 4; i++) _guideNodes[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
}
