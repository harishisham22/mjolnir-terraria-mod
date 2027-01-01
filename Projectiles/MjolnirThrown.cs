using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mjolnir.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// Mjolnir after it is thrown. It flies straight through enemies, stops at the first block or at the edge of the
	/// screen, and keeps striking with lightning there until it is recalled.
	/// </summary>
	public class MjolnirThrown : ModProjectile
	{
		/// <summary>Speed per update. The hammer updates twice per tick, so it covers double this each tick.</summary>
		public const float Speed = 13f;

		private const float ReturnSpeed = 18f;
		private const float CatchDistance = 32f;
		private const float ScreenEdgeMargin = 28f;
		// Safety limits, for very large screens and for players who walk or teleport away.
		private const float MaxThrowDistance = 2400f;
		private const float AutoRecallDistance = 3200f;

		private const int LightningInterval = 10;
		private const float LightningRange = 340f;
		private const int LightningTargets = 3;
		private const float LightningDamageMultiplier = 0.4f;

		private static readonly Vector2 HeadOnSprite = new Vector2(62f, 22f);

		private enum State
		{
			Flying,
			Resting,
			Returning
		}

		public override string Texture => "Mjolnir/Items/MjolnirItem";

		private State CurrentState {
			get => (State)(int)Projectile.ai[0];
			set => Projectile.ai[0] = (float)value;
		}

		private ref float LightningTimer => ref Projectile.localAI[0];

		public override void SetStaticDefaults() {
			ProjectileID.Sets.TrailCacheLength[Type] = 8;
			ProjectileID.Sets.TrailingMode[Type] = 2;
			// The hammer can rest at the edge of the screen, where its lightning still has to be drawn.
			ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;
		}

		public override void SetDefaults() {
			Projectile.width = 38;
			Projectile.height = 38;
			Projectile.friendly = true;
			Projectile.DamageType = DamageClass.MeleeNoSpeed;
			Projectile.penetrate = -1;
			Projectile.ignoreWater = true;
			Projectile.extraUpdates = 1;
			Projectile.netImportant = true;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 20;
		}

		/// <summary>Calls back every hammer this player has thrown. Run it only for the local player.</summary>
		public static void Recall(Player player) {
			foreach (Projectile projectile in Main.ActiveProjectiles) {
				if (projectile.owner == player.whoAmI && projectile.ModProjectile is MjolnirThrown hammer) {
					hammer.StartReturning();
				}
			}
		}

		private void StartReturning() {
			if (CurrentState == State.Returning) {
				return;
			}
			CurrentState = State.Returning;
			Projectile.tileCollide = false;
			Projectile.netUpdate = true;
			SoundEngine.PlaySound(SoundID.Item7 with { Pitch = -0.3f }, Main.player[Projectile.owner].Center);
		}

		private void StartResting() {
			CurrentState = State.Resting;
			Projectile.velocity = Vector2.Zero;
			Projectile.netUpdate = true;
		}

		// A hammer lying still only hurts through its lightning.
		public override bool? CanDamage() => CurrentState == State.Resting ? false : null;

		public override void AI() {
			Player player = Main.player[Projectile.owner];
			if (!player.active || player.dead) {
				Projectile.Kill();
				return;
			}

			// The hammer stays out until it is recalled.
			Projectile.timeLeft = 600;
			// Set on every machine, since tileCollide itself is not sent over the network.
			Projectile.tileCollide = CurrentState == State.Flying;

			switch (CurrentState) {
				case State.Flying:
					Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
					if (Projectile.owner == Main.myPlayer && HasReachedScreenEdge(player)) {
						StartResting();
					}
					break;
				case State.Resting:
					if (Projectile.owner == Main.myPlayer && Projectile.Distance(player.Center) > AutoRecallDistance) {
						StartReturning();
					}
					break;
				case State.Returning:
					FlyBack(player);
					break;
			}

			Lighting.AddLight(Projectile.Center, 0.4f, 0.8f, 1.2f);

			// Extra updates are for smooth movement only. Lightning follows real time.
			if (Projectile.active && Projectile.numUpdates == -1) {
				UpdateLightning();
			}
		}

		// Only the owner knows the size of their own screen.
		private bool HasReachedScreenEdge(Player player) {
			Vector2 topLeft = Main.Camera.ScaledPosition + new Vector2(ScreenEdgeMargin);
			Vector2 bottomRight = Main.Camera.ScaledPosition + Main.Camera.ScaledSize - new Vector2(ScreenEdgeMargin);
			Vector2 next = Projectile.Center + Projectile.velocity;
			// Checking the direction too lets the hammer cross the screen if it was thrown from outside it.
			return next.X < topLeft.X && Projectile.velocity.X < 0f
				|| next.X > bottomRight.X && Projectile.velocity.X > 0f
				|| next.Y < topLeft.Y && Projectile.velocity.Y < 0f
				|| next.Y > bottomRight.Y && Projectile.velocity.Y > 0f
				|| Projectile.Distance(player.Center) > MaxThrowDistance;
		}

		private void FlyBack(Player player) {
			Vector2 toPlayer = player.MountedCenter - Projectile.Center;
			float distance = toPlayer.Length();
			if (distance <= CatchDistance) {
				if (Projectile.owner == Main.myPlayer) {
					SoundEngine.PlaySound(SoundID.Item37 with { Volume = 0.6f, Pitch = -0.2f }, player.Center);
					Projectile.Kill();
				}
				return;
			}

			// Speeding up with distance means that even a fast player can never outrun it.
			float speed = MathHelper.Min(ReturnSpeed + distance / 60f, distance);
			Projectile.velocity = toPlayer / distance * speed;
			// It comes back handle first, ready to be caught.
			Projectile.rotation = toPlayer.ToRotation() + MathHelper.PiOver4 + MathHelper.Pi;
		}

		private void UpdateLightning() {
			if (Main.rand.NextBool(3)) {
				Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Electric, Scale: 0.6f);
				dust.noGravity = true;
			}

			if (++LightningTimer % LightningInterval != 0) {
				return;
			}
			if (LightningTimer % 30 == 0) {
				SoundEngine.PlaySound(SoundID.Item93 with { Volume = 0.35f, MaxInstances = 3 }, Projectile.Center);
			}
			if (Projectile.owner != Main.myPlayer) {
				return;
			}

			int damage = (int)(Projectile.damage * LightningDamageMultiplier);
			bool struck = false;
			foreach (NPC npc in MjolnirLightning.FindTargets(Projectile, Projectile.Center, LightningRange, LightningTargets)) {
				MjolnirLightning.Strike(Projectile, Projectile.Center, npc.Center, damage);
				struck = true;
			}
			if (!struck) {
				Vector2 direction = Main.rand.NextVector2Unit();
				MjolnirLightning.Strike(Projectile, Projectile.Center, Projectile.Center + direction * Main.rand.NextFloat(110f, 220f), damage);
			}
		}

		public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac) {
			// A smaller box than the one for enemies, so that the hammer does not snag on floors it is thrown along.
			width = height = 18;
			fallThrough = true;
			return true;
		}

		public override bool OnTileCollide(Vector2 oldVelocity) {
			Collision.HitTiles(Projectile.position, oldVelocity, Projectile.width, Projectile.height);
			SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.5f, Pitch = 0.4f }, Projectile.Center);
			StartResting();
			return false;
		}

		public override bool PreDraw(ref Color lightColor) {
			Texture2D hammer = TextureAssets.Projectile[Type].Value;

			if (CurrentState != State.Resting) {
				for (int i = Projectile.oldPos.Length - 1; i > 0; i--) {
					if (Projectile.oldPos[i] == Vector2.Zero) {
						continue;
					}
					Color trail = new Color(90, 180, 255, 0) * (0.45f * (1f - i / (float)Projectile.oldPos.Length));
					Main.EntitySpriteDraw(hammer, Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition, null, trail,
						Projectile.oldRot[i], HeadOnSprite, MjolnirItem.DrawScale, SpriteEffects.None);
				}
			}

			Vector2 position = Projectile.Center - Main.screenPosition;
			Main.EntitySpriteDraw(hammer, position, null, Color.Lerp(lightColor, Color.White, 0.5f), Projectile.rotation, HeadOnSprite, MjolnirItem.DrawScale, SpriteEffects.None);
			Main.EntitySpriteDraw(hammer, position, null, new Color(80, 160, 255, 0) * Main.rand.NextFloat(0.15f, 0.45f), Projectile.rotation, HeadOnSprite, MjolnirItem.DrawScale, SpriteEffects.None);
			return false;
		}
	}
}
