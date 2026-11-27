using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent.ItemDropRules;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Luxcinder.Content.Buffs;
using FangBoss=Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang;

int checks=0;
void Check(bool condition,string name) { if (!condition) throw new Exception(name); checks++; }
var npcLoot=new NPCLoot();
new FangBoss().ModifyNPCLoot(npcLoot);
Check(npcLoot.Rules.Count==3 && npcLoot.Rules.OfType<Drop>().Count(rule => rule.Bag)==1,"Expert bag and conditional normal rewards are separate");
Check(npcLoot.Rules.OfType<Drop>().Any(rule => !rule.Bag && rule.Chance==1 &&
    rule.Items.SequenceEqual(new[] { ModContent.ItemType<Lostancientpendant>() })),
    "The quest pendant is guaranteed outside the expert bag");
var normal=npcLoot.Rules.OfType<LeadingConditionRule>().Single().Rules.Cast<Drop>().ToList();
var bag=new FleshSacrificeTreasureChest(); bag.SetDefaults();
var bagLoot=new ItemLoot(); bag.ModifyItemLoot(bagLoot);
Check(bag.Item.expert && bag.Item.consumable && bag.CanRightClick(),"Bag opens in expert and master");
var materials=new[] { ModContent.ItemType<Bloodfang>(),ModContent.ItemType<EvilBlood>(),ModContent.ItemType<FleshCrystal>() };
var equipment=new[] { ModContent.ItemType<BloodfangAxe>(),ModContent.ItemType<BloodiedBoneBow>(),ModContent.ItemType<BloodInvokingBoneStaff>(),ModContent.ItemType<BloodthirstyBlade>(),ModContent.ItemType<WickedBloodDagger>(),ModContent.ItemType<BloodMangledBones>(),ModContent.ItemType<CarnageGloves>() };
foreach (var rules in new[] { normal,bagLoot.Rules.Cast<Drop>().ToList() }) {
    foreach(int material in materials)
        Check(rules.Any(r=>r.Chance==1 && r.Items.SequenceEqual(new[] {material}) && r.Minimum>=10),"Materials cannot roll empty");
    Check(rules.Any(r=>r.Chance==1 && r.Items.Length==5),"Every kill guarantees a weapon");
    Check(equipment.All(id=>rules.Any(r=>r.Items.Contains(id))),"Every equipment item is reachable");
}
Check(bagLoot.Rules.Cast<Drop>().Any(r=>r.Chance==1 && r.Items.Length==2),"Bag guarantees an accessory");
new FleshSacrificeRecipes().AddRecipes();
Check(equipment.All(id=>Recipe.Registered.Any(r=>r.Result==id)),"Recipes cover every equipment drop");
Check(materials.All(id=>Recipe.Registered.Any(r=>r.Ingredients.ContainsKey(id))),"All materials have crafting uses");
Check(Recipe.Registered.All(r=>r.Tile==TileID.Anvils && r.Ingredients.Keys.All(materials.Contains)),"Crafting requires only this boss's materials and a pre-hardmode anvil");

var player=new Player();
new BloodMangledBones().UpdateAccessory(player,false); new CarnageGloves().UpdateAccessory(player,false);
Check(player.statLifeMax2<400 && player.lifeRegen==0 && player.maxMinions==2,"Combined accessories retain a life penalty and no free regeneration");
Check(MathF.Abs(player.Damage-0.06f)<0.0001f,"Combined generic damage stays at six percent");
var staff=new BloodInvokingBoneStaff(); staff.SetDefaults();
Check(staff.Item.mana>0 && staff.Item.noMelee && staff.Item.DamageType==DamageClass.Summon,"Staff spends mana and deals only summon damage");
staff.Shoot(player,new(),Vector2.Zero,Vector2.Zero,staff.Item.shoot,32,2);
Check(player.HasBuff(staff.Item.buffType) && Projectile.LastSpawn.originalDamage==staff.Item.damage,"Summoning maintains buff and unmodified damage baseline");

int buff=ModContent.BuffType<BloodboneFangBuff>();
Terraria.Main.player[0]=player;
BloodboneFang MakeMinion() { var m=new BloodboneFang(); m.SetDefaults(); m.Projectile.Center=Vector2.Zero; player.dead=false;player.active=true;player.Buffs.Add(buff); return m; }
var minion=MakeMinion();
Terraria.Main.npc[0].active=true; Terraria.Main.npc[0].Center=new Vector2(200,0);
Terraria.Main.npc[1].active=true; Terraria.Main.npc[1].Center=new Vector2(400,0);
minion.AI(); Check(minion.Projectile.ai[0]==1 && minion.Projectile.friendly,"Minion selects nearest visible enemy");
player.HasMinionAttackTargetNPC=true;player.MinionAttackTargetNPC=1;
minion.AI(); Check(minion.Projectile.ai[0]==2,"Explicit minion target takes priority");
Collision.Visible=false; minion.AI();
Check(minion.Projectile.ai[0]==0 && !minion.Projectile.friendly,"Blocked enemies are not attacked through walls");
Collision.Visible=true; player.HasMinionAttackTargetNPC=false;
Terraria.Main.npc[0].active=false;Terraria.Main.npc[1].active=false;
minion.Projectile.Center=new Vector2(2000,0);minion.AI();
Check(Vector2.Distance(minion.Projectile.Center,player.Center)<1 && minion.Projectile.netUpdate,"Distant minion teleports home with a network update");
Terraria.Main.myPlayer=1;minion.Projectile.ai[0]=0;Terraria.Main.npc[0].active=true;
minion.AI(); Check(minion.Projectile.ai[0]==0,"Remote clients do not choose targets");Terraria.Main.myPlayer=0;
player.ClearBuff(buff); minion.AI();Check(!minion.Projectile.active,"Dismissing buff immediately dismisses minion");
minion=MakeMinion();player.dead=true;minion.AI();Check(!minion.Projectile.active && !player.HasBuff(buff),"Death clears minion and buff");
player.dead=false;player.Buffs.Add(buff);player.ownedProjectileCounts[ModContent.ProjectileType<BloodboneFang>()]=0;
int buffIndex=0;new BloodboneFangBuff().Update(player,ref buffIndex);
Check(!player.HasBuff(buff) && buffIndex==-1,"Buff expires when its last minion disappears");

var hook=new BloodiedThornDamage();var thorn=new Projectile {type=ProjectileID.SharpTears,DamageType=DamageClass.Magic};
hook.PreAI(thorn);Check(thorn.DamageType==DamageClass.Magic,"Ordinary vanilla thorns keep magic damage");
thorn.ai[2]=BloodiedThornDamage.RangedMarker;hook.PreAI(thorn);
Check(thorn.DamageType==DamageClass.Ranged,"Network marker restores bow thorn ranged damage");

string repo=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
foreach(string locale in new[] { "en-US","zh-Hans" }) {
    string text=File.ReadAllText(Path.Combine(repo,"Localization",locale+".hjson"));
    var json=Hjson.HjsonValue.Parse(text);
    Check(json["Mods"]["Luxcinder"]["Buffs"]["BloodboneFangBuff"]["DisplayName"].ToString().Length>0,"Localized minion buff is reachable");
    Check(json["Mods"]["Luxcinder"]["Items"]["BloodiedBoneBow"]["Tooltip"].ToString().Contains("25%"),"Bow mechanics are localized");
}
Console.WriteLine($"Passed {checks} reward, crafting, accessory, minion, network-marker and localization checks.");
