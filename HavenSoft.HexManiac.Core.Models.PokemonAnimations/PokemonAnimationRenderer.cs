using System;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>Draws one game frame of a sprite the way the GBA's object layer does.</summary>
public static class PokemonAnimationRenderer
{
	/// <summary>
	/// Draws the sprite into a square canvas, with the sprite's resting position in the middle.
	/// Pixels that are not covered by the sprite (or are the palette's transparent entry) get the backdrop colour.
	/// </summary>
	/// <param name="images">The pictures of the sprite: 64x64 palette indexes each.</param>
	/// <param name="palette">16 colours in HexManiac's colour order, as they are on this game frame.</param>
	/// <param name="backdrop">The colour of pixels without sprite.</param>
	/// <param name="opaque">True if the backdrop is the unblended colour 0 of the palette, false if it stands for transparency.</param>
	public static short[] Render(AnimFrameState state, byte[][] images, short[] palette, short backdrop, bool opaque, int canvasSize)
	{
		short[] canvas = new short[canvasSize * canvasSize];
		if (backdrop != 0)
		{
			for (int i = 0; i < canvas.Length; i++)
			{
				canvas[i] = backdrop;
			}
		}
		if (state.Invisible || images == null || images.Length == 0)
		{
			return canvas;
		}
		byte[] image = images[Math.Max(0, Math.Min(images.Length - 1, state.Image))];
		bool doubleSize = (state.AffineMode & 2) != 0;
		int box = (doubleSize ? 128 : 64);
		int num = canvasSize / 2;
		int left = num + state.X2 + (doubleSize ? (-64) : (-32));
		int top = num + state.Y2 + (doubleSize ? (-64) : (-32));
		int x0 = Math.Max(0, -left);
		int x1 = Math.Min(box, canvasSize - left);
		int y0 = Math.Max(0, -top);
		int y1 = Math.Min(box, canvasSize - top);
		if (x0 >= x1 || y0 >= y1)
		{
			return canvas;
		}
		if (state.AffineMode == 0 || (!doubleSize && state.A == 256 && state.B == 0 && state.C == 0 && state.D == 256))
		{
			for (int j = y0; j < y1; j++)
			{
				int sy = ((state.VFlip && state.AffineMode == 0) ? (63 - j) : j);
				if (sy < 0 || sy >= 64)
				{
					continue;
				}
				for (int k = x0; k < x1; k++)
				{
					int sx = ((state.HFlip && state.AffineMode == 0) ? (63 - k) : k);
					if (sx >= 0 && sx < 64)
					{
						byte index = image[sy * 64 + sx];
						if (index != 0)
						{
							canvas[(top + j) * canvasSize + left + k] = palette[index];
						}
					}
				}
			}
			return canvas;
		}
		int a = state.A;
		int b = state.B;
		int c = state.C;
		int d = state.D;
		int half = box / 2;
		for (int l = y0; l < y1; l++)
		{
			int dy = l - half;
			int row = (top + l) * canvasSize + left;
			for (int m = x0; m < x1; m++)
			{
				int dx = m - half;
				int tx = a * dx + b * dy + 8192 >> 8;
				int ty = c * dx + d * dy + 8192 >> 8;
				if ((uint)tx < 64u && (uint)ty < 64u)
				{
					byte index2 = image[ty * 64 + tx];
					if (index2 != 0)
					{
						canvas[row + m] = palette[index2];
					}
				}
			}
		}
		return canvas;
	}
}
