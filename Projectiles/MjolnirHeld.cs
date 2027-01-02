using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mjolnir.Items;
using Mjolnir.Players;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// Mjolnir while it is in the player's hand.
	/// Attacking: released early it is thrown, held longer it spins into a barrier.
	/// Summoning: it is raised to the sky for a moment while the storm cloud forms.
	/// </summary>
	public class MjolnirHeld : ModProjectile
	{
		public const float Attacking = 0f;
		public const float Summoning = 1f;

		/// <summary>How long the button must be held before it stops counting as a click.</summary>
		public const int HoldThreshold = 12;

		private const float BarrierRadius = 54f;
		private const float BarrierOffset = 16f;
		private const float BarrierDamageMultiplier = 0.5f;
		private const float SpinSpeed = 0.5f;
		// Projectiles larger or slower than this are usually beams or boss parts. They are blocked, not destroyed.
		private const int LargestDestroyedSize = 80;
		private const float SlowestDestroyedSpeed = 1.5f;

		private const int SummonTime = 24;

		// Measured on the sprite, in pixels.
		private static readonly Vector2 GripOnSprite = new Vector2(22f, 62f);
		private const float GripToHead = 56f;
		private const float SpinRadiusOnSprite = 53f;

		// Slightly see-through, so the player stays visible behind the spin.
		private const float SpinOpacity = 0.85f;

		public override string Texture => "Mjolnir/Items/MjolnirItem";

		private bool IsSummoning => Projectile.ai[0] == Summoning;
		private ref float Timer => ref Projectile.ai[1];
		private bool IsHolding => Timer >= HoldThreshold;
		private bool BarrierUp => !IsSummoning && IsHolding;
		private Player Owner => Main.player[Projectile.owner];
		private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX * Owner.direction);
		private Vector2 BarrierCenter => Owner.MountedCenter + Aim * BarrierOffset;
		private Vector2 HeadPosition => Projectile.Center + (Projectile.rotation - MathHelper.PiOver4).ToRotationVector2() * GripToHead * MjolnirItem.DrawScale;

		public override void SetStaticDefaults() {
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
		}

		public override void SetDefaults() {
			Projectile.width = 24;
			Projectile.height = 24;
			Projectile.friendly = true;
			Projectile.DamageType = DamageClass.MeleeNoSpeed;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.ownerHitCheck = true;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 12;
			// Held projectiles are drawn together with the player instead of in the normal projectile layer.
			Projectile.hide = true;
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanCutTiles() => false;

		public override bool? CanDamage() => BarrierUp ? null : false;

		public override void AI() {
			Player player = Owner;
			if (!player.active || player.dead || player.noItems || player.CCed) {
				Projectile.Kill();
				return;
			}

			if (IsSummoning) {
				if (Timer >= SummonTime) {
					Projectile.Kill();
					return;
				}
			}
			else if (Projectile.owner == Main.myPlayer) {
				UpdateAim(player);

				bool stillHeld = player.controlUseItem;
				if (!stillHeld || player.HeldItem.type != ModContent.ItemType<MjolnirItem>()) {
					if (!IsHolding && !stillHeld) {
						Throw(player);
					}
					Projectile.Kill();
					return;
				}
			}

			Timer++;
			Projectile.timeLeft = 2;
			UpdateHand(player);

			if (BarrierUp) {
				UpdateBarrier(player);
			}
			else if (IsSummoning) {
				SpawnSparks(HeadPosition, 2);
				Lighting.AddLight(HeadPosition, 0.5f, 0.9f, 1.3f);
			}
		}

		private void UpdateAim(Player player) {
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
			// Small aim changes are not worth a network message.
			if (Vector2.DistanceSquared(aim, Aim) > 0.002f) {
				Projectile.netUpdate = true;
			}
			Projectile.velocity = aim;
		}

		private void UpdateHand(Player player) {
			Vector2 aim = Aim;
			int direction = aim.X >= 0f ? 1 : -1;

			player.ChangeDir(direction);
			player.heldProj = Projectile.whoAmI;
			player.itemTime = 2;
			player.itemAnimation = 2;
			player.itemRotation = MathF.Atan2(aim.Y * direction, aim.X * direction);
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, aim.ToRotation() - MathHelper.PiOver2);

			Projectile.Center = player.RotatedRelativePoint(player.MountedCenter, true) + aim * 12f;

			// The hammer points up and to the right on the sprite, hence the extra eighth of a turn.
			if (BarrierUp) {
				Projectile.rotation += SpinSpeed * direction;
			}
			else {
				float windUp = IsSummoning ? 0f : -1.9f * direction * MathHelper.Clamp(Timer / 6f, 0f, 1f);
				Projectile.rotation = aim.ToRotation() + MathHelper.PiOver4 + windUp;
			}
		}

		private void Throw(Player player) {
			Projectile.NewProjectile(Projectile.GetSource_FromThis(), player.MountedCenter, Aim * MjolnirThrown.Speed,
				ModContent.ProjectileType<MjolnirThrown>(), Projectile.damage, Projectile.knockBack, Projectile.owner);
			SoundEngine.PlaySound(SoundID.Item1, player.Center);
		}

		private void UpdateBarrier(Player player) {
			player.GetModPlayer<MjolnirPlayer>().RaiseBarrier(Aim);

			foreach (Projectile other in Main.ActiveProjectiles) {
				if (CanDestroy(other) && CircleTouches(BarrierCenter, BarrierRadius, other.Hitbox)
					&& player.GetModPlayer<MjolnirPlayer>().BarrierCovers(other.Center)) {
					SpawnSparks(other.Center, 8);
					SoundEngine.PlaySound(SoundID.NPCHit53 with { Volume = 0.5f, MaxInstances = 3 }, other.Center);
					// Only the machine that owns a projectile may remove it. For enemy projectiles that is the server.
					if (other.owner == Main.myPlayer) {
						other.Kill();
					}
				}
			}

			if (Timer % 14 == 0) {
				SoundEngine.PlaySound(SoundID.Item7 with { Pitch = 0.3f }, Projectile.Center);
			}
			if (Main.rand.NextBool(2)) {
				SpawnSparks(BarrierCenter + Main.rand.NextVector2CircularEdge(BarrierRadius, BarrierRadius), 1);
			}
			Lighting.AddLight(BarrierCenter, 0.35f, 0.75f, 1.1f);
		}

		private static bool CanDestroy(Projectile other) {
			return other.hostile && other.damage > 0
				&& other.width <= LargestDestroyedSize && other.height <= LargestDestroyedSize
				&& other.velocity.Length() * other.MaxUpdates >= SlowestDestroyedSpeed;
		}

		private static void SpawnSparks(Vector2 position, int count) {
			for (int i = 0; i < count; i++) {
				Dust dust = Dust.NewDustPerfect(position, DustID.Electric, Main.rand.NextVector2Circular(3f, 3f), 0, default, 0.6f);
				dust.noGravity = true;
			}
		}

		private static bool CircleTouches(Vector2 center, float radius, Rectangle box) {
			Vector2 nearest = Vector2.Clamp(center, box.TopLeft(), box.BottomRight());
			return Vector2.DistanceSquared(center, nearest) <= radius * radius;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) => CircleTouches(BarrierCenter, BarrierRadius, targetHitbox);

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) {
			modifiers.SourceDamage *= BarrierDamageMultiplier;
			// Always push enemies away from the player, whichever way the hammer is turning.
			modifiers.HitDirectionOverride = target.Center.X >= Owner.Center.X ? 1 : -1;
		}

		public override bool PreDraw(ref Color lightColor) {
			if (BarrierUp) {
				DrawSpin(lightColor);
				return false;
			}

			Texture2D hammer = TextureAssets.Projectile[Type].Value;
			Vector2 position = Projectile.Center - Main.screenPosition;
			Main.EntitySpriteDraw(hammer, position, null, lightColor, Projectile.rotation, GripOnSprite, MjolnirItem.DrawScale, SpriteEffects.None);

			if (IsSummoning) {
				Main.EntitySpriteDraw(hammer, position, null, new Color(90, 170, 255, 0) * Main.rand.NextFloat(0.3f, 0.7f), Projectile.rotation, GripOnSprite, MjolnirItem.DrawScale, SpriteEffects.None);
			}
			return false;
		}

		// The spin is one picture of the hammer with its motion blur, turned around the middle of the blur.
		private void DrawSpin(Color lightColor) {
			Texture2D spin = ModContent.Request<Texture2D>("Mjolnir/Projectiles/MjolnirSpin", AssetRequestMode.ImmediateLoad).Value;
			Vector2 position = BarrierCenter - Main.screenPosition;
			float raised = MathHelper.Clamp((Timer - HoldThreshold) / 6f, 0f, 1f);
			float scale = BarrierRadius / SpinRadiusOnSprite * MathHelper.Lerp(0.6f, 1f, raised);
			// The blur trails behind a clockwise spin, so facing left needs the mirror image.
			SpriteEffects effects = Owner.direction == 1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

			Color color = Color.Lerp(lightColor, Color.White, 0.6f) * (raised * SpinOpacity);
			Main.EntitySpriteDraw(spin, position, null, color, Projectile.rotation, spin.Size() / 2f, scale, effects);
			// A flickering additive layer makes the lightning on the sprite look alive.
			Color flicker = new Color(80, 190, 255, 0) * (raised * Main.rand.NextFloat(0.1f, 0.35f));
			Main.EntitySpriteDraw(spin, position, null, flicker, Projectile.rotation, spin.Size() / 2f, scale, effects);
		}
	}
}
