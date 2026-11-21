using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private int _trialSerial, _mechanismsSolved, _puzzleFeedback, _ritualRetry;
    private bool _miniResolved, _tridentPrimed;
    private byte _ritualInFlight;
    private Vector2 _tridentSeal;
    private bool _tridentSealActive;
    internal bool HasPrimedTrident => _tridentPrimed;
    internal bool IsGuideRayActive(int serial) => _lockActive && !_miniResolved && serial == _trialSerial;
    internal Vector2 GuideReceiverPosition => LockPillarPosition(_guideReceiver) - new Vector2(0, 44);
    internal void BeginMechanism()
    {
        _trialSerial++; _miniResolved = false;
        NPC.netUpdate = true;
    }
    private void ResolveMechanism(int percent)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _miniResolved || NPC.life <= 0) return;
        _miniResolved = true; _mechanismsSolved++; _puzzleFeedback = 120;
        int damage = AquariusPuzzleRules.MechanismDamage(NPC.life, NPC.lifeMax, _ritualConsumed, percent);
        NPC.life -= damage;
        if (!Main.dedServ && damage > 0) CombatText.NewText(NPC.Hitbox, Color.LightSkyBlue, damage, true);
        NPC.netUpdate = true;
        if (NPC.life <= 0) NPC.checkDead();
    }
    internal bool TryReceiveGuideRay(int serial, int slot, Vector2 from, Vector2 to)
    {
        if (!IsGuideRayActive(serial) || slot != _guideReceiver) return false;
        Vector2 target = GuideReceiverPosition;
        if (!AquariusPuzzleRules.SegmentHits(from, to, target, 46)) return false;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            ResolveMechanism(_tridentPrimed ? 15 : 10);
            _tridentPrimed = false;
            _lockTick = Math.Max(_lockTick, LaserLockRules.ReturnStart(_lockFast));
            NPC.netUpdate = true;
        }
        return true;
    }
    internal void BeginTridentSeal(Player player)
    {
        BeginMechanism();
        _tridentSealActive = true;
        _tridentSeal = player.Center + new Vector2(player.direction * 120, 90);
        int tileX = Math.Clamp((int)(_tridentSeal.X / 16), 10, Main.maxTilesX - 11);
        int y0 = Math.Clamp((int)(player.Bottom.Y / 16), 10, Main.maxTilesY - 11);
        for (int y = y0; y < Math.Min(y0 + 32, Main.maxTilesY - 10); y++)
            if (WorldGen.SolidOrSlopedTile(tileX, y)) { _tridentSeal = new Vector2(tileX * 16 + 8, y * 16); break; }
        NPC.netUpdate = true;
    }
    internal bool TryStrikeSeal(Vector2 from, Vector2 to)
    {
        if (!_tridentSealActive || !AquariusPuzzleRules.SegmentHits(from, to, _tridentSeal, 80)) return false;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            _tridentSealActive = false; _tridentPrimed = true;
            ResolveMechanism(5);
            NPC.netUpdate = true;
        }
        return true;
    }
    internal void FinishTridentSeal() { _tridentSealActive = false; NPC.netUpdate = true; }
    internal void OnRitualResolved(bool success)
    {
        if (_ritualInFlight == 0) return;
        if (success)
        {
            _ritualConsumed |= _ritualInFlight;
            _ritualPending &= (byte)~_ritualInFlight;
            _puzzleFeedback = 120;
        }
        else _ritualRetry = AquariusPuzzleRules.RetryTicks;
        _ritualInFlight = 0;
        ResetFenceInterval();
        NPC.netUpdate = true;
    }
    private void UpdatePuzzleClocks()
    {
        if (_puzzleFeedback > 0) _puzzleFeedback--;
        if (_ritualRetry > 0) _ritualRetry--;
    }
    private void WritePuzzles(BinaryWriter w)
    {
        w.Write(_trialSerial); w.Write(_mechanismsSolved); w.Write(_miniResolved); w.Write(_tridentPrimed);
        w.Write(_puzzleFeedback); w.Write(_ritualRetry); w.Write(_ritualInFlight);
        w.Write(_tridentSealActive); w.Write(_tridentSeal.X); w.Write(_tridentSeal.Y);
        WriteGuide(w); WriteFencePuzzle(w);
    }
    private void ReadPuzzles(BinaryReader r)
    {
        _trialSerial = r.ReadInt32(); _mechanismsSolved = r.ReadInt32(); _miniResolved = r.ReadBoolean(); _tridentPrimed = r.ReadBoolean();
        _puzzleFeedback = r.ReadInt32(); _ritualRetry = r.ReadInt32(); _ritualInFlight = r.ReadByte();
        _tridentSealActive = r.ReadBoolean(); _tridentSeal = new Vector2(r.ReadSingle(), r.ReadSingle());
        ReadGuide(r); ReadFencePuzzle(r);
    }
}
