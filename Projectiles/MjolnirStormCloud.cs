using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// A storm cloud that hangs where it was summoned and strikes the ground below it. Each player has one at a time.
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
		private const int TicksPerFrame = 12;
		// How many blocks a cloud summoned inside the ground looks upward for open air.
		private const int MaxLift = 40;

		private ref float Age => ref Projectile.localAI[0];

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
			if (Main.rand.NextBool(3)) {
				Dust rain = Dust.NewDustDirect(Projectile.BottomLeft - new Vector2(0f, 12f), Projectile.width, 4, DustID.Rain);
				rain.velocity = new Vector2(0f, 6f);
			}
			Lighting.AddLight(Projectile.Center, 0.15f, 0.25f, 0.4f);

			if (Age % StrikeInterval == 0f) {
				if (Age % (StrikeInterval * 2) == 0f) {
					SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.25f, MaxInstances = 2 }, Projectile.Center);
				}
				if (Projectile.owner == Main.myPlayer) {
					StrikeBelow();
				}
			}
		}

		private void StrikeBelow() {
			int damage = (int)(Projectile.damage * StrikeDamageMultiplier);
			int bolts = 0;
			foreach (NPC npc in Main.ActiveNPCs) {
				if (bolts == BoltsPerStrike) {
					break;
				}
				if (npc.CanBeChasedBy(Projectile) && IsBelow(npc)) {
					StrikeAt(npc.Center.X, damage);
					bolts++;
				}
			}
			for (; bolts < BoltsPerStrike; bolts++) {
				StrikeAt(Main.rand.NextFloat(Projectile.Left.X, Projectile.Right.X), damage);
			}
		}

		private bool IsBelow(NPC npc) {
			return npc.Center.X > Projectile.Left.X && npc.Center.X < Projectile.Right.X
				&& npc.Bottom.Y > Projectile.Center.Y && npc.Top.Y < Projectile.Center.Y + StrikeDepth
				&& Collision.CanHitLine(new Vector2(npc.Center.X, Projectile.Center.Y), 1, 1, npc.position, npc.width, npc.height);
		}

		private void StrikeAt(float x, int damage) {
			Vector2 from = new Vector2(x, Projectile.Center.Y);
			MjolnirLightning.Strike(Projectile, from, from + new Vector2(0f, StrikeDepth), damage, BoltThickness);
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
			Texture2D texture = TextureAssets.Projectile[Type].Value;
			float opacity = MathHelper.Clamp(Age / FadeInTime, 0f, 1f) * MathHelper.Clamp(Projectile.timeLeft / (float)FadeOutTime, 0f, 1f);
			Color color = Color.Lerp(lightColor, Color.White, 0.5f) * opacity;
			// The cloud lights up from inside with each strike.
			float flash = 1f - MathHelper.Clamp(Age % StrikeInterval / 10f, 0f, 1f);
			Color flashColor = new Color(90, 150, 220, 0) * (flash * 0.6f * opacity);

			// Overlapping puffs that drift apart and together make one wide cloud.
			DrawPuff(texture, new Vector2(-80f, -4f), 0.95f, 0, color.MultiplyRGB(new Color(170, 175, 195)), flashColor);
			DrawPuff(texture, new Vector2(80f, -6f), 0.95f, 2, color.MultiplyRGB(new Color(170, 175, 195)), flashColor);
			DrawPuff(texture, new Vector2(0f, 2f), 1.2f, 1, color, flashColor);
			return false;
		}

		private void DrawPuff(Texture2D texture, Vector2 offset, float scale, int frameOffset, Color color, Color flashColor) {
			Rectangle frame = texture.Frame(1, FrameCount, 0, (Projectile.frame + frameOffset) % FrameCount);
			offset.X += MathF.Sin(Age * 0.02f + frameOffset * 2f) * 6f;
			Vector2 position = Projectile.Center + offset - Main.screenPosition;
			SpriteEffects effects = frameOffset == 2 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
			Main.EntitySpriteDraw(texture, position, frame, color, 0f, frame.Size() / 2f, scale, effects);
			Main.EntitySpriteDraw(texture, position, frame, flashColor, 0f, frame.Size() / 2f, scale, effects);
		}
	}
}
