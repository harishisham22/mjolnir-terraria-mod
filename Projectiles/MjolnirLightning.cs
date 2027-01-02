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
		private const int ThinOutTime = 7;
		private const float LightSpacing = 80f;

		public override string Texture => "Mjolnir/Projectiles/LightningStroke";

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
			// One shape for its whole life keeps the bolt readable. It thins out at the end instead of turning see-through.
			UnifiedRandom random = new UnifiedRandom(Projectile.identity * 397);
			float strength = MathHelper.Clamp(Projectile.timeLeft / (float)ThinOutTime, 0f, 1f);
			LightningShape.Draw(TextureAssets.Projectile[Type].Value, random, Start, End, Thickness * strength);
			return false;
		}
	}
}
