using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// A storm cloud that hangs where it was summoned and strikes enemies that come below it. Each player has one at a time.
	/// </summary>
	public class MjolnirStormCloud : ModProjectile
	{
		/// <summary>Ten minutes, the same as a Lunar Portal and every other sentry.</summary>
		private const int Lifetime = Projectile.SentryLifeTime;

		private const int StrikeInterval = 30;
		private const int BoltsPerStrike = 2;
		private const float StrikeDepth = 1200f;
		private const float StrikeDamageMultiplier = 0.6f;
		private const float BoltThickness = 1.6f;

		private const int FadeInTime = 30;
		private const int FadeOutTime = 60;
		private const int FrameCount = 4;
		private const int TicksPerFrame = 6;
		private const float FlashTime = 14f;

		// Makes the cloud slightly wider than the area it strikes.
		private const float DrawScale = 0.68f;
		// The middle of the cloud, level with its tips. Bolts start here so that the cloud always hides their tops.
		private static readonly Vector2 UndersideOnSprite = new Vector2(228f, 100f);
		// How many blocks a cloud summoned inside the ground looks upward for open air.
		private const int MaxLift = 40;

		private ref float Age => ref Projectile.localAI[0];
		private ref float LastStrike => ref Projectile.localAI[1];
		private ref float StrikeCount => ref Projectile.localAI[2];

		public override void SetStaticDefaults() {
			Main.projFrames[Type] = FrameCount;
			ProjectileID.Sets.DrawScreenCheckFluff[Type] = 300;
		}

		public override void SetDefaults() {
			// The width is also the width of the area that gets struck.
			Projectile.width = 300;
			Projectile.height = 48;
			Projectile.DamageType = DamageClass.MeleeNoSpeed;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.netImportant = true;
			Projectile.timeLeft = Lifetime;
		}

		/// <summary>Replaces this player's storm cloud with a new one. Run it only for the local player.</summary>
		public static void Summon(Player player, IEntitySource source, Vector2 position, int damage, float knockback) {
			int type = ModContent.ProjectileType<MjolnirStormCloud>();
			foreach (Projectile projectile in Main.ActiveProjectiles) {
				if (projectile.owner == player.whoAmI && projectile.type == type) {
					projectile.Kill();
				}
			}

			for (int i = 0; i < MaxLift && Collision.SolidCollision(position - new Vector2(8f), 16, 16); i++) {
				position.Y -= 16f;
			}
			Projectile.NewProjectile(source, position, Vector2.Zero, type, damage, knockback, player.whoAmI);
		}

		// Only its lightning hurts.
		public override bool? CanDamage() => false;

		public override bool? CanCutTiles() => false;

		public override void AI() {
			if (!Main.player[Projectile.owner].active) {
				Projectile.Kill();
				return;
			}

			if (Age == 0f) {
				SoundEngine.PlaySound(SoundID.Thunder with { Volume = 0.7f }, Projectile.Center);
				SpawnSmoke(40);
			}
			Age++;

			Projectile.frame = (int)(Age / TicksPerFrame) % FrameCount;
			Lighting.AddLight(Projectile.Center, 0.15f, 0.25f, 0.4f);

			if (Age >= FadeInTime && Age >= LastStrike + StrikeInterval) {
				StrikeEnemiesBelow();
			}
		}

		// Runs on every machine so that all players see the flash. Only the owner creates the bolts.
		private void StrikeEnemiesBelow() {
			int bolts = 0;
			foreach (NPC npc in Main.ActiveNPCs) {
				if (bolts == BoltsPerStrike) {
					break;
				}
				if (!npc.CanBeChasedBy(Projectile) || !IsBelow(npc)) {
					continue;
				}

				bolts++;
				if (Projectile.owner == Main.myPlayer) {
					Vector2 from = new Vector2(npc.Center.X, Projectile.Center.Y);
					MjolnirLightning.Strike(Projectile, from, from + new Vector2(0f, StrikeDepth), (int)(Projectile.damage * StrikeDamageMultiplier), BoltThickness);
				}
			}

			// With nobody below, the cloud only rains and is ready to strike at once.
			if (bolts > 0) {
				LastStrike = Age;
				StrikeCount++;
				SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.3f, MaxInstances = 2 }, Projectile.Center);
			}
		}

		private bool IsBelow(NPC npc) {
			return npc.Center.X > Projectile.Left.X && npc.Center.X < Projectile.Right.X
				&& npc.Bottom.Y > Projectile.Center.Y && npc.Top.Y < Projectile.Center.Y + StrikeDepth
				&& Collision.CanHitLine(new Vector2(npc.Center.X, Projectile.Center.Y), 1, 1, npc.position, npc.width, npc.height);
		}

		private void SpawnSmoke(int count) {
			for (int i = 0; i < count; i++) {
				Dust smoke = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Smoke, 0f, 0f, 120, new Color(70, 80, 110), 1.6f);
				smoke.velocity *= 0.6f;
				smoke.noGravity = true;
			}
		}

		public override void OnKill(int timeLeft) => SpawnSmoke(30);

		public override bool PreDraw(ref Color lightColor) {
			Texture2D cloud = TextureAssets.Projectile[Type].Value;
			Rectangle frame = cloud.Frame(1, FrameCount, 0, Projectile.frame);
			Vector2 position = Projectile.Center - Main.screenPosition;
			float opacity = MathHelper.Clamp(Age / FadeInTime, 0f, 1f) * MathHelper.Clamp(Projectile.timeLeft / (float)FadeOutTime, 0f, 1f);
			Color color = Color.Lerp(lightColor, Color.White, 0.5f) * opacity;
			Main.EntitySpriteDraw(cloud, position, frame, color, 0f, UndersideOnSprite, DrawScale, SpriteEffects.None);

			// Each strike also lights up the cloud and the lightning inside it. Mirroring every other one adds variety.
			float flash = StrikeCount == 0f ? 0f : 1f - (Age - LastStrike) / FlashTime;
			if (flash > 0f) {
				Texture2D lightning = ModContent.Request<Texture2D>("Mjolnir/Projectiles/MjolnirStormLightning", AssetRequestMode.ImmediateLoad).Value;
				SpriteEffects effects = StrikeCount % 2 == 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
				Main.EntitySpriteDraw(cloud, position, frame, new Color(60, 120, 150, 0) * (flash * opacity), 0f, UndersideOnSprite, DrawScale, SpriteEffects.None);
				Main.EntitySpriteDraw(lightning, position, null, Color.White * (flash * opacity), 0f, UndersideOnSprite, DrawScale, effects);
			}
			return false;
		}
	}
}
