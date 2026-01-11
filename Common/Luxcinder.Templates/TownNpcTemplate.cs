#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Luxcinder.Templates.Flow;

namespace Luxcinder.Templates;

public static class TownNpcTemplate
{
    public const int TargetsVersion = 1;
    public const int BindingVersion = 1;

    public const string TriggerNpcTalk = "npcTalk";
    public const string DefaultPresenter = "npcTalkMux";
    public const string DefaultProfile = "npcTalkMux";

    private const string PlaceholderPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+XU6kAAAAASUVORK5CYII=";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool TryCreateOrUpdate(string repoRoot, string targetId, string displayName, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(repoRoot))
        {
            error = "repoRoot 为空。";
            return false;
        }

        string id = (targetId ?? string.Empty).Trim();
        if (!IsValidCSharpIdentifier(id))
        {
            error = $"TargetId 不合法：{id}（必须是合法 C# 标识符，建议 PascalCase）";
            return false;
        }

        string shown = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();

        try
        {
            EnsureFlowTargets(repoRoot, id, shown, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureNpcBinding(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureNpcScript(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureContentPlaceholders(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            EnsureGeneratedModNpc(repoRoot, id, out error);
            if (!string.IsNullOrWhiteSpace(error))
                return false;

            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static void EnsureFlowTargets(string repoRoot, string id, string displayName, out string? error)
    {
        error = null;

        string path = Path.Combine(repoRoot, "Assets", "Flow", "Api", "flow_targets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        FlowTargetsFile file;
        if (File.Exists(path))
        {
            file = JsonSerializer.Deserialize<FlowTargetsFile>(File.ReadAllText(path, Encoding.UTF8), JsonOptions) ??
                   new FlowTargetsFile();
        }
        else
        {
            file = new FlowTargetsFile { Version = TargetsVersion, Npcs = new List<FlowNpcTarget>() };
        }

        file.Version = TargetsVersion;
        file.Npcs ??= new List<FlowNpcTarget>();

        FlowNpcTarget? existing = file.Npcs.FirstOrDefault(n =>
            string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));

        string defaultPortrait = GetDefaultPortraitPath(id);

        if (existing == null)
        {
            existing = new FlowNpcTarget
            {
                Id = id,
                DisplayName = displayName,
                DefaultPortrait = defaultPortrait,
                DefaultPresenter = DefaultPresenter,
                DefaultProfile = DefaultProfile,
            };
            file.Npcs.Add(existing);
        }
        else
        {
            existing.DisplayName = displayName;
            existing.DefaultPortrait ??= defaultPortrait;
            existing.DefaultPresenter ??= DefaultPresenter;
            existing.DefaultProfile ??= DefaultProfile;
        }

        file.Npcs = file.Npcs
            .OrderBy(n => n.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string json = JsonSerializer.Serialize(file, JsonOptions);
        File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void EnsureNpcBinding(string repoRoot, string id, out string? error)
    {
        error = null;

        string path = Path.Combine(repoRoot, "Assets", "Flow", "Bindings", "NPC", $"{id}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        if (File.Exists(path))
            return;

        var file = new FlowBindingFile
        {
            Version = BindingVersion,
            Target = new FlowBindingTarget { Type = "npc", Id = id },
            Bindings = new List<FlowBinding>
            {
                new()
                {
                    Id = $"{id}.npcTalk",
                    Trigger = new FlowBindingTrigger { Type = TriggerNpcTalk },
                    Entry = new FlowBindingEntry
                    {
                        Script = GetDefaultScriptRelPath(id),
                        Label = TriggerNpcTalk,
                    },
                    Presenter = new FlowBindingPresenter
                    {
                        Type = DefaultPresenter,
                        Profile = DefaultProfile,
                        DefaultPortrait = GetDefaultPortraitPath(id),
                    },
                }
            }
        };

        string json = JsonSerializer.Serialize(file, JsonOptions);
        File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(false));
    }

    private static void EnsureNpcScript(string repoRoot, string id, out string? error)
    {
        error = null;

        string rel = GetDefaultScriptRelPath(id);
        string abs = Path.Combine(repoRoot, "Assets", "Flow", rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);

        if (File.Exists(abs))
            return;

        string textId = $"npc.{id}.greeting";
        string script = $$"""
                        {{TriggerNpcTalk}} {
                          say [{{textId}}] "你好，我是 {{id}}。";
                        }
                        """;

        File.WriteAllText(abs, script.Replace("\r\n", "\n") + "\n", new UTF8Encoding(false));
    }

    private static void EnsureGeneratedModNpc(string repoRoot, string id, out string? error)
    {
        error = null;

        string dir = Path.Combine(repoRoot, "Generated", "NPCs");
        Directory.CreateDirectory(dir);

        string path = Path.Combine(dir, $"{id}.g.cs");
        File.WriteAllText(path, GenerateModNpcCode(id), new UTF8Encoding(false));
    }

    private static void EnsureContentPlaceholders(string repoRoot, string id, out string? error)
    {
        error = null;

        string npcPng = Path.Combine(repoRoot, "Content", "NPCs", "Generated", "TownNPCs", $"{id}.png");
        string portraitPng = Path.Combine(repoRoot, "Content", "NPCs", "Generated", "TownNPCs", $"{id}Portrait.png");

        EnsurePlaceholderPng(npcPng);
        EnsurePlaceholderPng(portraitPng);
    }

    private static void EnsurePlaceholderPng(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
            return;

        byte[] bytes = Convert.FromBase64String(PlaceholderPngBase64);
        File.WriteAllBytes(path, bytes);
    }

    private static string GenerateModNpcCode(string id)
    {
        string texture = GetNpcTexturePath(id);
        const int frameCount = 25;

        return $$"""
                 // <auto-generated />
                 #nullable enable
                 using Luxcinder.Functions.Flow;
                 using Microsoft.Xna.Framework;
                 using Microsoft.Xna.Framework.Graphics;
                 using Terraria;
                 using Terraria.Audio;
                 using Terraria.GameContent;
                 using Terraria.ID;
                 using Terraria.ModLoader;
                 
                 namespace Luxcinder.Generated.NPCs;
                 
                 public sealed class {{id}} : ModNPC
                 {
                     public override string Texture => "{{texture}}";
                 
                     public const string NPCInternalName = "{{id}}";
                 
                     public override void SetStaticDefaults()
                     {
                         Main.npcFrameCount[Type] = {{frameCount}};
                     }
                 
                     public override void SetDefaults()
                     {
                         NPC.width = 40;
                         NPC.height = 70;
                         NPC.aiStyle = NPCAIStyleID.Passive;
                         NPC.damage = 10;
                         NPC.defense = 15;
                         NPC.lifeMax = 250;
                         NPC.HitSound = SoundID.NPCHit1;
                         NPC.DeathSound = SoundID.NPCDeath1;
                         NPC.knockBackResist = 0.5f;
                         NPC.friendly = true;
                         NPC.townNPC = true;
                         NPC.noGravity = false;
                         NPC.noTileCollide = false;
                         NPC.rarity = 1;
                         NPC.value = Item.buyPrice(0, 5, 0, 0);
                     }
                 
                     public override bool CanChat() => true;
                 
                     public override string GetChat()
                     {
                         if (FlowNpcChatRouter.TryStartNpcTalk(Mod, NPC, NPCInternalName))
                             return " ";
                         return "...";
                     }
                 
                     public override void FindFrame(int frameHeight)
                     {
                         NPC.frameCounter++;
                         if (NPC.frameCounter < 6.0)
                             return;
                         NPC.frameCounter = 0.0;
                 
                         if (NPC.ai[1] == 1)
                         {
                             NPC.frame.Y += frameHeight;
                             if (NPC.frame.Y < 1 * frameHeight || NPC.frame.Y >= 10 * frameHeight)
                                 NPC.frame.Y = 1 * frameHeight;
                         }
                         else if (NPC.velocity.Y != 0)
                         {
                             NPC.frame.Y = 0 * frameHeight;
                         }
                         else if (NPC.velocity.X != 0)
                         {
                             NPC.frame.Y += frameHeight;
                             if (NPC.frame.Y >= 24 * frameHeight)
                                 NPC.frame.Y = 11 * frameHeight;
                             else if (NPC.frame.Y < 11 * frameHeight)
                                 NPC.frame.Y = 11 * frameHeight;
                         }
                         else
                         {
                             NPC.frame.Y = 0;
                         }
                     }
                 
                     public override void AI()
                     {
                         if (NPC.velocity.X > 0)
                             NPC.spriteDirection = -1;
                         else if (NPC.velocity.X < 0)
                             NPC.spriteDirection = 1;
                     }
                 
                     public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => true;
                 }
                 """;
    }

    private static string GetDefaultScriptRelPath(string id) =>
        $"Scripts/NPC/{id}/{id}.luxflow";

    private static string GetNpcTexturePath(string id) =>
        $"Luxcinder/Content/NPCs/Generated/TownNPCs/{id}";

    private static string GetDefaultPortraitPath(string id) =>
        $"Luxcinder/Content/NPCs/Generated/TownNPCs/{id}Portrait";

    private static bool IsValidCSharpIdentifier(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return false;

        return Regex.IsMatch(s, @"^[_\p{L}][_\p{L}\p{Nd}]*$");
    }
}

