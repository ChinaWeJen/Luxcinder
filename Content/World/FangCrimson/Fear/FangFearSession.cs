using System;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.FangCrimson.Fear;

internal sealed class FangFearSession
{
    internal string Id = Guid.NewGuid().ToString("N");
    internal string ParentWorld = "";
    internal Vector2 ReturnCenter;
    internal int Life, MaximumLife, Seed;
    internal bool Preview, Won, Died, RewardIssued;
    internal int ExitLife, ExitMana, RespawnTicks;
    internal bool Valid => Guid.TryParseExact(Id, "N", out _) && Guid.TryParse(ParentWorld, out _) &&
        FangPursuitRules.ValidPosition(ReturnCenter) && Life > 0 && MaximumLife >= Life && MaximumLife <= 50_000_000;
    internal TagCompound Save() => new() {
        ["id"] = Id, ["world"] = ParentWorld, ["x"] = ReturnCenter.X, ["y"] = ReturnCenter.Y,
        ["life"] = Life, ["maximum"] = MaximumLife, ["seed"] = Seed,
        ["preview"] = Preview, ["won"] = Won, ["died"] = Died, ["issued"] = RewardIssued,
        ["exitLife"] = ExitLife, ["exitMana"] = ExitMana, ["respawn"] = RespawnTicks
    };
    internal static FangFearSession Load(TagCompound tag)
    {
        var result = new FangFearSession {
            Id = tag.GetString("id"), ParentWorld = tag.GetString("world"),
            ReturnCenter = new Vector2(tag.GetFloat("x"), tag.GetFloat("y")),
            Life = tag.GetInt("life"), MaximumLife = tag.GetInt("maximum"), Seed = tag.GetInt("seed"),
            Preview = tag.GetBool("preview"), Won = tag.GetBool("won"), Died = tag.GetBool("died"),
            RewardIssued = tag.GetBool("issued"), ExitLife = tag.GetInt("exitLife"),
            ExitMana = tag.GetInt("exitMana"), RespawnTicks = tag.GetInt("respawn")
        };
        return result.Valid ? result : null;
    }
}
