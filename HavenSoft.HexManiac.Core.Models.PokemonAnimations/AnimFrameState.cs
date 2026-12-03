using System;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>What the game does with a sprite on one game frame (1/60 s), after its movement and frame animation ran.</summary>
public readonly struct AnimFrameState : IEquatable<AnimFrameState>
{
	/// <summary>Which of the sprite's pictures is shown (0 = first, 1 = second).</summary>
	public int Image { get; }

	public int X2 { get; }

	public int Y2 { get; }

	/// <summary>The OAM offset from the sprite's position to the corner of its box (-32 normally, -64 in double-size mode).</summary>
	public int CornerX { get; }

	public int CornerY { get; }

	/// <summary>0 = off, 1 = affine, 3 = affine with a box twice the size of the picture.</summary>
	public int AffineMode { get; }

	public short A { get; }

	public short B { get; }

	public short C { get; }

	public short D { get; }

	public bool Invisible { get; }

	public bool HFlip { get; }

	public bool VFlip { get; }

	/// <summary>An index into <see cref="P:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationSimulation.Palettes" />.</summary>
	public int Palette { get; }

	public AnimFrameState(int image, int x2, int y2, int cornerX, int cornerY, int affineMode, short a, short b, short c, short d, bool invisible, bool hFlip, bool vFlip, int palette)
	{
		short num = a;
		short num2 = b;
		short num3 = c;
		short num4 = d;
		bool flag = invisible;
		bool flag2 = hFlip;
		bool flag3 = vFlip;
		Image = image;
		X2 = x2;
		Y2 = y2;
		CornerX = cornerX;
		CornerY = cornerY;
		AffineMode = affineMode;
		A = num;
		B = num2;
		C = num3;
		D = num4;
		Invisible = flag;
		HFlip = flag2;
		VFlip = flag3;
		Palette = palette;
	}

	public bool Equals(AnimFrameState other)
	{
		if (Image == other.Image && X2 == other.X2 && Y2 == other.Y2 && CornerX == other.CornerX && CornerY == other.CornerY && AffineMode == other.AffineMode && A == other.A && B == other.B && C == other.C && D == other.D && Invisible == other.Invisible && HFlip == other.HFlip && VFlip == other.VFlip)
		{
			return Palette == other.Palette;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is AnimFrameState other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return ((((((((Image * 31 + X2) * 31 + Y2) * 31 + AffineMode) * 31 + A) * 31 + B) * 31 + C) * 31 + D) * 31 + (Invisible ? 1 : 0)) * 31 + Palette;
	}
}
