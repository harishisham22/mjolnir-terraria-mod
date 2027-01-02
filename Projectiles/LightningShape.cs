using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Utilities;

namespace Mjolnir.Projectiles
{
	/// <summary>
	/// The outline of one lightning bolt, traced from the reference art: a zigzag trunk and its branches.
	/// Tracing the shape instead of stretching a picture keeps bolts equally sharp at every length and angle.
	/// </summary>
	public class LightningShape
	{
		// A bolt longer than this is made of several shapes, one after another.
		private const float LongestShape = 260f;
		// Keeps the zigzag close to the straight line that actually deals damage.
		private const float WidestStretch = 1.5f;
		private const float TrunkWidth = 9f;
		private const float TipWidthRatio = 0.4f;
		private const float BranchWidthRatio = 0.55f;
		private const float BranchTipWidthRatio = 0.4f;
		// Strokes thinner than this have no visible corners to round off.
		private const float SmallestRoundedWidth = 2f;

		// Thinner strokes than this are left out, because they would break up into specks.
		private const float SmallestWidth = 0.9f;

		// From the back to the front, with the colours of the reference art. Share is how much of the full width a layer
		// covers. Border is how many pixels of the layers behind it must at least stay visible, which keeps a blue edge on
		// thin branches and turns their tips blue.
		private static readonly (float Share, float Border, Color Color)[] Layers = {
			(1f, 0f, new Color(38, 132, 178)),
			(0.72f, 1.4f, new Color(92, 212, 245)),
			(0.4f, 2.6f, new Color(238, 255, 255))
		};

		// Points are in pixels of the reference picture. Each trunk starts at the top and ends at the bottom.
		private static readonly LightningShape[] Shapes = {
			new LightningShape(
				new float[] { 168, 57, 145, 140, 200, 188, 122, 292, 195, 370, 133, 485, 158, 560, 187, 628, 167, 697 },
				new float[] { 178, 222, 205, 248, 226, 256, 224, 285, 260, 312 },
				new float[] { 138, 312, 113, 334, 112, 354, 91, 368, 101, 396, 81, 424 },
				new float[] { 182, 398, 230, 440, 219, 488, 212, 530, 233, 575 },
				new float[] { 219, 488, 270, 518, 265, 543 },
				new float[] { 138, 502, 112, 538, 122, 575, 113, 601 }),
			new LightningShape(
				new float[] { 497, 57, 472, 110, 512, 150, 480, 232, 515, 320, 488, 352, 490, 378, 450, 415, 515, 488, 476, 548, 485, 575, 455, 612, 485, 697 },
				new float[] { 515, 155, 542, 200, 570, 192, 578, 212, 600, 262 },
				new float[] { 578, 212, 560, 245, 564, 270 },
				new float[] { 478, 226, 420, 260, 428, 284, 441, 314, 402, 364 },
				new float[] { 428, 284, 370, 308, 343, 360 },
				new float[] { 514, 325, 552, 372, 595, 384, 612, 440, 621, 475 },
				new float[] { 595, 384, 654, 428 },
				new float[] { 462, 430, 447, 462, 423, 490 },
				new float[] { 497, 525, 526, 588, 507, 632 }),
			new LightningShape(
				new float[] { 1172, 57, 1142, 115, 1170, 150, 1115, 200, 1185, 320, 1142, 395, 1160, 420, 1120, 470, 1135, 510, 1172, 585, 1148, 640, 1163, 697 },
				new float[] { 1172, 155, 1198, 205, 1222, 210, 1242, 244 },
				new float[] { 1108, 205, 1118, 250, 1100, 275, 1073, 292, 1063, 324 },
				new float[] { 1185, 322, 1232, 380, 1217, 428, 1207, 462, 1227, 498, 1216, 543 },
				new float[] { 1217, 428, 1268, 480, 1268, 501 },
				new float[] { 1133, 510, 1102, 545, 1113, 580, 1105, 620 },
				new float[] { 1102, 545, 1073, 568, 1063, 592 },
				new float[] { 1172, 590, 1196, 610, 1200, 660 })
		};

		// X is the distance along the bolt, from 0 to 1. Y is the distance to the side, in the same units.
		private readonly Vector2[] trunk;
		private readonly Vector2[][] branches;

		private LightningShape(float[] trunkPoints, params float[][] branchPoints) {
			Vector2 start = new Vector2(trunkPoints[0], trunkPoints[1]);
			Vector2 end = new Vector2(trunkPoints[^2], trunkPoints[^1]);
			trunk = Normalize(trunkPoints, start, end);
			branches = Array.ConvertAll(branchPoints, points => Normalize(points, start, end));
		}

		private static Vector2[] Normalize(float[] points, Vector2 start, Vector2 end) {
			float length = Vector2.Distance(start, end);
			float angle = (end - start).ToRotation();
			Vector2[] result = new Vector2[points.Length / 2];
			for (int i = 0; i < result.Length; i++) {
				Vector2 point = new Vector2(points[i * 2], points[i * 2 + 1]);
				result[i] = (point - start).RotatedBy(-angle) / length;
			}
			return result;
		}

		/// <summary>Draws a bolt between two points. The same random seed always gives the same bolt.</summary>
		public static void Draw(Texture2D stroke, UnifiedRandom random, Vector2 from, Vector2 to, float thickness) {
			int count = Math.Max(1, (int)MathF.Round(Vector2.Distance(from, to) / LongestShape));
			int firstShape = random.Next(Shapes.Length);
			int firstSide = random.NextBool() ? 1 : -1;

			// Finishing one layer before starting the next keeps every joint clean.
			foreach ((float share, float border, Color color) in Layers) {
				for (int i = 0; i < count; i++) {
					LightningShape shape = Shapes[(firstShape + i) % Shapes.Length];
					int side = i % 2 == 0 ? firstSide : -firstSide;
					shape.DrawLayer(stroke, Vector2.Lerp(from, to, i / (float)count), Vector2.Lerp(from, to, (i + 1f) / count), side,
						TrunkWidth * thickness, i / (float)count, (i + 1f) / count, share, border, color);
				}
			}
		}

		private void DrawLayer(Texture2D stroke, Vector2 from, Vector2 to, int side, float width, float progressStart, float progressEnd, float share, float border, Color color) {
			Vector2 along = to - from;
			float length = along.Length();
			float stretch = MathF.Min(length, WidestStretch * 122f);
			Vector2 across = along.SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2) * stretch * side;

			Vector2 Place(Vector2 point) => from + along * point.X + across * point.Y;
			float WidthAt(float position) => width * MathHelper.Lerp(1f, TipWidthRatio, MathHelper.Lerp(progressStart, progressEnd, position));

			float LayerWidth(float full) => MathF.Min(full * share, full - border);

			foreach (Vector2[] branch in branches) {
				float branchWidth = WidthAt(branch[0].X) * BranchWidthRatio;
				for (int i = 0; i < branch.Length - 1; i++) {
					DrawStroke(stroke, Place(branch[i]), Place(branch[i + 1]), LayerWidth(branchWidth * MathHelper.Lerp(1f, BranchTipWidthRatio, i / (branch.Length - 1f))), color);
				}
			}
			for (int i = 0; i < trunk.Length - 1; i++) {
				DrawStroke(stroke, Place(trunk[i]), Place(trunk[i + 1]), LayerWidth(WidthAt(trunk[i].X)), color);
			}
		}

		// The texture is a white disc. Its middle column makes the line and the whole disc rounds off the corner.
		private static void DrawStroke(Texture2D stroke, Vector2 from, Vector2 to, float width, Color color) {
			if (width < SmallestWidth) {
				return;
			}

			Vector2 line = to - from;
			float scale = width / stroke.Height;
			Rectangle column = new Rectangle(stroke.Width / 2 - 1, 0, 2, stroke.Height);
			Main.EntitySpriteDraw(stroke, from - Main.screenPosition, column, color, line.ToRotation(), new Vector2(0f, stroke.Height / 2f),
				new Vector2(line.Length() / column.Width, scale), SpriteEffects.None);
			if (width >= SmallestRoundedWidth) {
				Main.EntitySpriteDraw(stroke, from - Main.screenPosition, null, color, 0f, stroke.Size() / 2f, scale, SpriteEffects.None);
			}
		}
	}
}
