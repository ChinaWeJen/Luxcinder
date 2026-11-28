using System.IO;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_rangedAttackSyncId);
        writer.Write(_rangedAttackWasDecayed);
        writer.Write(_laserOutroTicks);
        writer.Write(_staticLaserInitialized);
        writer.Write((byte)_staticLaserState);
        writer.Write(_staticLaserTimer);
        writer.Write((byte)_staticLaserMode);
        writer.Write(_twoFrontsDirectionPromptSerial);
        writer.Write(_twoFrontsDirectionPromptSign);
        writer.Write(_specialLaserActive);
        writer.Write(_directorPhaseSerial);
        writer.Write((byte)_combatPhase);
        // 觉醒演出进度：中途加入的客户端要能接着演，而不是从第 0 帧重放（北巷子侧改动）
        writer.Write((ushort)_awakeningTicks);
        writer.Write(_deathSequenceStarted);
        writer.Write(_deathSequenceTimer);
        writer.Write(_deathEyesDetached);
        writer.Write(_mandalaRecoilStart);
        writer.Write(_mandalaRecoilDir);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int syncId = reader.ReadInt32();
        bool wasDecayed = reader.ReadBoolean();
        _laserOutroTicks = reader.ReadInt32();
        _staticLaserInitialized = reader.ReadBoolean();
        _staticLaserState = (StaticLaserState)reader.ReadByte();
        _staticLaserTimer = reader.ReadInt32();
        _staticLaserMode = reader.ReadByte();
        _twoFrontsDirectionPromptSerial = reader.ReadInt32();
        _twoFrontsDirectionPromptSign = reader.ReadSByte();
        _specialLaserActive = reader.ReadBoolean();
        _directorPhaseSerial = reader.ReadInt32();
        _combatPhase = reader.ReadByte();
        int awakeningTick = reader.ReadUInt16();
        bool deathSequenceStarted = reader.ReadBoolean();
        int deathSequenceTimer = reader.ReadInt32();
        bool deathEyesDetached = reader.ReadBoolean();
        int mandalaRecoilStart = reader.ReadInt32();
        sbyte mandalaRecoilDir = reader.ReadSByte();
        bool deathSequenceJustStarted = deathSequenceStarted && !_deathSequenceStarted;
        _deathSequenceStarted = deathSequenceStarted;
        _deathSequenceTimer = deathSequenceTimer;
        _deathEyesDetached = deathEyesDetached;
        _mandalaRecoilStart = mandalaRecoilStart;
        _mandalaRecoilDir = mandalaRecoilDir;
        _rangedAttackSyncId = syncId;
        _rangedAttackWasDecayed = wasDecayed;

        if (Main.netMode == NetmodeID.MultiplayerClient && (NucleusPhase)_combatPhase != NucleusPhase.LairSeparation)
            ReceiveAwakeningProgress(awakeningTick);

        if (deathSequenceJustStarted)
        {
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.DeathSound = null;
            StopBossAudio();
            ShowDeathDialogue();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(NightmaresNucleusSounds.Death, NPC.Center);
                Content.Effects.ScreenShakeSystem.ShakeAt(NPC.Center, 3.5f, 1800f);
            }
        }

        if (Main.netMode == NetmodeID.MultiplayerClient
            && _twoFrontsDirectionPromptSerial != _lastTwoFrontsDirectionPromptSerial)
        {
            _lastTwoFrontsDirectionPromptSerial = _twoFrontsDirectionPromptSerial;
            ShowTwoFrontsDirectionPrompt();
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && _rangedAttackSyncId != _lastRangedAttackSyncId)
        {
            _lastRangedAttackSyncId = _rangedAttackSyncId;
            if (_rangedAttackWasDecayed)
                StartPupilFullAnimation();
            else
                StartPupilSnipeAnimation();
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && _directorPhaseSerial != _lastDirectorPhaseSerial)
        {
            _lastDirectorPhaseSerial = _directorPhaseSerial;
            ShowDirectorPhaseName((NucleusPhase)_combatPhase);
            if ((NucleusPhase)_combatPhase == NucleusPhase.SecondPhase)
            {
                StartFinalTransitionVisual();
                PlaySecondPhasePresentation();
            }
        }
    }
}
