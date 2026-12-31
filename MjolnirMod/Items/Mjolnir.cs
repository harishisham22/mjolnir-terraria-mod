using Microsoft.Xna.Framework;
using MjolnirMod.Projectiles;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace MjolnirMod.Items
{
	/// <summary>
	/// The item only decides what a click starts. While the hammer is in hand, <see cref="MjolnirHeld"/> tells
	/// taps from holds; once thrown, <see cref="MjolnirThrown"/> takes over until it is recalled.
	/// </summary>
	public class Mjolnir : ModItem
	{
		/// <summary>The sprite keeps the full detail of the reference art, so it is drawn smaller than its texture.</summary>
		public const float DrawScale = 0.65f;

		public override void SetStaticDefaults() {
			// Holding right click keeps trying to use the item, so a recall flows straight into the lightning cone.
			ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
		}

		public override void SetDefaults() {
			Item.width = 48;
			Item.height = 48;
			Item.scale = DrawScale;

			Item.damage = 160;
			Item.knockBack = 8f;
			Item.crit = 6;
			Item.DamageType = DamageClass.MeleeNoSpeed;

			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useTime = 16;
			Item.useAnimation = 16;
			Item.channel = true;
			Item.noMelee = true;
			Item.noUseGraphic = true;
			Item.shoot = ModContent.ProjectileType<MjolnirHeld>();
			Item.shootSpeed = MjolnirThrown.Speed;

			Item.rare = ItemRarityID.Red;
			Item.value = Item.sellPrice(gold: 15);
		}

		// Hidden-graphic items are not treated as melee weapons by default, which would block melee modifiers.
		public override bool MeleePrefix() => true;

		public override bool AltFunctionUse(Player player) => true;

		public override bool CanUseItem(Player player) {
			if (player.ownedProjectileCounts[ModContent.ProjectileType<MjolnirHeld>()] > 0) {
				return false;
			}

			if (player.ownedProjectileCounts[ModContent.ProjectileType<MjolnirThrown>()] == 0) {
				return true;
			}

			// The hammer is away: right click calls it back and nothing else works until it returns.
			if (player.altFunctionUse == 2 && player.whoAmI == Main.myPlayer) {
				MjolnirThrown.Recall(player);
			}

			return false;
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback) {
			float button = player.altFunctionUse == 2 ? MjolnirHeld.RightButton : MjolnirHeld.LeftButton;
			Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, button);
			return false;
		}

		public override void AddRecipes() {
			CreateRecipe()
				.AddIngredient(ItemID.PaladinsHammer)
				.AddIngredient(ItemID.FragmentSolar, 10)
				.AddIngredient(ItemID.LunarBar, 12)
				.AddTile(TileID.LunarCraftingStation)
				.Register();
		}
	}
}
