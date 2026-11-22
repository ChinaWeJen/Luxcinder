using System;
using System.IO;

namespace Luxcinder.Functions.AuthoritySkill;

internal enum RitualPhase : byte { Demonstrating, AwaitingInput, Success, Failure, Cancelled }
internal enum RitualSubmission { Ignored, Correct, Wrong }

/// <summary>Server-owned encounter rules, independent of rendering and Terraria's update hooks.</summary>
internal sealed class RitualSession
{
    internal const int PlayerLimit = 255;
    internal const int IntroTicks = 36;
    internal const int TravelTicks = 13;
    internal const int HoldTicks = 36;
    internal const int CollapseTicks = 11;
    internal const int StepTicks = TravelTicks + HoldTicks + CollapseTicks;
    internal const int ReturnTicks = 24;
    internal const int InputTicks = 900;
    internal const int FeedbackTicks = 24;
    internal const int FailureChargeTicks = 27;
    internal const int PenaltyTick = 63;
    internal const int FailureTicks = 102;
    internal const int SuccessTicks = 48;

    internal int Id { get; }
    internal int BossId { get; }
    internal byte DialogueLine { get; private set; }
    internal LightConnectionArena Arena { get; }
    internal byte[] Sequence { get; }
    internal RitualPhase Phase { get; private set; }
    internal int Tick { get; private set; }
    internal int PhaseTick { get; private set; }
    internal int FailureDamage { get; private set; }
    internal bool PenaltyConsumed { get; private set; }
    internal readonly bool[] Participants = new bool[PlayerLimit];
    internal readonly byte[] Progress = new byte[PlayerLimit];
    internal readonly byte[] Mistakes = new byte[PlayerLimit];
    internal readonly int[] ReadyAt = new int[PlayerLimit];
    internal int DemonstrationTicks => IntroTicks + Sequence.Length * StepTicks + ReturnTicks;
    internal bool Finished => Phase == RitualPhase.Cancelled
        || (Phase == RitualPhase.Success && PhaseTick >= SuccessTicks)
        || (Phase == RitualPhase.Failure && PhaseTick >= FailureTicks);
    internal bool WallsBlockMovement => Phase is RitualPhase.Demonstrating or RitualPhase.AwaitingInput
        || Phase == RitualPhase.Failure && PhaseTick < PenaltyTick;

    internal RitualSession(int id, int bossId, byte[] sequence, LightConnectionArena? arena = null, byte dialogueLine = 0)
    {
        if (id <= 0 || bossId < 0 || !ValidSequence(sequence) || dialogueLine >= 2)
            throw new ArgumentException("Invalid ritual identity or sequence.");
        Id = id;
        BossId = bossId;
        DialogueLine = dialogueLine;
        Arena = arena ?? new LightConnectionArena(0f, 0f, 1120f, 800f);
        if (!Arena.IsValid) throw new ArgumentException("Invalid light connection arena.");
        Sequence = (byte[])sequence.Clone();
    }

    internal static bool ValidSequence(byte[] sequence)
    {
        if (sequence == null || sequence.Length < 4 || sequence.Length > 6)
            return false;
        for (int i = 0; i < sequence.Length; i++)
            if (sequence[i] >= 4 || (i > 0 && sequence[i] == sequence[i - 1]))
                return false;
        return true;
    }

    internal static byte[] CreateSequence(int length, Func<int, int> next, byte[] previous)
    {
        length = Math.Clamp(length, 4, 6);
        byte[] result = new byte[length];
        // Every pillar is introduced once; longer phases can revisit non-adjacent pillars.
        for (int i = 0; i < 4; i++) result[i] = (byte)i;
        for (int i = 3; i > 0; i--)
        {
            int j = next(i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }
        for (int i = 4; i < length; i++)
            result[i] = (byte)((result[i - 1] + 1 + next(3)) % 4);

        bool identical = previous != null && previous.Length == length;
        for (int i = 0; identical && i < length; i++) identical &= result[i] == previous[i];
        if (identical)
            for (int i = 0; i < length; i++) result[i] = (byte)((result[i] + 1) % 4);
        return result;
    }

    internal bool Contains(int player) => (uint)player < PlayerLimit && Participants[player];
    internal bool CanSubmit(int player) => Contains(player) && Phase == RitualPhase.AwaitingInput
        && Progress[player] < Sequence.Length && Tick >= ReadyAt[player];

    internal RitualSubmission Submit(int player, int expectedStep, int slot, int bossLife)
    {
        if (!CanSubmit(player) || expectedStep != Progress[player] || (uint)slot >= 4)
            return RitualSubmission.Ignored;
        if (Sequence[expectedStep] != slot)
        {
            Mistakes[player]++;
            Progress[player] = 0;
            ReadyAt[player] = Tick + FeedbackTicks;
            if (Mistakes[player] >= 2) Fail(bossLife);
            return RitualSubmission.Wrong;
        }
        Progress[player]++;
        ReadyAt[player] = Tick + FeedbackTicks;
        return RitualSubmission.Correct;
    }

    internal void Advance(int bossLife)
    {
        AdvancePresentation();
        bool any = false, solved = false;
        for (int i = 0; i < PlayerLimit; i++)
        {
            if (!Participants[i]) continue;
            any = true;
            solved |= Progress[i] == Sequence.Length && Tick >= ReadyAt[i];
        }
        if (!any) { Cancel(); return; }
        if (Phase != RitualPhase.AwaitingInput) return;
        if (solved) SetPhase(RitualPhase.Success);
        else if (PhaseTick >= InputTicks) Fail(bossLife);
    }

    internal void AdvancePresentation()
    {
        Tick++;
        PhaseTick++;
        if (Phase == RitualPhase.Demonstrating && PhaseTick >= DemonstrationTicks)
            SetPhase(RitualPhase.AwaitingInput);
    }

    internal void Cancel() => SetPhase(RitualPhase.Cancelled);

    private void Fail(int life)
    {
        // The presentation packet carries a bounded token; local damage is based on player maximum life.
        FailureDamage = 30;
        SetPhase(RitualPhase.Failure);
    }

    internal bool ConsumePenalty()
    {
        if (Phase != RitualPhase.Failure || PhaseTick < PenaltyTick || PenaltyConsumed)
            return false;
        PenaltyConsumed = true;
        return true;
    }

    private void SetPhase(RitualPhase phase)
    {
        Phase = phase;
        PhaseTick = 0;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Id); writer.Write((short)BossId); writer.Write((byte)Phase);
        writer.Write(Tick); writer.Write(PhaseTick); writer.Write(FailureDamage); writer.Write(PenaltyConsumed);
        writer.Write(Arena.Left); writer.Write(Arena.Top); writer.Write(Arena.Width); writer.Write(Arena.Height);
        writer.Write((byte)Sequence.Length); writer.Write(Sequence);
        int count = 0;
        for (int i = 0; i < PlayerLimit; i++) if (Participants[i]) count++;
        writer.Write((byte)count);
        for (int i = 0; i < PlayerLimit; i++)
        {
            if (!Participants[i]) continue;
            writer.Write((byte)i); writer.Write(Progress[i]); writer.Write(ReadyAt[i]); writer.Write(Mistakes[i]);
        }
        writer.Write(DialogueLine);
    }

    internal static RitualSession Read(BinaryReader reader)
    {
        int id = reader.ReadInt32(), boss = reader.ReadInt16();
        byte phase = reader.ReadByte();
        int tick = reader.ReadInt32(), phaseTick = reader.ReadInt32(), damage = reader.ReadInt32();
        bool consumed = reader.ReadBoolean();
        var arena = new LightConnectionArena(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        int length = reader.ReadByte();
        if (!arena.IsValid || id <= 0 || boss < 0 || boss >= 200 || phase > (byte)RitualPhase.Cancelled
            || tick < 0 || tick > 100000 || phaseTick < 0 || phaseTick > tick || damage < 0 || length < 4 || length > 6)
            throw new InvalidDataException("Invalid ritual snapshot.");
        byte[] sequence = reader.ReadBytes(length);
        if (!ValidSequence(sequence) || sequence.Length != length)
            throw new InvalidDataException("Invalid ritual route.");
        var result = new RitualSession(id, boss, sequence, arena)
        {
            Phase = (RitualPhase)phase, Tick = tick, PhaseTick = phaseTick,
            FailureDamage = damage, PenaltyConsumed = consumed
        };
        int count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            int player = reader.ReadByte(), progress = reader.ReadByte(), ready = reader.ReadInt32();
            byte mistakes = reader.ReadByte();
            if (player >= PlayerLimit || result.Participants[player] || progress > length || ready < 0 || ready > tick + FeedbackTicks || mistakes > 2)
                throw new InvalidDataException("Invalid ritual participant.");
            result.Participants[player] = true; result.Progress[player] = (byte)progress; result.ReadyAt[player] = ready;
            result.Mistakes[player] = mistakes;
        }
        result.DialogueLine = reader.ReadByte();
        if (result.DialogueLine >= 2) throw new InvalidDataException("Invalid boss dialogue selection.");
        return result;
    }
}
