using System;
using System.IO;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.LockedItems;

public sealed class LuxLockedItemIdentityGlobalItem : GlobalItem
{
    private const string SaveKey = "LuxLockedItemInstanceId";

    public override bool InstancePerEntity => true;

    public string InstanceId { get; private set; }
    internal bool KeepInInventory { get; set; }

    private bool _debugBypassActive;
    private bool _questItemBeforeDebugBypass;

    public override bool AppliesToEntity(Item entity, bool lateInstantiation)
        => lateInstantiation && LuxLockedItem.IsLockable(entity);

    public override void SetDefaults(Item entity)
        => EnsureInstanceId();

    public override GlobalItem Clone(Item from, Item to)
    {
        LuxLockedItemIdentityGlobalItem clone = (LuxLockedItemIdentityGlobalItem)base.Clone(from, to);
        clone.InstanceId = InstanceId;
        clone.KeepInInventory = KeepInInventory;
        clone._debugBypassActive = _debugBypassActive;
        clone._questItemBeforeDebugBypass = _questItemBeforeDebugBypass;
        return clone;
    }

    public override void SaveData(Item item, TagCompound tag)
    {
        EnsureInstanceId();
        tag[SaveKey] = InstanceId;
        if (KeepInInventory)
            tag[nameof(KeepInInventory)] = true;
    }

    public override void LoadData(Item item, TagCompound tag)
    {
        string savedId = tag.GetString(SaveKey);
        InstanceId = string.IsNullOrWhiteSpace(savedId) ? CreateInstanceId() : savedId;
        KeepInInventory = tag.GetBool(nameof(KeepInInventory));
    }

    public override void NetSend(Item item, BinaryWriter writer)
    {
        EnsureInstanceId();
        writer.Write(InstanceId);
    }

    public override void NetReceive(Item item, BinaryReader reader)
    {
        string receivedId = reader.ReadString();
        InstanceId = string.IsNullOrWhiteSpace(receivedId) ? CreateInstanceId() : receivedId;
    }

    internal void SetDebugBypass(Item item, bool enabled)
    {
        if (enabled)
        {
            if (!_debugBypassActive)
            {
                _debugBypassActive = true;
                _questItemBeforeDebugBypass = item.questItem;
            }

            item.questItem = false;
            item.favorited = false;
            return;
        }

        if (!_debugBypassActive)
            return;

        item.questItem = _questItemBeforeDebugBypass;
        _debugBypassActive = false;
    }

    private void EnsureInstanceId()
    {
        if (string.IsNullOrWhiteSpace(InstanceId))
            InstanceId = CreateInstanceId();
    }

    private static string CreateInstanceId() => Guid.NewGuid().ToString("N");
}
