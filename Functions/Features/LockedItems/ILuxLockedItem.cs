namespace Luxcinder.Functions.Features.LockedItems;

public interface ILuxLockedItem
{
    bool IsLocked => true;

    bool CanTakeFromWorldChest => false;

    bool CanEquipInMiscSlot(int slot) => false;
}
