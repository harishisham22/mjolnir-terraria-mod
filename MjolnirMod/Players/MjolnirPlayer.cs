using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace MjolnirMod.Players
{
	/// <summary>Protects a player who is spinning Mjolnir from anything on the side they are facing the barrier.</summary>
	public class MjolnirPlayer : ModPlayer
	{
		private const float ContactDamageMultiplier = 0.5f;

		private Vector2 barrierDirection;
		private ulong barrierExpires;

		public bool BarrierActive => Main.GameUpdateCount <= barrierExpires;

		/// <summary>
		/// Called every tick by the spinning hammer. It lasts through the next tick because players take contact
		/// damage before projectiles update.
		/// </summary>
		public void RaiseBarrier(Vector2 direction) {
			barrierDirection = direction;
			barrierExpires = Main.GameUpdateCount + 1;
		}

		public bool BarrierCovers(Vector2 position) => BarrierActive && Vector2.Dot(position - Player.Center, barrierDirection) > 0f;

		// Covers what cannot be destroyed, such as boss beams, and anything not yet removed by the server.
		public override bool CanBeHitByProjectile(Projectile proj) => !BarrierCovers(proj.Center);

		public override void ModifyHitByNPC(NPC npc, ref Player.HurtModifiers modifiers) {
			if (BarrierCovers(npc.Center)) {
				modifiers.FinalDamage *= ContactDamageMultiplier;
				modifiers.Knockback *= 0f;
			}
		}
	}
}
