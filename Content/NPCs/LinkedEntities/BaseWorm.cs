using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.LinkedEntities;

public abstract class BaseWormHead<TBody, TTail> : ModNPC
    where TBody : BaseWormSegment
    where TTail : BaseWormSegment
{
    protected abstract int BodySegmentCount { get; }
    protected abstract int BodyType { get; }
    protected abstract int TailType { get; }

    protected virtual float SegmentSpacingFactor => 0.45f;

    private bool _segmentsSpawned;
    private int _verifyTimer;

    protected abstract bool IsAuthority { get; }

    protected void EnsureSegmentsSpawnedBase()
    {
        if (_segmentsSpawned || !IsAuthority)
            return;

        NPC.realLife = NPC.whoAmI;
        int previous = NPC.whoAmI;
        for (int i = 0; i < BodySegmentCount; i++)
        {
            int idx = SpawnSegment(BodyType, previous, i);
            if (idx < 0)
                break;
            previous = idx;
        }
        SpawnSegment(TailType, previous, BodySegmentCount);
        _segmentsSpawned = true;
        NPC.netUpdate = true;
    }

    protected virtual int SpawnSegment(int type, int previous, int segmentIndex)
    {
        int idx = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y, type, NPC.whoAmI);
        if (idx < 0 || idx >= Main.maxNPCs)
            return -1;
        NPC seg = Main.npc[idx];
        seg.ai[0] = NPC.whoAmI;
        seg.ai[1] = previous;
        seg.ai[2] = segmentIndex;
        seg.realLife = NPC.whoAmI;
        seg.netUpdate = true;
        return idx;
    }

    protected void VerifyChainBase(int expectedTotal, int bodyType, int tailType)
    {
        if (!IsAuthority)
            return;
        if (++_verifyTimer < 30)
            return;
        _verifyTimer = 0;

        NPC[] slots = new NPC[expectedTotal];
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.realLife != NPC.whoAmI)
                continue;
            if (n.type != bodyType && n.type != tailType)
                continue;
            int idx = (int)n.ai[2];
            if (idx >= 0 && idx < expectedTotal)
                slots[idx] = n;
        }

        int firstBroken = -1;
        for (int i = 0; i < expectedTotal; i++)
        {
            NPC s = slots[i];
            if (s == null)
            {
                firstBroken = i;
                break;
            }
            float expectedParent = i == 0 ? NPC.whoAmI : slots[i - 1].whoAmI;
            if (s.ai[1] != expectedParent)
            {
                firstBroken = i;
                break;
            }
        }
        if (firstBroken < 0)
            return;

        NPC previous = firstBroken == 0 ? NPC : slots[firstBroken - 1];
        for (int i = firstBroken; i < expectedTotal; i++)
        {
            if (slots[i] != null && slots[i].active)
            {
                if (slots[i].ai[1] != previous.whoAmI)
                {
                    slots[i].ai[1] = previous.whoAmI;
                    slots[i].netUpdate = true;
                }
                previous = slots[i];
                continue;
            }
            int type = i == expectedTotal - 1 ? tailType : bodyType;
            int segIdx = SpawnSegment(type, previous.whoAmI, i);
            if (segIdx >= 0)
                previous = Main.npc[segIdx];
        }
    }

    protected void ResetChainState()
    {
        _segmentsSpawned = false;
        _verifyTimer = 0;
    }

    public static bool IsValidWormSegment(NPC n, int headId) => n != null && n.active && n.realLife == headId;

    protected static void WriteVector2(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
    protected static Vector2 ReadVector2(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}

public abstract class BaseWormSegment : ModNPC
{
    protected abstract int HeadType { get; }

    protected int HeadId => (int)NPC.ai[0];
    protected int ParentId => (int)NPC.ai[1];
    protected int SegmentIndex => (int)NPC.ai[2];

    protected virtual float SpacingFactor => 0.45f;
    protected virtual bool UseHeadOpacity => true;

    protected bool TryGetChainEntities(out NPC head, out NPC parent)
    {
        head = null;
        parent = null;
        if (HeadId < 0 || HeadId >= Main.maxNPCs || ParentId < 0 || ParentId >= Main.maxNPCs)
            return false;
        head = Main.npc[HeadId];
        parent = Main.npc[ParentId];
        return head != null && head.active && parent != null && parent.active;
    }

    protected virtual void FollowParent(NPC parent)
    {
        Vector2 toParent = parent.Center - NPC.Center;
        float len = toParent.Length();
        Vector2 dir = len > 0.001f ? toParent / len : parent.velocity.SafeNormalize(Vector2.UnitY);
        float spacing = (parent.height + NPC.height) * SpacingFactor;
        NPC.Center = parent.Center - dir * spacing;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = dir.ToRotation() + MathHelper.PiOver2;
    }

    protected virtual void UpdateSegmentFromHead(NPC head) { }

    public override void AI()
    {
        if (!TryGetChainEntities(out NPC head, out NPC parent))
        {
            NPC.active = false;
            return;
        }
        NPC.realLife = HeadId;
        UpdateSegmentFromHead(head);
        FollowParent(parent);
    }
}
