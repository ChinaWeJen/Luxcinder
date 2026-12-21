using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Features.LockedItems;
using SubworldLibrary;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyagePlayer
{
    private const float BoatLossDistance = 120 * 16f;
    private const int BoatRecoveryHoldTicks = 45;
    private const string DeployedBoatKey = "olympusDeployedBoat";
    private const string LostBoatItemKey = "olympusLostBoatItem";
    private const string StowedBoatKey = "olympusBoatStowed";

    private string _deployedBoatId;
    private Item _lostBoatItem;
    private bool _boatStowed;
    private bool _needsBoatMooring;
    private float? _parkedMainlandWaterline;
    private int _boatRecoveryHold;

    internal float? ParkedWaterline => _parkedMainlandWaterline;
    internal float BoatRecoveryProgress => _boatRecoveryHold / (float)BoatRecoveryHoldTicks;
    internal bool CanBoardParkedBoat => _lostBoatItem == null &&
        (InVoyageWorld || IsDeployedItem(Player.miscEquips[OlympusBoatItem.MountSlot]));

    private void SaveBoatRecovery(TagCompound tag)
    {
        if (_deployedBoatId != null && (_needsBoatMooring || _lostBoatItem != null))
            tag[DeployedBoatKey] = _deployedBoatId;
        if (_lostBoatItem != null) tag[LostBoatItemKey] = ItemIO.Save(_lostBoatItem);
        if (_boatStowed) tag[StowedBoatKey] = true;
    }

    private void LoadBoatRecovery(TagCompound tag)
    {
        _deployedBoatId = tag.ContainsKey(DeployedBoatKey) ? tag.GetString(DeployedBoatKey) : null;
        _lostBoatItem = tag.TryGet(LostBoatItemKey, out TagCompound lost) ? ItemIO.Load(lost) : null;
        _boatStowed = tag.GetBool(StowedBoatKey);
    }

    private void TrackDeployedBoat()
    {
        if (!IsLocal) return;

        if (_deployedBoatId == null)
        {
            Item equipped = Player.miscEquips[OlympusBoatItem.MountSlot];
            if (equipped.ModItem is OlympusBoatItem)
                LuxLockedItem.TryGetInstanceId(equipped, out _deployedBoatId);
            else
            {
                foreach (Item item in Player.inventory)
                    if (item.ModItem is OlympusBoatItem && LuxLockedItem.TryGetInstanceId(item, out _deployedBoatId))
                        break;
            }
        }

        _needsBoatMooring = false;
        _boatStowed = false;
    }

    private void ParkBoat(float x, int direction, float? mainlandWaterline = null)
    {
        _parkedHull.Reset(Vector2.Zero);
        _parkedHullWasSampled = false;
        _parkedBoatX = x;
        _parkedBoatDirection = direction;
        _parkedMainlandWaterline = mainlandWaterline;
    }

    private void ClearParkedBoat()
    {
        _parkedHull.Reset(Vector2.Zero);
        _parkedHullWasSampled = false;
        _parkedBoatX = null;
        _parkedMainlandWaterline = null;
        _boatRecoveryHold = 0;
    }

    private void UpdateBoatMooring()
    {
        if (!_needsBoatMooring || AtHelm || Player.dead || GetInstance<OlympusVoyage>().Sailing) return;
        if (Main.netMode == NetmodeID.MultiplayerClient && SubworldSystem.Current == null && RecoverablePassage != 0)
            return;

        if (OlympusIsland.At(Player.Center.X))
            ParkBoat(OlympusIsland.MooredBoatX, 1);
        else if (OlympusDarkSea.At(Player.Center.X))
        {
            float x = OlympusDarkSeaRuinPlayerCollision.FindParkedBoatX(Player.Center.X, Player.width, null);
            ParkBoat(x, Player.direction);
        }
        else if (SubworldSystem.Current == null)
        {
            Vector2 berth = OlympusMainlandSea.FindRecoveryBerth(Player);
            ParkBoat(berth.X, berth.X > Main.maxTilesX * 8f ? -1 : 1, berth.Y);
        }
        else return;

        _needsBoatMooring = false;
    }

    private bool IsDeployedItem(Item item) => _deployedBoatId != null && item?.ModItem is OlympusBoatItem &&
        LuxLockedItem.TryGetInstanceId(item, out string id) && id == _deployedBoatId;

    private void UpdateBoatSeparation()
    {
        if (_deployedBoatId == null || _lostBoatItem != null || AtHelm ||
            !TryGetBoatMapPosition(out Vector2 position) ||
            Vector2.DistanceSquared(Player.Center, position) <= BoatLossDistance * BoatLossDistance)
            return;

        // Inventory slot 58 can mirror the cursor. Remove both references to the same instance.
        if (IsDeployedItem(Main.mouseItem))
        {
            _lostBoatItem = Main.mouseItem;
            Main.mouseItem = new Item();
        }
        RemoveDeployedItem(Player.inventory, PlayerItemSlotID.Inventory0);
        RemoveDeployedItem(Player.miscEquips, PlayerItemSlotID.Misc0);
        Item baggedBoat = Player.GetModPlayer<LuxLockedItemPlayer>().TakeRelic(IsDeployedItem);
        _lostBoatItem ??= baggedBoat;
        if (_lostBoatItem != null) Recipe.FindRecipes();
    }

    private void RemoveDeployedItem(Item[] items, int firstSyncSlot)
    {
        for (int slot = 0; slot < items.Length; slot++)
        {
            if (!IsDeployedItem(items[slot])) continue;

            _lostBoatItem ??= items[slot];
            items[slot] = new Item();
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: firstSyncSlot + slot);
        }
    }

    internal bool TryGetBoatMapPosition(out Vector2 position)
    {
        position = default;
        if (Player.dead || !Player.active || GetInstance<OlympusVoyage>().Sailing) return false;

        if (AtHelm)
            position = Player.Bottom;
        else if (TryGetEjectedBoat(out var pose))
            position = pose.Settled ? new Vector2(pose.Deck.X, OlympusVoyageBoat.DeckWorldY(pose.Deck.X)) : pose.Deck;
        else if (TryGetParkedBoat(out float x, out _))
            position = ParkedHullPose(x).Deck;
        else return false;

        return true;
    }

    internal bool TryGetRecoverableBoat(out Vector2 deck)
    {
        deck = default;
        return _deployedBoatId != null && !AtHelm && TryGetBoardingDeck(out deck, out _);
    }

    private bool HoveringRecoverableBoat() => TryGetRecoverableBoat(out Vector2 deck) &&
        BoatMount.Instance.HoveringHull(deck, OlympusVoyageBoat.RollAt(deck.X, 0f));

    private void UpdateBoatClick(bool right, bool canInteract)
    {
        if (!right)
        {
            if (_boatRecoveryHold > 0 && _boatRecoveryHold < BoatRecoveryHoldTicks && canInteract)
                InteractWithBoat();
            _boatRecoveryHold = 0;
            _consumeBoatClick = false;
        }
        else if (!_rightHeld && canInteract)
        {
            if (HoveringRecoverableBoat())
            {
                _boatRecoveryHold = 1;
                _consumeBoatClick = true;
            }
            else
                _consumeBoatClick = InteractWithBoat();
        }
        else if (_boatRecoveryHold > 0 && _boatRecoveryHold < BoatRecoveryHoldTicks)
        {
            if (!canInteract || !HoveringRecoverableBoat())
                _boatRecoveryHold = 0;
            else if (++_boatRecoveryHold == BoatRecoveryHoldTicks)
                RecoverBoat();
        }
        _rightHeld = right;
    }

    private void RecoverBoat()
    {
        if (_lostBoatItem != null && !Player.GetModPlayer<LuxLockedItemPlayer>().TryReceiveLockedItem(_lostBoatItem))
        {
            Main.NewText(Language.GetTextValue("Mods.Luxcinder.OlympusVoyage.BoatInventoryFull"), Color.LightSkyBlue);
            return;
        }

        _lostBoatItem = null;
        _deployedBoatId = null;
        _boatStowed = true;
        ResetBoat();
    }
}
