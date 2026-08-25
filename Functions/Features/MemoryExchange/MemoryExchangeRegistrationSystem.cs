using Luxcinder.Content.Items.Mission;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.MemoryExchange;

public sealed class MemoryExchangeRegistrationSystem : ModSystem
{
    public override void PostSetupContent()
    {
        MemoryExchangeRegistry.Register(new MemoryExchangeDefinition(
            MemoryExchangeIds.HopeOfThePeople,
            new[]
            {
                ModContent.ItemType<StrangeStone>(),
                ModContent.ItemType<Lostancientpendant>(),
                ModContent.ItemType<Vowrose>(),
            },
            ModContent.ItemType<Storyfragments>(),
            1,
            "Mods.Luxcinder.MemoryTablet.Exchanges.HopeOfThePeople.Title",
            "Mods.Luxcinder.MemoryTablet.Exchanges.HopeOfThePeople.Description",
            player => true));
    }

    public override void Unload() => MemoryExchangeRegistry.Clear();
}
