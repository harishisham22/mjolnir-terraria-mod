using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// A single instant bolt. It never moves: its position is where the bolt starts and its velocity is the whole
	/// distance to where it ends, which the game already sends to other players.
	/// </summary>
	public class MjolnirLightning : ModProjectile
	{
		private const int Lifetime = 12;
		private const int DamageTime = 4;
		private const float HitWidth = 18f;
		private const float SegmentLength = 18f;
		private const float LightSpacing = 80f;
		private const float LongestFork = 140f;

		public override string Texture => "Mjolnir/Projectiles/LightningSegment";

		private float Thickness => Projectile.ai[0];
		private Vector2 Start => Projectile.Center;
		private Vector2 End => Projectile.Center + Projectile.velocity;

		public override void SetStaticDefaults() {
			ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
		}

		public override void SetDefaults() {
			Projectile.width = 8;
			Projectile.height = 8;
			Projectile.friendly = true;
			Projectile.DamageType = DamageClass.MeleeNoSpeed;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = Lifetime;
			// Needed for DrawBehind.
			Projectile.hide = true;
			// Each bolt hits an enemy once.
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = -1;
		}

		/// <summary>Fires a bolt that stops early if there is a block in the way. Run it only for the local player.</summary>
		public static void Strike(Projectile source, Vector2 from, Vector2 to, int damage, float thickness = 1f) {
			Vector2 reach = to - from;
			float length = reach.Length();
			if (length < 1f) {
				return;
			}

			Vector2 step = reach / length * 8f;
			Vector2 end = from;
			for (float travelled = 0f; travelled < length; travelled += 8f) {
				Vector2 next = end + step;
				if (Collision.SolidCollision(next - new Vector2(2f), 4, 4)) {
					break;
				}
				end = next;
			}

			// Even a bolt that starts against a wall shows a short spark.
			Vector2 bolt = end == from ? step * 2f : end - from;
			Projectile.NewProjectile(source.GetSource_FromThis(), from, bolt, ModContent.ProjectileType<MjolnirLightning>(), damage, 1.5f, source.owner, thickness);
		}

		/// <summary>The nearest enemies in clear view, optionally only those inside a cone.</summary>
		public static List<NPC> FindTargets(Projectile source, Vector2 from, float range, int count, Vector2? coneDirection = null, float coneHalfAngle = MathHelper.Pi) {
			List<NPC> targets = new List<NPC>();
			foreach (NPC npc in Main.ActiveNPCs) {
				Vector2 offset = npc.Center - from;
				if (!npc.CanBeChasedBy(source) || offset.LengthSquared() > range * range) {
					continue;
				}
				if (coneDirection is Vector2 direction
					&& MathF.Abs(MathHelper.WrapAngle(offset.ToRotation() - direction.ToRotation())) > coneHalfAngle) {
					continue;
				}
				if (Collision.CanHitLine(from, 1, 1, npc.position, npc.width, npc.height)) {
					targets.Add(npc);
				}
			}
			return targets.OrderBy(npc => npc.DistanceSQ(from)).Take(count).ToList();
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanCutTiles() => false;

		public override bool? CanDamage() => Projectile.timeLeft > Lifetime - DamageTime ? null : false;

		// Bolts come out from behind the hammer or the cloud that fired them.
		public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs, List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI) {
			behindProjectiles.Add(index);
		}

		public override void AI() {
			int lights = (int)(Projectile.velocity.Length() / LightSpacing) + 1;
			for (int i = 0; i <= lights; i++) {
				Lighting.AddLight(Vector2.Lerp(Start, End, i / (float)lights), 0.3f, 0.6f, 0.9f);
			}
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) {
			float unused = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Start, End, HitWidth * Thickness, ref unused);
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) {
			for (int i = 0; i < 4; i++) {
				Dust dust = Dust.NewDustDirect(target.position, target.width, target.height, DustID.Electric, Scale: 0.7f);
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor) {
			// The shape changes every few ticks so the bolt flickers, but not with the frame rate.
			UnifiedRandom random = new UnifiedRandom(Projectile.identity * 397 + Projectile.timeLeft / 4);
			float fade = Projectile.timeLeft / (float)Lifetime;

			DrawBolt(random, Start, End, fade, Thickness);

			if (Projectile.velocity.Length() > 90f) {
				Vector2 fork = Vector2.Lerp(Start, End, random.NextFloat(0.3f, 0.7f));
				float branchLength = MathF.Min(Projectile.velocity.Length() * 0.3f, LongestFork);
				Vector2 branch = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(random.NextFloat(0.4f, 0.9f) * (random.NextBool() ? 1 : -1)) * branchLength;
				DrawBolt(random, fork, fork + branch, fade, 0.6f * Thickness);
			}
			return false;
		}

		private static void DrawBolt(UnifiedRandom random, Vector2 from, Vector2 to, float fade, float thickness) {
			Vector2 normal = (to - from).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
			int segments = Math.Max(2, (int)(Vector2.Distance(from, to) / SegmentLength));

			Vector2[] points = new Vector2[segments + 1];
			for (int i = 0; i <= segments; i++) {
				// Both ends stay put so the bolt always connects the hammer to its target.
				float jitter = i == 0 || i == segments ? 0f : random.NextFloat(-9f, 9f);
				points[i] = Vector2.Lerp(from, to, i / (float)segments) + normal * jitter;
			}

			// Zero alpha makes the colours add to what is behind them, which reads as light.
			DrawPolyline(points, new Color(40, 175, 250, 0) * fade, 1.1f * thickness);
			DrawPolyline(points, new Color(225, 245, 255, 0) * fade, 0.4f * thickness);
		}

		private static void DrawPolyline(Vector2[] points, Color color, float width) {
			Texture2D texture = TextureAssets.Projectile[ModContent.ProjectileType<MjolnirLightning>()].Value;
			Vector2 origin = new Vector2(0f, texture.Height / 2f);
			for (int i = 0; i < points.Length - 1; i++) {
				Vector2 segment = points[i + 1] - points[i];
				// A touch too long, to hide the gaps where segments meet at an angle.
				Vector2 scale = new Vector2((segment.Length() + 0.7f * width) / texture.Width, width);
				Main.EntitySpriteDraw(texture, points[i] - Main.screenPosition, null, color, segment.ToRotation(), origin, scale, SpriteEffects.None);
			}
		}
	}
}
