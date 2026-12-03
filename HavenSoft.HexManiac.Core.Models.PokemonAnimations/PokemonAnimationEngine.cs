using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>
/// A port of the movement code the pokeemerald-expansion runs on front sprites (src/pokemon_animation.c) together with the little of
/// src/sprite.c it depends on (frame command sequencing, affine matrices). The movement functions themselves are generated from the C source
/// (see PokemonAnimationEngine.Generated.cs); this file is the hand written part: the C integer semantics, the sprite, the palette blending,
/// BIOS ObjAffineSet, and the loop that runs one game frame after the other.
/// One instance simulates one animation, it is not thread safe and not meant to be reused.
/// </summary>
public sealed class PokemonAnimationEngine
{
	/// <summary>sprite-&gt;data[]: eight s16 values. Writes truncate to 16 bits like the game's variables do.</summary>
	public sealed class SpriteData
	{
		private readonly short[] values = new short[8];

		public int this[int index]
		{
			get
			{
				return values[index];
			}
			set
			{
				values[index] = (short)value;
			}
		}
	}

	public sealed class OamData
	{
		public int paletteNum;

		public int affineMode = 1;

		public int matrixNum;
	}

	public sealed class PokemonAnimData
	{
		private ushort _delay;

		private short _speed;

		private short _runs;

		private short _rotation;

		private short _data;

		public int delay
		{
			get
			{
				return _delay;
			}
			set
			{
				_delay = (ushort)value;
			}
		}

		public int speed
		{
			get
			{
				return _speed;
			}
			set
			{
				_speed = (short)value;
			}
		}

		public int runs
		{
			get
			{
				return _runs;
			}
			set
			{
				_runs = (short)value;
			}
		}

		public int rotation
		{
			get
			{
				return _rotation;
			}
			set
			{
				_rotation = (short)value;
			}
		}

		public int data
		{
			get
			{
				return _data;
			}
			set
			{
				_data = (short)value;
			}
		}
	}

	public sealed class Sprite
	{
		public readonly SpriteData data = new SpriteData();

		public readonly OamData oam = new OamData();

		public Action<Sprite> callback;

		private short _x2;

		private short _y2;

		private sbyte _cx;

		private sbyte _cy;

		private bool _invisible;

		public bool animBeginning;

		public bool animEnded;

		public bool animPaused;

		public int animNum;

		public byte animCmdIndex;

		public int animDelayCounter;

		public int animLoopCounter;

		public int image;

		public bool hFlip;

		public bool vFlip;

		public bool affineAnimBeginning;

		public bool affineAnimPaused;

		public int affineAnimNum;

		public int x2
		{
			get
			{
				return _x2;
			}
			set
			{
				_x2 = (short)value;
			}
		}

		public int y2
		{
			get
			{
				return _y2;
			}
			set
			{
				_y2 = (short)value;
			}
		}

		public int centerToCornerVecX
		{
			get
			{
				return _cx;
			}
			set
			{
				_cx = (sbyte)value;
			}
		}

		public int centerToCornerVecY
		{
			get
			{
				return _cy;
			}
			set
			{
				_cy = (sbyte)value;
			}
		}

		public int invisible
		{
			get
			{
				if (!_invisible)
				{
					return 0;
				}
				return 1;
			}
			set
			{
				_invisible = (value & 1) != 0;
			}
		}

		/// <summary>#define sDontFlip data[1]: TRUE for a normal animation, FALSE for the summary screen.</summary>
		public int sDontFlip
		{
			get
			{
				return data[1];
			}
			set
			{
				data[1] = value;
			}
		}
	}

	public const int GameFramesPerSecond = 60;

	private const int TRUE = 1;

	private const int FALSE = 0;

	private const int MAX_BATTLERS_COUNT = 4;

	private const int RGB_BLACK = 0;

	private const int RGB_WHITE = 32767;

	private const int RGB_RED = 31;

	private const int RGB_GREEN = 992;

	private const int RGB_BLUE = 31744;

	private const int RGB_PURPLE = 24600;

	private const int RGB_YELLOW = 1023;

	private const int SHAKEGLOW_RED = 0;

	private const int SHAKEGLOW_GREEN = 1;

	private const int SHAKEGLOW_BLUE = 2;

	private const int SHAKEGLOW_BLACK = 3;

	private const int SHAKEGLOW_WHITE = 4;

	private const int SHAKEGLOW_PURPLE = 5;

	private static readonly ushort[] sColors = new ushort[6] { 31, 992, 31744, 0, 32767, 24600 };

	private const int ST_OAM_AFFINE_OFF = 0;

	private const int ST_OAM_AFFINE_NORMAL = 1;

	private const int ST_OAM_AFFINE_DOUBLE = 3;

	private readonly Sprite sprite = new Sprite();

	private readonly PokemonAnimData[] sAnims = new PokemonAnimData[4];

	private byte sAnimIdx;

	private int sIsSummaryAnim;

	private readonly ushort[] gPlttBufferUnfaded = new ushort[512];

	private readonly ushort[] gPlttBufferFaded = new ushort[512];

	private readonly short[] gOamMatrices = new short[128];

	private int outOfRangeSineReads;

	private Action<Sprite> dummyCallback;

	private FrameCommand[][] anims;

	/// <summary>The number of front-sprite movement ids (ANIM_COUNT in the game source).</summary>
	public const int AnimCount = 154;

	private static readonly short[] gSineTable = new short[320]
	{
		0, 6, 12, 18, 25, 31, 37, 43, 49, 56,
		62, 68, 74, 80, 86, 92, 97, 103, 109, 115,
		120, 126, 131, 136, 142, 147, 152, 157, 162, 167,
		171, 176, 181, 185, 189, 193, 197, 201, 205, 209,
		212, 216, 219, 222, 225, 228, 231, 234, 236, 238,
		241, 243, 244, 246, 248, 249, 251, 252, 253, 254,
		254, 255, 255, 255, 256, 255, 255, 255, 254, 254,
		253, 252, 251, 249, 248, 246, 244, 243, 241, 238,
		236, 234, 231, 228, 225, 222, 219, 216, 212, 209,
		205, 201, 197, 193, 189, 185, 181, 176, 171, 167,
		162, 157, 152, 147, 142, 136, 131, 126, 120, 115,
		109, 103, 97, 92, 86, 80, 74, 68, 62, 56,
		49, 43, 37, 31, 25, 18, 12, 6, 0, -6,
		-12, -18, -25, -31, -37, -43, -49, -56, -62, -68,
		-74, -80, -86, -92, -97, -103, -109, -115, -120, -126,
		-131, -136, -142, -147, -152, -157, -162, -167, -171, -176,
		-181, -185, -189, -193, -197, -201, -205, -209, -212, -216,
		-219, -222, -225, -228, -231, -234, -236, -238, -241, -243,
		-244, -246, -248, -249, -251, -252, -253, -254, -254, -255,
		-255, -255, -256, -255, -255, -255, -254, -254, -253, -252,
		-251, -249, -248, -246, -244, -243, -241, -238, -236, -234,
		-231, -228, -225, -222, -219, -216, -212, -209, -205, -201,
		-197, -193, -189, -185, -181, -176, -171, -167, -162, -157,
		-152, -147, -142, -136, -131, -126, -120, -115, -109, -103,
		-97, -92, -86, -80, -74, -68, -62, -56, -49, -43,
		-37, -31, -25, -18, -12, -6, 0, 6, 12, 18,
		25, 31, 37, 43, 49, 56, 62, 68, 74, 80,
		86, 92, 97, 103, 109, 115, 120, 126, 131, 136,
		142, 147, 152, 157, 162, 167, 171, 176, 181, 185,
		189, 193, 197, 201, 205, 209, 212, 216, 219, 222,
		225, 228, 231, 234, 236, 238, 241, 243, 244, 246,
		248, 249, 251, 252, 253, 254, 254, 255, 255, 255
	};

	/// <summary>The ANIM_* name of each movement id, in id order.</summary>
	public static readonly string[] AnimNames = new string[154]
	{
		"ANIM_V_SQUISH_AND_BOUNCE", "ANIM_CIRCULAR_STRETCH_TWICE", "ANIM_H_VIBRATE", "ANIM_H_SLIDE", "ANIM_V_SLIDE", "ANIM_BOUNCE_ROTATE_TO_SIDES", "ANIM_V_JUMPS_H_JUMPS", "ANIM_ROTATE_TO_SIDES", "ANIM_ROTATE_TO_SIDES_TWICE", "ANIM_GROW_VIBRATE",
		"ANIM_ZIGZAG_FAST", "ANIM_SWING_CONCAVE", "ANIM_SWING_CONCAVE_FAST", "ANIM_SWING_CONVEX", "ANIM_SWING_CONVEX_FAST", "ANIM_H_SHAKE", "ANIM_V_SHAKE", "ANIM_CIRCULAR_VIBRATE", "ANIM_TWIST", "ANIM_SHRINK_GROW",
		"ANIM_CIRCLE_C_CLOCKWISE", "ANIM_GLOW_BLACK", "ANIM_H_STRETCH", "ANIM_V_STRETCH", "ANIM_RISING_WOBBLE", "ANIM_V_SHAKE_TWICE", "ANIM_TIP_MOVE_FORWARD", "ANIM_H_PIVOT", "ANIM_V_SLIDE_WOBBLE", "ANIM_H_SLIDE_WOBBLE",
		"ANIM_V_JUMPS_BIG", "ANIM_SPIN_LONG", "ANIM_GLOW_ORANGE", "ANIM_GLOW_RED", "ANIM_GLOW_BLUE", "ANIM_GLOW_YELLOW", "ANIM_GLOW_PURPLE", "ANIM_BACK_AND_LUNGE", "ANIM_BACK_FLIP", "ANIM_FLICKER",
		"ANIM_BACK_FLIP_BIG", "ANIM_FRONT_FLIP", "ANIM_TUMBLING_FRONT_FLIP", "ANIM_FIGURE_8", "ANIM_FLASH_YELLOW", "ANIM_SWING_CONCAVE_FAST_SHORT", "ANIM_SWING_CONVEX_FAST_SHORT", "ANIM_ROTATE_UP_SLAM_DOWN", "ANIM_DEEP_V_SQUISH_AND_BOUNCE", "ANIM_H_JUMPS",
		"ANIM_H_JUMPS_V_STRETCH", "ANIM_ROTATE_TO_SIDES_FAST", "ANIM_ROTATE_UP_TO_SIDES", "ANIM_FLICKER_INCREASING", "ANIM_TIP_HOP_FORWARD", "ANIM_PIVOT_SHAKE", "ANIM_TIP_AND_SHAKE", "ANIM_VIBRATE_TO_CORNERS", "ANIM_GROW_IN_STAGES", "ANIM_V_SPRING",
		"ANIM_V_REPEATED_SPRING", "ANIM_SPRING_RISING", "ANIM_H_SPRING", "ANIM_H_REPEATED_SPRING_SLOW", "ANIM_H_SLIDE_SHRINK", "ANIM_LUNGE_GROW", "ANIM_CIRCLE_INTO_BG", "ANIM_RAPID_H_HOPS", "ANIM_FOUR_PETAL", "ANIM_V_SQUISH_AND_BOUNCE_SLOW",
		"ANIM_H_SLIDE_SLOW", "ANIM_V_SLIDE_SLOW", "ANIM_BOUNCE_ROTATE_TO_SIDES_SMALL", "ANIM_BOUNCE_ROTATE_TO_SIDES_SLOW", "ANIM_BOUNCE_ROTATE_TO_SIDES_SMALL_SLOW", "ANIM_ZIGZAG_SLOW", "ANIM_H_SHAKE_SLOW", "ANIM_V_SHAKE_SLOW", "ANIM_TWIST_TWICE", "ANIM_CIRCLE_C_CLOCKWISE_SLOW",
		"ANIM_V_SHAKE_TWICE_SLOW", "ANIM_V_SLIDE_WOBBLE_SMALL", "ANIM_V_JUMPS_SMALL", "ANIM_SPIN", "ANIM_TUMBLING_FRONT_FLIP_TWICE", "ANIM_DEEP_V_SQUISH_AND_BOUNCE_TWICE", "ANIM_H_JUMPS_V_STRETCH_TWICE", "ANIM_V_SHAKE_BACK", "ANIM_V_SHAKE_BACK_SLOW", "ANIM_V_SHAKE_H_SLIDE_SLOW",
		"ANIM_V_STRETCH_BOTH_ENDS_SLOW", "ANIM_H_STRETCH_FAR_SLOW", "ANIM_V_SHAKE_LOW_TWICE", "ANIM_H_SHAKE_FAST", "ANIM_H_SLIDE_FAST", "ANIM_H_VIBRATE_FAST", "ANIM_H_VIBRATE_FASTEST", "ANIM_V_SHAKE_BACK_FAST", "ANIM_V_SHAKE_LOW_TWICE_SLOW", "ANIM_V_SHAKE_LOW_TWICE_FAST",
		"ANIM_CIRCLE_C_CLOCKWISE_LONG", "ANIM_GROW_STUTTER_SLOW", "ANIM_V_SHAKE_H_SLIDE", "ANIM_V_SHAKE_H_SLIDE_FAST", "ANIM_TRIANGLE_DOWN_SLOW", "ANIM_TRIANGLE_DOWN", "ANIM_TRIANGLE_DOWN_TWICE", "ANIM_GROW", "ANIM_GROW_TWICE", "ANIM_H_SPRING_FAST",
		"ANIM_H_SPRING_SLOW", "ANIM_H_REPEATED_SPRING_FAST", "ANIM_H_REPEATED_SPRING", "ANIM_SHRINK_GROW_FAST", "ANIM_SHRINK_GROW_SLOW", "ANIM_V_STRETCH_BOTH_ENDS", "ANIM_V_STRETCH_BOTH_ENDS_TWICE", "ANIM_H_STRETCH_FAR_TWICE", "ANIM_H_STRETCH_FAR", "ANIM_GROW_STUTTER_TWICE",
		"ANIM_GROW_STUTTER", "ANIM_CONCAVE_ARC_LARGE_SLOW", "ANIM_CONCAVE_ARC_LARGE", "ANIM_CONCAVE_ARC_LARGE_TWICE", "ANIM_CONVEX_DOUBLE_ARC_SLOW", "ANIM_CONVEX_DOUBLE_ARC", "ANIM_CONVEX_DOUBLE_ARC_TWICE", "ANIM_CONCAVE_ARC_SMALL_SLOW", "ANIM_CONCAVE_ARC_SMALL", "ANIM_CONCAVE_ARC_SMALL_TWICE",
		"ANIM_H_DIP", "ANIM_H_DIP_FAST", "ANIM_H_DIP_TWICE", "ANIM_SHRINK_GROW_VIBRATE_FAST", "ANIM_SHRINK_GROW_VIBRATE", "ANIM_SHRINK_GROW_VIBRATE_SLOW", "ANIM_JOLT_RIGHT_FAST", "ANIM_JOLT_RIGHT", "ANIM_JOLT_RIGHT_SLOW", "ANIM_SHAKE_FLASH_YELLOW_FAST",
		"ANIM_SHAKE_FLASH_YELLOW", "ANIM_SHAKE_FLASH_YELLOW_SLOW", "ANIM_SHAKE_GLOW_RED_FAST", "ANIM_SHAKE_GLOW_RED", "ANIM_SHAKE_GLOW_RED_SLOW", "ANIM_SHAKE_GLOW_GREEN_FAST", "ANIM_SHAKE_GLOW_GREEN", "ANIM_SHAKE_GLOW_GREEN_SLOW", "ANIM_SHAKE_GLOW_BLUE_FAST", "ANIM_SHAKE_GLOW_BLUE",
		"ANIM_SHAKE_GLOW_BLUE_SLOW", "ANIM_SHAKE_GLOW_BLACK_SLOW", "ANIM_SHAKE_GLOW_WHITE_SLOW", "ANIM_SHAKE_GLOW_PURPLE_SLOW"
	};

	public static readonly byte[][] sYellowFlashData = new byte[14][]
	{
		new byte[2] { 0, 5 },
		new byte[2] { 1, 1 },
		new byte[2] { 0, 15 },
		new byte[2] { 1, 4 },
		new byte[2] { 0, 2 },
		new byte[2] { 1, 2 },
		new byte[2] { 0, 2 },
		new byte[2] { 1, 2 },
		new byte[2] { 0, 2 },
		new byte[2] { 1, 2 },
		new byte[2] { 0, 2 },
		new byte[2] { 1, 2 },
		new byte[2] { 0, 2 },
		new byte[2] { 0, 255 }
	};

	public static readonly byte[][] sVerticalShakeData = new byte[4][]
	{
		new byte[2] { 6, 30 },
		new byte[2] { 254, 15 },
		new byte[2] { 6, 30 },
		new byte[2] { 255, 0 }
	};

	public static readonly sbyte[][] sZigzagData = new sbyte[10][]
	{
		new sbyte[3] { -1, -1, 6 },
		new sbyte[3] { 2, 0, 6 },
		new sbyte[3] { -2, 2, 6 },
		new sbyte[3] { 2, 0, 6 },
		new sbyte[3] { -2, -2, 6 },
		new sbyte[3] { 2, 0, 6 },
		new sbyte[3] { -2, 2, 6 },
		new sbyte[3] { 2, 0, 6 },
		new sbyte[3] { -1, -1, 6 },
		new sbyte[3]
	};

	public static readonly sbyte[][][] sBounceRotateToSidesData = new sbyte[2][][]
	{
		new sbyte[8][]
		{
			new sbyte[3] { 0, 8, 8 },
			new sbyte[3] { 8, -8, 12 },
			new sbyte[3] { -8, 8, 12 },
			new sbyte[3] { 8, -8, 12 },
			new sbyte[3] { -8, 8, 12 },
			new sbyte[3] { 8, -8, 12 },
			new sbyte[3] { -8, 0, 12 },
			new sbyte[3]
		},
		new sbyte[8][]
		{
			new sbyte[3] { 0, 8, 16 },
			new sbyte[3] { 8, -8, 24 },
			new sbyte[3] { -8, 8, 24 },
			new sbyte[3] { 8, -8, 24 },
			new sbyte[3] { -8, 8, 24 },
			new sbyte[3] { 8, -8, 24 },
			new sbyte[3] { -8, 0, 24 },
			new sbyte[3]
		}
	};

	public static readonly sbyte[][] sTriangleDownData = new sbyte[4][]
	{
		new sbyte[3] { 1, 1, 12 },
		new sbyte[3] { -2, 0, 12 },
		new sbyte[3] { 1, -1, 12 },
		new sbyte[3]
	};

	public static readonly YellowFlashData[] sShakeYellowFlashData_Fast = new YellowFlashData[20]
	{
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 2),
		new YellowFlashData(isYellow: false, 15),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 15),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 15),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: false, byte.MaxValue)
	};

	public static readonly YellowFlashData[] sShakeYellowFlashData_Normal = new YellowFlashData[14]
	{
		new YellowFlashData(isYellow: false, 5),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 15),
		new YellowFlashData(isYellow: true, 4),
		new YellowFlashData(isYellow: false, 2),
		new YellowFlashData(isYellow: true, 2),
		new YellowFlashData(isYellow: false, 2),
		new YellowFlashData(isYellow: true, 2),
		new YellowFlashData(isYellow: false, 2),
		new YellowFlashData(isYellow: true, 2),
		new YellowFlashData(isYellow: false, 2),
		new YellowFlashData(isYellow: true, 2),
		new YellowFlashData(isYellow: false, 2),
		new YellowFlashData(isYellow: false, byte.MaxValue)
	};

	public static readonly YellowFlashData[] sShakeYellowFlashData_Slow = new YellowFlashData[10]
	{
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 20),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 20),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 20),
		new YellowFlashData(isYellow: true, 1),
		new YellowFlashData(isYellow: false, 1),
		new YellowFlashData(isYellow: false, byte.MaxValue)
	};

	public static readonly YellowFlashData[][] sShakeYellowFlashData = new YellowFlashData[3][] { sShakeYellowFlashData_Fast, sShakeYellowFlashData_Normal, sShakeYellowFlashData_Slow };

	private PokemonAnimationEngine()
	{
		for (int i = 0; i < sAnims.Length; i++)
		{
			sAnims[i] = new PokemonAnimData();
		}
		dummyCallback = SpriteCallbackDummy;
	}

	private int SineAt(int index)
	{
		if (index < 0 || index >= gSineTable.Length)
		{
			outOfRangeSineReads++;
			index &= 0xFF;
		}
		return gSineTable[index];
	}

	/// <summary>s16 Sin(s16 index, s16 amplitude): amplitude * sin(index*(pi/128))</summary>
	private int Sin(int index, int amplitude)
	{
		int i = (short)index;
		return (short)((short)amplitude * SineAt(i) >> 8);
	}

	/// <summary>s16 Cos(s16 index, s16 amplitude): amplitude * cos(index*(pi/128))</summary>
	private int Cos(int index, int amplitude)
	{
		int i = (short)index;
		return (short)((short)amplitude * SineAt(i + 64) >> 8);
	}

	private static int ToU16(int value)
	{
		return (ushort)value;
	}

	/// <summary>Integer division like the game's runtime does it: dividing by zero gives 0 instead of failing.</summary>
	private static int SafeDiv(int numerator, int denominator)
	{
		if (denominator != 0)
		{
			return numerator / denominator;
		}
		return 0;
	}

	private static int OBJ_PLTT_ID(int n)
	{
		return 256 + n * 16;
	}

	private static int RGB(int r, int g, int b)
	{
		return r | (g << 5) | (b << 10);
	}

	/// <summary>
	/// void BlendPalette(u16 palOffset, u16 numEntries, u8 coeff, u32 blendColor):
	/// every colour moves coeff/16 of the way from its original to the blend colour, one channel at a time.
	/// </summary>
	private void BlendPalette(int palOffset, int numEntries, int coeff, int blendColor)
	{
		int offset = ToU16(palOffset);
		int count = ToU16(numEntries);
		int c = coeff & 0xFF;
		int tr = blendColor & 0x1F;
		int tg = (blendColor >> 5) & 0x1F;
		int tb = (blendColor >> 10) & 0x1F;
		if (offset + count <= gPlttBufferFaded.Length)
		{
			for (int i = 0; i < count; i++)
			{
				int index = i + offset;
				ushort num = gPlttBufferUnfaded[index];
				int r = num & 0x1F;
				int g = (num >> 5) & 0x1F;
				int b = (num >> 10) & 0x1F;
				gPlttBufferFaded[index] = (ushort)RGB(r + ((tr - r) * c >> 4), g + ((tg - g) * c >> 4), b + ((tb - b) * c >> 4));
			}
		}
	}

	/// <summary>The GlowColor macro of pokemon_animation.c.</summary>
	private void GlowColor(Sprite sprite, int color, int colorIncrement, int speed)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
		}
		if (sprite.data[2] > 128)
		{
			BlendPalette(sprite.data[7], 16, 0, color);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.data[6] = Sin(sprite.data[2], colorIncrement);
			BlendPalette(sprite.data[7], 16, sprite.data[6], color);
		}
		sprite.data[2] += speed;
	}

	/// <summary>
	/// BIOS ObjAffineSet for one entry, written the way the emulator used for the comparison with the game (mGBA) does it:
	/// 256 steps of rotation, float maths, results truncated toward zero. A real BIOS can differ from it by 1 in a matrix entry.
	/// </summary>
	public static void ObjAffineSet(short xScale, short yScale, ushort rotation, out short a, out short b, out short c, out short d)
	{
		float sx = (float)xScale / 256f;
		float sy = (float)yScale / 256f;
		float x = (float)((double)((float)(rotation >> 8) / 128f) * Math.PI);
		float cos = MathF.Cos(x);
		float num = MathF.Sin(x);
		float fa = cos;
		float fd = cos;
		float fb = num;
		float fc = num;
		fa *= sx;
		fb *= 0f - sx;
		fc *= sy;
		fd *= sy;
		a = (short)(int)(fa * 256f);
		b = (short)(int)(fb * 256f);
		c = (short)(int)(fc * 256f);
		d = (short)(int)(fd * 256f);
	}

	private void SetOamMatrix(int matrixNum, short a, short b, short c, short d)
	{
		gOamMatrices[matrixNum * 4] = a;
		gOamMatrices[matrixNum * 4 + 1] = b;
		gOamMatrices[matrixNum * 4 + 2] = c;
		gOamMatrices[matrixNum * 4 + 3] = d;
	}

	private static int ConvertScaleParam(int scale)
	{
		short s = (short)scale;
		if (s != 0)
		{
			return (short)(65536 / s);
		}
		return 0;
	}

	private void SetAffineData(Sprite sprite, int xScale, int yScale, int rotation)
	{
		ObjAffineSet((short)xScale, (short)yScale, (ushort)rotation, out var a, out var b, out var c, out var d);
		SetOamMatrix(sprite.oam.matrixNum, a, b, c, d);
	}

	private void HandleSetAffineData(Sprite sprite, int xScale, int yScale, int rotation)
	{
		short xs = (short)xScale;
		ushort rot = (ushort)rotation;
		if (sprite.sDontFlip == 0)
		{
			xs *= -1;
			rot = (ushort)(rot * -1);
		}
		SetAffineData(sprite, xs, yScale, rot);
	}

	private void CalcCenterToCornerVec(Sprite sprite, int affineMode)
	{
		byte x = 224;
		byte y = 224;
		if ((affineMode & 2) != 0)
		{
			x *= 2;
			y *= 2;
		}
		sprite.centerToCornerVecX = (sbyte)x;
		sprite.centerToCornerVecY = (sbyte)y;
	}

	private void StartSpriteAffineAnim(Sprite sprite, int animNum)
	{
		sprite.affineAnimNum = animNum;
		sprite.affineAnimBeginning = true;
	}

	private void InitSpriteAffineAnim(Sprite sprite)
	{
		CalcCenterToCornerVec(sprite, sprite.oam.affineMode);
		sprite.oam.matrixNum = 0;
		sprite.affineAnimBeginning = true;
	}

	private void FreeOamMatrix(int matrixNum)
	{
		SetOamMatrix(matrixNum, 256, 0, 0, 256);
	}

	private void HandleStartAffineAnim(Sprite sprite)
	{
		sprite.oam.affineMode = 3;
		if (sIsSummaryAnim == 1)
		{
			InitSpriteAffineAnim(sprite);
		}
		if (sprite.sDontFlip == 0)
		{
			StartSpriteAffineAnim(sprite, 1);
		}
		else
		{
			StartSpriteAffineAnim(sprite, 0);
		}
		CalcCenterToCornerVec(sprite, sprite.oam.affineMode);
		sprite.affineAnimPaused = true;
	}

	private void TryFlipX(Sprite sprite)
	{
		if (sprite.sDontFlip == 0)
		{
			sprite.x2 *= -1;
		}
	}

	private void ResetSpriteAfterAnim(Sprite sprite)
	{
		sprite.oam.affineMode = 1;
		CalcCenterToCornerVec(sprite, sprite.oam.affineMode);
		if (sIsSummaryAnim == 1)
		{
			sprite.hFlip = sprite.sDontFlip == 0;
			FreeOamMatrix(sprite.oam.matrixNum);
			sprite.oam.affineMode = 0;
		}
	}

	/// <summary>BeginAffineAnim: the first frame of sMonAffineAnim_0/1 (scale 256 or -256, no rotation) replaces the matrix.</summary>
	private void BeginAffineAnim(Sprite sprite)
	{
		if ((sprite.oam.affineMode & 1) != 0)
		{
			sprite.affineAnimBeginning = false;
			ObjAffineSet((short)ConvertScaleParam((sprite.affineAnimNum == 1) ? (-256) : 256), (short)ConvertScaleParam(256), 0, out var a, out var b, out var c, out var d);
			SetOamMatrix(sprite.oam.matrixNum, a, b, c, d);
		}
	}

	private void SpriteCallbackDummy(Sprite sprite)
	{
	}

	private void SetPosForRotation(Sprite sprite, int index, int amplitudeX, int amplitudeY)
	{
		int ax = (short)amplitudeX;
		int ay = (short)amplitudeY;
		int idx = (ushort)index;
		ax *= -1;
		ay *= -1;
		int xAdder = (short)(Cos(idx, ax) - Sin(idx, ay));
		int yAdder = (short)(Cos(idx, ay) + Sin(idx, ax));
		ax *= -1;
		ay *= -1;
		sprite.x2 = xAdder + ax;
		sprite.y2 = yAdder + ay;
	}

	private bool InitAnimData(int id)
	{
		if (id >= 4)
		{
			return false;
		}
		sAnims[id].rotation = 0;
		sAnims[id].delay = 0;
		sAnims[id].runs = 1;
		sAnims[id].speed = 0;
		sAnims[id].data = 0;
		return true;
	}

	private byte AddNewAnim()
	{
		sAnimIdx = (byte)((sAnimIdx + 1) % 4);
		InitAnimData(sAnimIdx);
		return sAnimIdx;
	}

	private FrameCommand CurrentCommand(Sprite sprite)
	{
		FrameCommand[] list = anims[sprite.animNum];
		if (sprite.animCmdIndex >= list.Length)
		{
			return FrameCommand.End;
		}
		return list[sprite.animCmdIndex];
	}

	private void SetImage(Sprite sprite, FrameCommand cmd)
	{
		int duration = cmd.Duration;
		if (duration != 0)
		{
			duration--;
		}
		sprite.animDelayCounter = duration;
		sprite.image = cmd.Value;
		if ((sprite.oam.affineMode & 1) == 0)
		{
			sprite.hFlip = cmd.HFlip;
			sprite.vFlip = cmd.VFlip;
		}
	}

	private void BeginAnim(Sprite sprite)
	{
		sprite.animCmdIndex = 0;
		sprite.animEnded = false;
		sprite.animLoopCounter = 0;
		FrameCommand cmd = CurrentCommand(sprite);
		if (cmd.Kind == 0)
		{
			sprite.animBeginning = false;
			SetImage(sprite, cmd);
		}
	}

	private void ContinueAnim(Sprite sprite)
	{
		if (sprite.animDelayCounter != 0)
		{
			if (!sprite.animPaused)
			{
				sprite.animDelayCounter--;
			}
			FrameCommand cmd = CurrentCommand(sprite);
			if ((sprite.oam.affineMode & 1) == 0)
			{
				sprite.hFlip = cmd.HFlip;
				sprite.vFlip = cmd.VFlip;
			}
		}
		else
		{
			if (sprite.animPaused)
			{
				return;
			}
			sprite.animCmdIndex++;
			FrameCommand cmd2 = CurrentCommand(sprite);
			switch (cmd2.Kind)
			{
			case 1:
				if (sprite.animLoopCounter != 0)
				{
					sprite.animLoopCounter--;
				}
				else
				{
					sprite.animLoopCounter = cmd2.Value;
				}
				JumpToTopOfAnimLoop(sprite);
				ContinueAnim(sprite);
				break;
			case 2:
				sprite.animCmdIndex = (byte)cmd2.Value;
				SetImage(sprite, CurrentCommand(sprite));
				break;
			case 3:
				sprite.animCmdIndex--;
				sprite.animEnded = true;
				break;
			default:
				SetImage(sprite, cmd2);
				break;
			}
		}
	}

	private void JumpToTopOfAnimLoop(Sprite sprite)
	{
		if (sprite.animLoopCounter != 0)
		{
			sprite.animCmdIndex--;
			while (!IsLoopEnd(sprite, sprite.animCmdIndex - 1) && sprite.animCmdIndex != 0)
			{
				sprite.animCmdIndex--;
			}
			sprite.animCmdIndex--;
		}
	}

	private bool IsLoopEnd(Sprite sprite, int index)
	{
		FrameCommand[] list = anims[sprite.animNum];
		if (index >= 0 && index < list.Length)
		{
			return list[index].Kind == 1;
		}
		return false;
	}

	/// <summary>void AnimateSprite(struct Sprite *sprite)</summary>
	private void AnimateSprite(Sprite sprite)
	{
		if (sprite.animBeginning)
		{
			BeginAnim(sprite);
		}
		else
		{
			ContinueAnim(sprite);
		}
		if (sprite.affineAnimBeginning)
		{
			BeginAffineAnim(sprite);
		}
	}

	private void StartSpriteAnim(Sprite sprite, int animNum)
	{
		sprite.animNum = animNum;
		sprite.animBeginning = true;
		sprite.animEnded = false;
	}

	/// <summary>
	/// Runs the game's code for the front animation of a species and records the sprite state of every game frame.
	/// The frame commands start on the first game frame and the movement on the later of the delay and the second game frame, like the battle's
	/// DoMonFrontSpriteAnimation does. The simulation ends when the game's task for the animation is done.
	/// </summary>
	public static PokemonAnimationSimulation Simulate(PokemonAnimationRequest request)
	{
		return new PokemonAnimationEngine().Run(request);
	}

	private PokemonAnimationSimulation Run(PokemonAnimationRequest request)
	{
		PokemonAnimationSimulation result = new PokemonAnimationSimulation();
		List<AnimFrameState> states = new List<AnimFrameState>();
		List<ushort[]> palettes = new List<ushort[]>();
		int paletteNum = Math.Max(0, Math.Min(15, request.PaletteNum));
		sprite.oam.paletteNum = paletteNum;
		int paletteBase = OBJ_PLTT_ID(paletteNum);
		for (int i = 0; i < 16; i++)
		{
			ushort color = (ushort)((request.Palette != null && i < request.Palette.Length) ? request.Palette[i] : 0);
			gPlttBufferUnfaded[paletteBase + i] = color;
			gPlttBufferFaded[paletteBase + i] = color;
		}
		List<FrameCommand> list = new List<FrameCommand>();
		if (request.FrameCommands != null && request.FrameCommands.Count > 0)
		{
			foreach (FrameCommand cmd in request.FrameCommands)
			{
				list.Add(cmd);
				if (cmd.Kind == 3)
				{
					break;
				}
			}
			if (list.Count == 0 || list[list.Count - 1].Kind != 3)
			{
				list.Add(FrameCommand.End);
			}
		}
		anims = new FrameCommand[2][]
		{
			new FrameCommand[2]
			{
				FrameCommand.Frame(0, 0),
				FrameCommand.End
			},
			(list.Count > 0) ? list.ToArray() : new FrameCommand[2]
			{
				FrameCommand.Frame(0, 0),
				FrameCommand.End
			}
		};
		sprite.oam.affineMode = 1;
		sprite.oam.matrixNum = 0;
		CalcCenterToCornerVec(sprite, sprite.oam.affineMode);
		SetOamMatrix(0, 256, 0, 0, 256);
		sprite.data[0] = 0;
		sprite.callback = dummyCallback;
		sprite.animBeginning = false;
		sprite.animEnded = true;
		Action<Sprite> movement = GetMonAnimFunction(request.AnimId);
		result.UnknownAnimId = movement == null;
		if (movement == null)
		{
			movement = WaitAnimEnd;
		}
		bool hasFrameList = list.Count > 0;
		bool tasksFirst = request.TasksRunBeforeSprites;
		List<short[]> spriteData = (request.RecordSpriteData ? new List<short[]>() : null);
		int max = Math.Max(1, request.MaxGameFrames);
		int delayLeft = request.Delay;
		bool delayTask = false;
		bool handleTask = false;
		bool handleStarted = false;
		int savedPaletteNum = 0;
		int savedSpeciesId = 0;
		int lastPalette = -1;
		try
		{
			for (int frame = 0; frame < max; frame++)
			{
				if (frame == 0)
				{
					if (hasFrameList)
					{
						StartSpriteAnim(sprite, 1);
					}
					if (request.Delay != 0)
					{
						delayTask = true;
					}
					else
					{
						handleTask = true;
					}
				}
				if (tasksFirst)
				{
					RunTasks();
				}
				sprite.callback(sprite);
				AnimateSprite(sprite);
				if (!tasksFirst)
				{
					RunTasks();
				}
				if (lastPalette < 0 || !SamePalette(palettes[lastPalette], paletteBase))
				{
					ushort[] snapshot = new ushort[16];
					Array.Copy(gPlttBufferFaded, paletteBase, snapshot, 0, 16);
					palettes.Add(snapshot);
					lastPalette = palettes.Count - 1;
				}
				int m = sprite.oam.matrixNum * 4;
				states.Add(new AnimFrameState(sprite.image, sprite.x2, sprite.y2, sprite.centerToCornerVecX, sprite.centerToCornerVecY, sprite.oam.affineMode, gOamMatrices[m], gOamMatrices[m + 1], gOamMatrices[m + 2], gOamMatrices[m + 3], sprite.invisible != 0, sprite.hFlip, sprite.vFlip, lastPalette));
				if (spriteData != null)
				{
					short[] record = new short[12];
					for (int j = 0; j < 8; j++)
					{
						record[j] = (short)sprite.data[j];
					}
					record[8] = (short)sprite.animNum;
					record[9] = sprite.animCmdIndex;
					record[10] = (short)sprite.animDelayCounter;
					record[11] = (short)(sprite.animEnded ? 1 : 0);
					spriteData.Add(record);
				}
				if (!handleStarted || sprite.callback != dummyCallback)
				{
					if (frame == max - 1)
					{
						result.HitFrameLimit = true;
					}
					continue;
				}
				break;
			}
		}
		catch (Exception ex) when (ex is DivideByZeroException || ex is IndexOutOfRangeException || ex is ArgumentOutOfRangeException)
		{
			result.Faulted = true;
		}
		result.Frames = states.ToArray();
		result.SpriteData = spriteData?.ToArray();
		result.Palettes = palettes.ToArray();
		result.OutOfRangeSineReads = outOfRangeSineReads;
		return result;
		void RunTasks()
		{
			if (delayTask && --delayLeft == 0)
			{
				delayTask = false;
				handleTask = true;
			}
			if (handleTask)
			{
				if (!handleStarted)
				{
					savedPaletteNum = sprite.oam.paletteNum;
					savedSpeciesId = sprite.data[2];
					sprite.sDontFlip = 1;
					sprite.data[0] = 0;
					for (int k = 2; k < 8; k++)
					{
						sprite.data[k] = 0;
					}
					sprite.callback = movement;
					sIsSummaryAnim = 0;
					handleStarted = true;
				}
				if (sprite.callback == dummyCallback)
				{
					sprite.data[0] = savedPaletteNum;
					sprite.data[2] = savedSpeciesId;
					sprite.data[1] = 0;
					handleTask = false;
				}
			}
		}
	}

	private bool SamePalette(ushort[] snapshot, int paletteBase)
	{
		for (int i = 0; i < 16; i++)
		{
			if (snapshot[i] != gPlttBufferFaded[paletteBase + i])
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>The movement function the game runs for a frontAnimId, or null if the id is not a movement.</summary>
	private Action<Sprite> GetMonAnimFunction(int id)
	{
		return id switch
		{
			0 => (Action<Sprite>)Anim_VerticalSquishBounce, 
			1 => Anim_CircularStretchTwice, 
			2 => Anim_HorizontalVibrate, 
			3 => Anim_HorizontalSlide, 
			4 => Anim_VerticalSlide, 
			5 => Anim_BounceRotateToSides, 
			6 => Anim_VerticalJumpsHorizontalJumps, 
			7 => Anim_RotateToSides, 
			8 => Anim_RotateToSides_Twice, 
			9 => Anim_GrowVibrate, 
			10 => Anim_ZigzagFast, 
			11 => Anim_SwingConcave, 
			12 => Anim_SwingConcave_Fast, 
			13 => Anim_SwingConvex, 
			14 => Anim_SwingConvex_Fast, 
			15 => Anim_HorizontalShake, 
			16 => Anim_VerticalShake, 
			17 => Anim_CircularVibrate, 
			18 => Anim_Twist, 
			19 => Anim_ShrinkGrow, 
			20 => Anim_CircleCounterclockwise, 
			21 => Anim_GlowBlack, 
			22 => Anim_HorizontalStretch, 
			23 => Anim_VerticalStretch, 
			24 => Anim_RisingWobble, 
			25 => Anim_VerticalShakeTwice, 
			26 => Anim_TipMoveForward, 
			27 => Anim_HorizontalPivot, 
			28 => Anim_VerticalSlideWobble, 
			29 => Anim_HorizontalSlideWobble, 
			30 => Anim_VerticalJumps_Big, 
			31 => Anim_Spin_Long, 
			32 => Anim_GlowOrange, 
			33 => Anim_GlowRed, 
			34 => Anim_GlowBlue, 
			35 => Anim_GlowYellow, 
			36 => Anim_GlowPurple, 
			37 => Anim_BackAndLunge, 
			38 => Anim_BackFlip, 
			39 => Anim_Flicker, 
			40 => Anim_BackFlipBig, 
			41 => Anim_FrontFlip, 
			42 => Anim_TumblingFrontFlip, 
			43 => Anim_Figure8, 
			44 => Anim_FlashYellow, 
			45 => Anim_SwingConcave_FastShort, 
			46 => Anim_SwingConvex_FastShort, 
			47 => Anim_RotateUpSlamDown, 
			48 => Anim_DeepVerticalSquishBounce, 
			49 => Anim_HorizontalJumps, 
			50 => Anim_HorizontalJumpsVerticalStretch, 
			51 => Anim_RotateToSides_Fast, 
			52 => Anim_RotateUpToSides, 
			53 => Anim_FlickerIncreasing, 
			54 => Anim_TipHopForward, 
			55 => Anim_PivotShake, 
			56 => Anim_TipAndShake, 
			57 => Anim_VibrateToCorners, 
			58 => Anim_GrowInStages, 
			59 => Anim_VerticalSpring, 
			60 => Anim_VerticalRepeatedSpring, 
			61 => Anim_SpringRising, 
			62 => Anim_HorizontalSpring, 
			63 => Anim_HorizontalRepeatedSpring_Slow, 
			64 => Anim_HorizontalSlideShrink, 
			65 => Anim_LungeGrow, 
			66 => Anim_CircleIntoBackground, 
			67 => Anim_RapidHorizontalHops, 
			68 => Anim_FourPetal, 
			69 => Anim_VerticalSquishBounce_Slow, 
			70 => Anim_HorizontalSlide_Slow, 
			71 => Anim_VerticalSlide_Slow, 
			72 => Anim_BounceRotateToSides_Small, 
			73 => Anim_BounceRotateToSides_Slow, 
			74 => Anim_BounceRotateToSides_SmallSlow, 
			75 => Anim_ZigzagSlow, 
			76 => Anim_HorizontalShake_Slow, 
			77 => Anim_VertialShake_Slow, 
			78 => Anim_Twist_Twice, 
			79 => Anim_CircleCounterclockwise_Slow, 
			80 => Anim_VerticalShakeTwice_Slow, 
			81 => Anim_VerticalSlideWobble_Small, 
			82 => Anim_VerticalJumps_Small, 
			83 => Anim_Spin, 
			84 => Anim_TumblingFrontFlip_Twice, 
			85 => Anim_DeepVerticalSquishBounce_Twice, 
			86 => Anim_HorizontalJumpsVerticalStretch_Twice, 
			87 => Anim_VerticalShakeBack, 
			88 => Anim_VerticalShakeBack_Slow, 
			89 => Anim_VerticalShakeHorizontalSlide_Slow, 
			90 => Anim_VerticalStretchBothEnds_Slow, 
			91 => Anim_HorizontalStretchFar_Slow, 
			92 => Anim_VerticalShakeLowTwice, 
			93 => Anim_HorizontalShake_Fast, 
			94 => Anim_HorizontalSlide_Fast, 
			95 => Anim_HorizontalVibrate_Fast, 
			96 => Anim_HorizontalVibrate_Fastest, 
			97 => Anim_VerticalShakeBack_Fast, 
			98 => Anim_VerticalShakeLowTwice_Slow, 
			99 => Anim_VerticalShakeLowTwice_Fast, 
			100 => Anim_CircleCounterclockwise_Long, 
			101 => Anim_GrowStutter_Slow, 
			102 => Anim_VerticalShakeHorizontalSlide, 
			103 => Anim_VerticalShakeHorizontalSlide_Fast, 
			104 => Anim_TriangleDown_Slow, 
			105 => Anim_TriangleDown, 
			106 => Anim_TriangleDown_Fast, 
			107 => Anim_Grow, 
			108 => Anim_Grow_Twice, 
			109 => Anim_HorizontalSpring_Fast, 
			110 => Anim_HorizontalSpring_Slow, 
			111 => Anim_HorizontalRepeatedSpring_Fast, 
			112 => Anim_HorizontalRepeatedSpring, 
			113 => Anim_ShrinkGrow_Fast, 
			114 => Anim_ShrinkGrow_Slow, 
			115 => Anim_VerticalStretchBothEnds, 
			116 => Anim_VerticalStretchBothEnds_Twice, 
			117 => Anim_HorizontalStretchFar_Twice, 
			118 => Anim_HorizontalStretchFar, 
			119 => Anim_GrowStutter_Twice, 
			120 => Anim_GrowStutter, 
			121 => Anim_ConcaveArcLarge_Slow, 
			122 => Anim_ConcaveArcLarge, 
			123 => Anim_ConcaveArcLarge_Twice, 
			124 => Anim_ConvexDoubleArc_Slow, 
			125 => Anim_ConvexDoubleArc, 
			126 => Anim_ConvexDoubleArc_Twice, 
			127 => Anim_ConcaveArcSmall_Slow, 
			128 => Anim_ConcaveArcSmall, 
			129 => Anim_ConcaveArcSmall_Twice, 
			130 => Anim_HorizontalDip, 
			131 => Anim_HorizontalDip_Fast, 
			132 => Anim_HorizontalDip_Twice, 
			133 => Anim_ShrinkGrowVibrate_Fast, 
			134 => Anim_ShrinkGrowVibrate, 
			135 => Anim_ShrinkGrowVibrate_Slow, 
			136 => Anim_JoltRight_Fast, 
			137 => Anim_JoltRight, 
			138 => Anim_JoltRight_Slow, 
			139 => Anim_ShakeFlashYellow_Fast, 
			140 => Anim_ShakeFlashYellow, 
			141 => Anim_ShakeFlashYellow_Slow, 
			142 => Anim_ShakeGlowRed_Fast, 
			143 => Anim_ShakeGlowRed, 
			144 => Anim_ShakeGlowRed_Slow, 
			145 => Anim_ShakeGlowGreen_Fast, 
			146 => Anim_ShakeGlowGreen, 
			147 => Anim_ShakeGlowGreen_Slow, 
			148 => Anim_ShakeGlowBlue_Fast, 
			149 => Anim_ShakeGlowBlue, 
			150 => Anim_ShakeGlowBlue_Slow, 
			151 => Anim_ShakeGlowBlack_Slow, 
			152 => Anim_ShakeGlowWhite_Slow, 
			153 => Anim_ShakeGlowPurple_Slow, 
			_ => null, 
		};
	}

	private void Anim_CircularStretchTwice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 40)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short var_ = (short)(sprite.data[2] * 512 / 40 % 256);
			sprite.data[4] = Sin(var_, 32) + 256;
			sprite.data[5] = Cos(var_, 32) + 256;
			HandleSetAffineData(sprite, sprite.data[4], sprite.data[5], 0);
		}
		sprite.data[2]++;
	}

	private void Anim_HorizontalVibrate(Sprite sprite)
	{
		if (sprite.data[2] > 40)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(((sprite.data[2] & 1) == 0) ? 1 : (-1));
			sprite.x2 = Sin(sprite.data[2] * 128 / 40 % 256, 6) * sign;
		}
		sprite.data[2]++;
	}

	private void HorizontalSlide(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > sprite.data[0])
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sprite.x2 = Sin(sprite.data[2] * 384 / sprite.data[0] % 256, 6);
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_HorizontalSlide(Sprite sprite)
	{
		sprite.data[0] = 40;
		HorizontalSlide(sprite);
		sprite.callback = HorizontalSlide;
	}

	private void VerticalSlide(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > sprite.data[0])
		{
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
		}
		else
		{
			sprite.y2 = -Sin(sprite.data[2] * 384 / sprite.data[0] % 256, 6);
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_VerticalSlide(Sprite sprite)
	{
		sprite.data[0] = 40;
		VerticalSlide(sprite);
		sprite.callback = VerticalSlide;
	}

	private void VerticalJumps(Sprite sprite)
	{
		int counter = sprite.data[2];
		if (counter > 384)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
			sprite.y2 = 0;
		}
		else
		{
			switch ((short)(counter / 128))
			{
			case 0:
			case 1:
				sprite.y2 = -Sin(counter % 128, sprite.data[0] * 2);
				break;
			case 2:
			case 3:
				counter -= 256;
				sprite.y2 = -Sin(counter, sprite.data[0] * 3);
				break;
			}
		}
		sprite.data[2] += 12;
	}

	private void Anim_VerticalJumps_Big(Sprite sprite)
	{
		sprite.data[0] = 4;
		VerticalJumps(sprite);
		sprite.callback = VerticalJumps;
	}

	private void Anim_VerticalJumpsHorizontalJumps(Sprite sprite)
	{
		int counter = sprite.data[2];
		if (counter > 768)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
			sprite.y2 = 0;
		}
		else
		{
			switch ((short)(counter / 128))
			{
			case 0:
			case 1:
				sprite.x2 = 0;
				break;
			case 2:
				counter = 0;
				break;
			case 3:
				sprite.x2 = -(counter % 128 * 8) / 128;
				break;
			case 4:
				sprite.x2 = counter % 128 / 8 - 8;
				break;
			case 5:
				sprite.x2 = -(counter % 128 * 8) / 128 + 8;
				break;
			}
			sprite.y2 = -Sin(counter % 128, 8);
		}
		sprite.data[2] += 12;
	}

	private void Anim_GrowVibrate(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 40)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short index = (short)(sprite.data[2] * 256 / 40 % 256);
			if (sprite.data[2] % 2 == 0)
			{
				sprite.data[4] = Sin(index, 32) + 256;
				sprite.data[5] = Sin(index, 32) + 256;
			}
			else
			{
				sprite.data[4] = Sin(index, 8) + 256;
				sprite.data[5] = Sin(index, 8) + 256;
			}
			HandleSetAffineData(sprite, sprite.data[4], sprite.data[5], 0);
		}
		sprite.data[2]++;
	}

	private void Zigzag(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			sprite.data[3] = 0;
		}
		if (sZigzagData[sprite.data[3]][2] == sprite.data[2])
		{
			if (sZigzagData[sprite.data[3]][2] == 0)
			{
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[3]++;
				sprite.data[2] = 0;
			}
		}
		if (sZigzagData[sprite.data[3]][2] == 0)
		{
			sprite.callback = WaitAnimEnd;
			return;
		}
		sprite.x2 += sZigzagData[sprite.data[3]][0];
		sprite.y2 += sZigzagData[sprite.data[3]][1];
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_ZigzagFast(Sprite sprite)
	{
		Zigzag(sprite);
		sprite.callback = Zigzag;
	}

	private void HorizontalShake(Sprite sprite)
	{
		int counter = sprite.data[2];
		if (counter > 2304)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sprite.x2 = Sin(counter % 256, sprite.data[7]);
		}
		sprite.data[2] += sprite.data[0];
	}

	private void Anim_HorizontalShake(Sprite sprite)
	{
		sprite.data[0] = 60;
		sprite.data[7] = 3;
		HorizontalShake(sprite);
		sprite.callback = HorizontalShake;
	}

	private void VerticalShake(Sprite sprite)
	{
		int counter = sprite.data[2];
		if (counter > 2304)
		{
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
		}
		else
		{
			sprite.y2 = Sin(counter % 256, 3);
		}
		sprite.data[2] += sprite.data[0];
	}

	private void Anim_VerticalShake(Sprite sprite)
	{
		sprite.data[0] = 60;
		VerticalShake(sprite);
		sprite.callback = VerticalShake;
	}

	private void Anim_CircularVibrate(Sprite sprite)
	{
		if (sprite.data[2] > 512)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
			sprite.y2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(((sprite.data[2] & 1) == 0) ? 1 : (-1));
			int amplitude = Sin(sprite.data[2] / 4, 8);
			int index = sprite.data[2] % 256;
			sprite.y2 = Sin(index, amplitude) * sign;
			sprite.x2 = Cos(index, amplitude) * sign;
		}
		sprite.data[2] += 9;
	}

	private void Twist(Sprite sprite)
	{
		short id = (short)sprite.data[0];
		if (sAnims[id].delay != 0)
		{
			sAnims[id].delay--;
			return;
		}
		if (sprite.data[2] == 0 && sAnims[id].data == 0)
		{
			HandleStartAffineAnim(sprite);
			sAnims[id].data++;
		}
		if (sprite.data[2] > sAnims[id].rotation)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			if (sAnims[id].runs > 1)
			{
				sAnims[id].runs--;
				sAnims[id].delay = 10;
				sprite.data[2] = 0;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
		}
		else
		{
			sprite.data[6] = Sin(sprite.data[2] % 256, 4096);
			HandleSetAffineData(sprite, 256, 256, sprite.data[6]);
		}
		sprite.data[2] += 16;
	}

	private void Anim_Twist(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 512;
		sAnims[id].delay = 0;
		Twist(sprite);
		sprite.callback = Twist;
	}

	private void Spin(Sprite sprite)
	{
		byte id = (byte)sprite.data[0];
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > sAnims[id].delay)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.data[6] = 65536 / sAnims[id].data * sprite.data[2];
			HandleSetAffineData(sprite, 256, 256, sprite.data[6]);
		}
		sprite.data[2]++;
	}

	private void Anim_Spin_Long(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].delay = 60;
		sAnims[id].data = 20;
		Spin(sprite);
		sprite.callback = Spin;
	}

	private void CircleCounterclockwise(Sprite sprite)
	{
		byte id = (byte)sprite.data[0];
		TryFlipX(sprite);
		if (sprite.data[2] > sAnims[id].rotation)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short index = (short)((sprite.data[2] + 192) % 256);
			sprite.x2 = -Cos(index, sAnims[id].data * 2);
			sprite.y2 = Sin(index, sAnims[id].data) + sAnims[id].data;
		}
		sprite.data[2] += sAnims[id].speed;
		TryFlipX(sprite);
	}

	private void Anim_CircleCounterclockwise(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 512;
		sAnims[id].data = 6;
		sAnims[id].speed = 24;
		CircleCounterclockwise(sprite);
		sprite.callback = CircleCounterclockwise;
	}

	private void Anim_GlowBlack(Sprite sprite)
	{
		GlowColor(sprite, 0, 16, 1);
	}

	private void Anim_HorizontalStretch(Sprite sprite)
	{
		short index1 = 0;
		short index2 = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 40)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			index2 = (short)(sprite.data[2] * 128 / 40);
			if (sprite.data[2] >= 10 && sprite.data[2] <= 29)
			{
				sprite.data[7] += 51;
				index1 = (short)(0xFF & sprite.data[7]);
			}
			if (sprite.sDontFlip == 0)
			{
				sprite.data[4] = Sin(index2, 40) - 256 + Sin(index1, 16);
			}
			else
			{
				sprite.data[4] = 256 - Sin(index2, 40) - Sin(index1, 16);
			}
			sprite.data[5] = Sin(index2, 16) + 256;
			SetAffineData(sprite, sprite.data[4], sprite.data[5], 0);
		}
		sprite.data[2]++;
	}

	private void Anim_VerticalStretch(Sprite sprite)
	{
		short posY = 0;
		short index1 = 0;
		short index2 = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 40)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			sprite.y2 = posY;
		}
		else
		{
			index2 = (short)(sprite.data[2] * 128 / 40);
			if (sprite.data[2] >= 10 && sprite.data[2] <= 29)
			{
				sprite.data[7] += 51;
				index1 = (short)(0xFF & sprite.data[7]);
			}
			if (sprite.sDontFlip == 0)
			{
				sprite.data[4] = -Sin(index2, 16) - 256;
			}
			else
			{
				sprite.data[4] = Sin(index2, 16) + 256;
			}
			sprite.data[5] = 256 - Sin(index2, 40) - Sin(index1, 8);
			if (sprite.data[5] != 256)
			{
				posY = (short)((256 - sprite.data[5]) / 8);
			}
			sprite.y2 = -posY;
			SetAffineData(sprite, sprite.data[4], sprite.data[5], 0);
		}
		sprite.data[2]++;
	}

	private void VerticalShakeTwice(Sprite sprite)
	{
		byte index = (byte)sprite.data[2];
		byte var7 = (byte)sprite.data[6];
		byte var8 = sVerticalShakeData[sprite.data[5]][0];
		byte var9 = sVerticalShakeData[sprite.data[5]][1];
		byte amplitude = 0;
		amplitude = (byte)((var8 != 254) ? ((byte)SafeDiv((var9 - var7) * var8, var9)) : 0);
		if (var8 == byte.MaxValue)
		{
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
			return;
		}
		sprite.y2 = Sin(index, amplitude);
		if (var7 == var9)
		{
			sprite.data[5]++;
			sprite.data[6] = 0;
		}
		else
		{
			sprite.data[2] += sprite.data[0];
			sprite.data[6]++;
		}
	}

	private void Anim_VerticalShakeTwice(Sprite sprite)
	{
		sprite.data[0] = 48;
		VerticalShakeTwice(sprite);
		sprite.callback = VerticalShakeTwice;
	}

	private void Anim_TipMoveForward(Sprite sprite)
	{
		byte counter = 0;
		TryFlipX(sprite);
		counter = (byte)sprite.data[2];
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 35)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			short index = (short)((counter - 10) * 128 / 20);
			if (counter < 10)
			{
				HandleSetAffineData(sprite, 256, 256, counter / 2 * 512);
			}
			else if (counter >= 10 && counter <= 29)
			{
				sprite.x2 = -Sin(index, 5);
			}
			else
			{
				HandleSetAffineData(sprite, 256, 256, (35 - counter) / 2 * 1024);
			}
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_HorizontalPivot(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 100)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short index = (short)(sprite.data[2] * 256 / 100);
			sprite.y2 = Sin(index, 10);
			HandleSetAffineData(sprite, 256, 256, Sin(index, 3276));
		}
		sprite.data[2]++;
	}

	private void VerticalSlideWobble(Sprite sprite)
	{
		int var_ = 0;
		short index = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 100)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			index = (short)(sprite.data[2] * 256 / 100);
			var_ = sprite.data[2] * 512 / 100;
			var_ &= 0xFF;
			sprite.y2 = Sin(index, sprite.data[0]);
			HandleSetAffineData(sprite, 256, 256, Sin(var_, 3276));
		}
		sprite.data[2]++;
	}

	private void Anim_VerticalSlideWobble(Sprite sprite)
	{
		sprite.data[0] = 10;
		VerticalSlideWobble(sprite);
		sprite.callback = VerticalSlideWobble;
	}

	private void RisingWobble(Sprite sprite)
	{
		int var_ = 0;
		short index = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 100)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			index = (short)(sprite.data[2] * 256 / 100);
			var_ = sprite.data[2] * 512 / 100;
			var_ &= 0xFF;
			sprite.y2 = -Sin(index / 2, sprite.data[0] * 2);
			HandleSetAffineData(sprite, 256, 256, Sin(var_, 3276));
		}
		sprite.data[2]++;
	}

	private void Anim_RisingWobble(Sprite sprite)
	{
		sprite.data[0] = 5;
		RisingWobble(sprite);
		sprite.callback = RisingWobble;
	}

	private void Anim_HorizontalSlideWobble(Sprite sprite)
	{
		short index = 0;
		TryFlipX(sprite);
		int var_ = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		if (sprite.data[2] > 100)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			index = (short)(sprite.data[2] * 256 / 100);
			var_ = sprite.data[2] * 512 / 100;
			var_ &= 0xFF;
			sprite.x2 = Sin(index, 8);
			HandleSetAffineData(sprite, 256, 256, Sin(var_, 3276));
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void VerticalSquishBounce(Sprite sprite)
	{
		short posY = 0;
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[3] = 0;
		}
		TryFlipX(sprite);
		if (sprite.data[2] > sprite.data[0] * 3)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short yScale = (short)(Sin(sprite.data[4], 32) + 256);
			if (sprite.data[2] > sprite.data[0] && sprite.data[2] < sprite.data[0] * 2)
			{
				sprite.data[3] += 128 / sprite.data[0];
			}
			if (yScale > 256)
			{
				posY = (short)((256 - yScale) / 8);
			}
			sprite.y2 = -Sin(sprite.data[3], 10) - posY;
			HandleSetAffineData(sprite, 256 - Sin(sprite.data[4], 32), yScale, 0);
			sprite.data[2]++;
			sprite.data[4] = (sprite.data[4] + 128 / sprite.data[0]) & 0xFF;
		}
		TryFlipX(sprite);
	}

	private void Anim_VerticalSquishBounce(Sprite sprite)
	{
		sprite.data[0] = 16;
		VerticalSquishBounce(sprite);
		sprite.callback = VerticalSquishBounce;
	}

	private void ShrinkGrow(Sprite sprite)
	{
		short posY = 0;
		if (sprite.data[2] > 128 / sprite.data[6] * sprite.data[7])
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			return;
		}
		short yScale = (short)(Sin(sprite.data[4], 32) + 256);
		if (yScale > 256)
		{
			posY = (short)((256 - yScale) / 8);
		}
		sprite.y2 = -posY;
		HandleSetAffineData(sprite, Sin(sprite.data[4], 48) + 256, yScale, 0);
		sprite.data[2]++;
		sprite.data[4] = (sprite.data[4] + sprite.data[6]) & 0xFF;
	}

	private void Anim_ShrinkGrow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 3;
			sprite.data[6] = 8;
		}
		ShrinkGrow(sprite);
	}

	private void BounceRotateToSides(Sprite sprite)
	{
		TryFlipX(sprite);
		byte structId = (byte)sprite.data[0];
		short var_ = (short)sAnims[structId].rotation;
		sbyte r9 = sBounceRotateToSidesData[sAnims[structId].data][sprite.data[4]][0];
		short r10 = (short)(sBounceRotateToSidesData[sAnims[structId].data][sprite.data[4]][1] - r9);
		int arrId = sAnims[structId].data;
		short r11 = (short)sprite.data[3];
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
		}
		if (sBounceRotateToSidesData[arrId][sprite.data[4]][2] == 0)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.y2 = -Sin(r11 * 128 / sBounceRotateToSidesData[arrId][sprite.data[4]][2], 10);
			sprite.x2 = r10 * r11 / sBounceRotateToSidesData[arrId][sprite.data[4]][2] + r9;
			ushort rotation = (ushort)(-(var_ * sprite.x2) / 8);
			HandleSetAffineData(sprite, 256, 256, rotation);
			if (r11 == sBounceRotateToSidesData[arrId][sprite.data[4]][2])
			{
				sprite.data[4]++;
				sprite.data[3] = 0;
			}
			else
			{
				sprite.data[3]++;
			}
		}
		TryFlipX(sprite);
	}

	private void Anim_BounceRotateToSides(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 4096;
		sAnims[id].data = sprite.data[6];
		BounceRotateToSides(sprite);
		sprite.callback = BounceRotateToSides;
	}

	private void Anim_GlowOrange(Sprite sprite)
	{
		GlowColor(sprite, RGB(31, 22, 0), 12, 2);
	}

	private void Anim_GlowRed(Sprite sprite)
	{
		GlowColor(sprite, 31, 12, 2);
	}

	private void Anim_GlowBlue(Sprite sprite)
	{
		GlowColor(sprite, 31744, 12, 2);
	}

	private void Anim_GlowYellow(Sprite sprite)
	{
		GlowColor(sprite, 1023, 12, 2);
	}

	private void Anim_GlowPurple(Sprite sprite)
	{
		GlowColor(sprite, 24600, 12, 2);
	}

	private void Anim_BackAndLunge(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.callback = BackAndLunge_0;
	}

	private void BackAndLunge_0(Sprite sprite)
	{
		TryFlipX(sprite);
		if (++sprite.x2 > 7)
		{
			sprite.x2 = 8;
			sprite.data[7] = 2;
			sprite.callback = BackAndLunge_1;
		}
		TryFlipX(sprite);
	}

	private void BackAndLunge_1(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 -= sprite.data[7];
		sprite.data[7]++;
		if (sprite.x2 <= 0)
		{
			byte var_ = (byte)sprite.data[7];
			sprite.data[6] = 0;
			short subResult = (short)sprite.x2;
			do
			{
				subResult -= var_;
				sprite.data[6]++;
				var_++;
			}
			while (subResult > -8);
			sprite.data[5] = 1;
			sprite.callback = BackAndLunge_2;
		}
		TryFlipX(sprite);
	}

	private void BackAndLunge_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 -= sprite.data[7];
		sprite.data[7]++;
		byte rotation = (byte)(sprite.data[5] * 6 / sprite.data[6]);
		if (++sprite.data[5] > sprite.data[6])
		{
			sprite.data[5] = sprite.data[6];
		}
		HandleSetAffineData(sprite, 256, 256, rotation * 256);
		if (sprite.x2 < -8)
		{
			sprite.x2 = -8;
			sprite.data[4] = 2;
			sprite.data[3] = 0;
			sprite.data[2] = rotation;
			sprite.callback = BackAndLunge_3;
		}
		TryFlipX(sprite);
	}

	private void BackAndLunge_3(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[3] > 11)
		{
			sprite.data[2] -= 2;
			if (sprite.data[2] < 0)
			{
				sprite.data[2] = 0;
			}
			HandleSetAffineData(sprite, 256, 256, sprite.data[2] << 8);
			if (sprite.data[2] == 0)
			{
				sprite.callback = BackAndLunge_4;
			}
		}
		else
		{
			sprite.x2 += sprite.data[4];
			sprite.data[4] *= -1;
			sprite.data[3]++;
		}
		TryFlipX(sprite);
	}

	private void BackAndLunge_4(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 += 2;
		if (sprite.x2 > 0)
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		TryFlipX(sprite);
	}

	private void Anim_BackFlip(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[3] = 0;
		sprite.callback = BackFlip_0;
	}

	private void BackFlip_0(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2++;
		sprite.y2--;
		if (sprite.x2 % 2 == 0 && sprite.data[3] <= 0)
		{
			sprite.data[3] = 10;
		}
		if (sprite.x2 > 7)
		{
			sprite.x2 = 8;
			sprite.y2 = -8;
			sprite.data[4] = 0;
			sprite.callback = BackFlip_1;
		}
		TryFlipX(sprite);
	}

	private void BackFlip_1(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 = Cos(sprite.data[4], 16) - 8;
		sprite.y2 = Sin(sprite.data[4], 16) - 8;
		if (sprite.data[4] > 63)
		{
			sprite.data[2] = 160;
			sprite.data[3] = 10;
			sprite.callback = BackFlip_2;
		}
		sprite.data[4] += 8;
		if (sprite.data[4] > 64)
		{
			sprite.data[4] = 64;
		}
		TryFlipX(sprite);
	}

	private void BackFlip_2(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[3] > 0)
		{
			sprite.data[3]--;
		}
		else
		{
			sprite.x2 = Cos(sprite.data[2], 5) - 4;
			sprite.y2 = -Sin(sprite.data[2], 5) + 4;
			sprite.data[2] -= 4;
			int rotation = sprite.data[2] - 32;
			HandleSetAffineData(sprite, 256, 256, rotation * 512);
			if (sprite.data[2] <= 32)
			{
				sprite.x2 = 0;
				sprite.y2 = 0;
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
		}
		TryFlipX(sprite);
	}

	private void Anim_Flicker(Sprite sprite)
	{
		if (sprite.data[3] > 0)
		{
			sprite.data[3]--;
			return;
		}
		sprite.data[4] = ((sprite.data[4] == 0) ? 1 : 0);
		sprite.invisible = sprite.data[4];
		if (++sprite.data[2] > 19)
		{
			sprite.invisible = 0;
			sprite.callback = WaitAnimEnd;
		}
		sprite.data[3] = 2;
	}

	private void Anim_BackFlipBig(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.callback = BackFlipBig_0;
	}

	private void BackFlipBig_0(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2--;
		sprite.y2++;
		if (sprite.x2 <= -16)
		{
			sprite.x2 = -16;
			sprite.y2 = 16;
			sprite.callback = BackFlipBig_1;
			sprite.data[2] = 160;
		}
		TryFlipX(sprite);
	}

	private void BackFlipBig_1(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[2] -= 4;
		sprite.x2 = Cos(sprite.data[2], 22);
		sprite.y2 = -Sin(sprite.data[2], 22);
		int rotation = sprite.data[2] - 32;
		HandleSetAffineData(sprite, 256, 256, rotation * 512);
		if (sprite.data[2] <= 32)
		{
			sprite.callback = BackFlipBig_2;
		}
		TryFlipX(sprite);
	}

	private void BackFlipBig_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2--;
		sprite.y2++;
		if (sprite.x2 <= 0)
		{
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		TryFlipX(sprite);
	}

	private void Anim_FrontFlip(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.callback = FrontFlip_0;
	}

	private void FrontFlip_0(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2++;
		sprite.y2--;
		if (sprite.x2 > 15)
		{
			sprite.data[2] = 0;
			sprite.callback = FrontFlip_1;
		}
		TryFlipX(sprite);
	}

	private void FrontFlip_1(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[2] += 16;
		if (sprite.x2 <= -16)
		{
			sprite.x2 = -16;
			sprite.y2 = 16;
			sprite.data[2] = 0;
			sprite.callback = FrontFlip_2;
		}
		else
		{
			sprite.x2 -= 2;
			sprite.y2 += 2;
		}
		HandleSetAffineData(sprite, 256, 256, sprite.data[2] << 8);
		TryFlipX(sprite);
	}

	private void FrontFlip_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2++;
		sprite.y2--;
		if (sprite.x2 >= 0)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		TryFlipX(sprite);
	}

	private void Anim_TumblingFrontFlip(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].speed = 2;
		TumblingFrontFlip(sprite);
		sprite.callback = TumblingFrontFlip;
	}

	private void TumblingFrontFlip(Sprite sprite)
	{
		if (sAnims[sprite.data[0]].delay != 0)
		{
			sAnims[sprite.data[0]].delay--;
			return;
		}
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			sprite.data[2]++;
			HandleStartAffineAnim(sprite);
			sprite.data[7] = sAnims[sprite.data[0]].speed;
			sprite.data[3] = -1;
			sprite.data[4] = -1;
			sprite.data[5] = 0;
			sprite.data[6] = 0;
		}
		sprite.x2 += sprite.data[7] * 2 * sprite.data[3];
		sprite.y2 += sprite.data[7] * sprite.data[4];
		sprite.data[6] += 8;
		if (sprite.x2 <= -16 || sprite.x2 >= 16)
		{
			sprite.x2 = sprite.data[3] * 16;
			sprite.data[3] *= -1;
			sprite.data[5]++;
		}
		else if (sprite.y2 <= -16 || sprite.y2 >= 16)
		{
			sprite.y2 = sprite.data[4] * 16;
			sprite.data[4] *= -1;
			sprite.data[5]++;
		}
		if (sprite.data[5] > 5 && sprite.x2 <= 0)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			if (sAnims[sprite.data[0]].runs > 1)
			{
				sAnims[sprite.data[0]].runs--;
				sprite.data[5] = 0;
				sprite.data[6] = 0;
				sAnims[sprite.data[0]].delay = 10;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
		}
		HandleSetAffineData(sprite, 256, 256, sprite.data[6] << 8);
		TryFlipX(sprite);
	}

	private void Anim_Figure8(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[6] = 0;
		sprite.data[7] = 0;
		sprite.callback = Figure8;
	}

	private void Figure8(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[6] += 4;
		sprite.x2 = -Sin(sprite.data[6], 16);
		sprite.y2 = -Sin((sprite.data[6] * 2) & 0xFF, 8);
		if (sprite.data[6] > 192 && sprite.data[7] == 1)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.data[7]++;
		}
		else if (sprite.data[6] > 64 && sprite.data[7] == 0)
		{
			HandleSetAffineData(sprite, -256, 256, 0);
			sprite.data[7]++;
		}
		if (sprite.data[6] > 255)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		TryFlipX(sprite);
	}

	private void Anim_FlashYellow(Sprite sprite)
	{
		if (++sprite.data[2] == 1)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[6] = 0;
			sprite.data[5] = 0;
			sprite.data[4] = 0;
		}
		if (sYellowFlashData[sprite.data[6]][1] == byte.MaxValue)
		{
			sprite.callback = WaitAnimEnd;
			return;
		}
		if (sprite.data[4] == 1)
		{
			if (sYellowFlashData[sprite.data[6]][0] != 0)
			{
				BlendPalette(sprite.data[7], 16, 16, 1023);
			}
			else
			{
				BlendPalette(sprite.data[7], 16, 0, 1023);
			}
			sprite.data[4] = 0;
		}
		if (sYellowFlashData[sprite.data[6]][1] == sprite.data[5])
		{
			sprite.data[4] = 1;
			sprite.data[5] = 0;
			sprite.data[6]++;
		}
		else
		{
			sprite.data[5]++;
		}
	}

	private void SwingConcave(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		TryFlipX(sprite);
		if (sprite.data[2] > sAnims[sprite.data[0]].data)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			if (sAnims[sprite.data[0]].runs > 1)
			{
				sAnims[sprite.data[0]].runs--;
				sprite.data[2] = 0;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
		}
		else
		{
			short index = (short)(sprite.data[2] * 256 / sAnims[sprite.data[0]].data);
			sprite.x2 = -Sin(index, 10);
			HandleSetAffineData(sprite, 256, 256, Sin(index, 3276));
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_SwingConcave_FastShort(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 50;
		SwingConcave(sprite);
		sprite.callback = SwingConcave;
	}

	private void SwingConvex(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
		}
		TryFlipX(sprite);
		if (sprite.data[2] > sAnims[sprite.data[0]].data)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			if (sAnims[sprite.data[0]].runs > 1)
			{
				sAnims[sprite.data[0]].runs--;
				sprite.data[2] = 0;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
		}
		else
		{
			short index = (short)(sprite.data[2] * 256 / sAnims[sprite.data[0]].data);
			sprite.x2 = -Sin(index, 10);
			HandleSetAffineData(sprite, 256, 256, -Sin(index, 3276));
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_SwingConvex_FastShort(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 50;
		SwingConvex(sprite);
		sprite.callback = SwingConvex;
	}

	private void Anim_RotateUpSlamDown(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[6] = -(14 * sprite.centerToCornerVecX / 10);
		sprite.data[7] = 128;
		sprite.callback = RotateUpSlamDown_0;
	}

	private void RotateUpSlamDown_0(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[7]--;
		sprite.x2 = sprite.data[6] + Cos(sprite.data[7], sprite.data[6]);
		sprite.y2 = -Sin(sprite.data[7], sprite.data[6]);
		HandleSetAffineData(sprite, 256, 256, sprite.data[7] - 128 << 8);
		if (sprite.data[7] <= 120)
		{
			sprite.data[7] = 120;
			sprite.data[3] = 0;
			sprite.callback = RotateUpSlamDown_1;
		}
		TryFlipX(sprite);
	}

	private void RotateUpSlamDown_1(Sprite sprite)
	{
		if (sprite.data[3] == 20)
		{
			sprite.callback = RotateUpSlamDown_2;
			sprite.data[3] = 0;
		}
		sprite.data[3]++;
	}

	private void RotateUpSlamDown_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[7] += 2;
		sprite.x2 = sprite.data[6] + Cos(sprite.data[7], sprite.data[6]);
		sprite.y2 = -Sin(sprite.data[7], sprite.data[6]);
		HandleSetAffineData(sprite, 256, 256, sprite.data[7] - 128 << 8);
		if (sprite.data[7] >= 128)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.data[2] = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = Anim_VerticalShake;
		}
		TryFlipX(sprite);
	}

	private void DeepVerticalSquishBounce(Sprite sprite)
	{
		if (sAnims[sprite.data[0]].delay != 0)
		{
			sAnims[sprite.data[0]].delay--;
			return;
		}
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 0;
			sprite.data[5] = 0;
			sprite.data[2] = 1;
		}
		if (sprite.data[5] == 0)
		{
			sprite.data[7] = Sin(sprite.data[4], 256);
			sprite.y2 = Sin(sprite.data[4], 16);
			sprite.data[6] = Sin(sprite.data[4], 32);
			HandleSetAffineData(sprite, 256 - sprite.data[6], 256 + sprite.data[7], 0);
			if (sprite.data[4] == 128)
			{
				sprite.data[4] = 0;
				sprite.data[5] = 1;
			}
		}
		else if (sprite.data[5] == 1)
		{
			sprite.data[7] = Sin(sprite.data[4], 32);
			sprite.y2 = -Sin(sprite.data[4], 8);
			sprite.data[6] = Sin(sprite.data[4], 128);
			HandleSetAffineData(sprite, 256 + sprite.data[6], 256 - sprite.data[7], 0);
			if (sprite.data[4] == 128)
			{
				if (sAnims[sprite.data[0]].runs > 1)
				{
					sAnims[sprite.data[0]].runs--;
					sAnims[sprite.data[0]].delay = 10;
					sprite.data[4] = 0;
					sprite.data[5] = 0;
				}
				else
				{
					HandleSetAffineData(sprite, 256, 256, 0);
					ResetSpriteAfterAnim(sprite);
					sprite.callback = WaitAnimEnd;
				}
			}
		}
		sprite.data[4] += sAnims[sprite.data[0]].rotation;
	}

	private void Anim_DeepVerticalSquishBounce(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 4;
		DeepVerticalSquishBounce(sprite);
		sprite.callback = DeepVerticalSquishBounce;
	}

	private void Anim_HorizontalJumps(Sprite sprite)
	{
		int counter = sprite.data[2];
		TryFlipX(sprite);
		if (counter > 512)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
			sprite.y2 = 0;
		}
		else
		{
			switch (sprite.data[2] / 128)
			{
			case 0:
				sprite.x2 = -(counter % 128 * 8) / 128;
				break;
			case 1:
				sprite.x2 = counter % 128 / 16 - 8;
				break;
			case 2:
				sprite.x2 = counter % 128 / 16;
				break;
			case 3:
				sprite.x2 = -(counter % 128 * 8) / 128 + 8;
				break;
			}
			sprite.y2 = -Sin(counter % 128, 8);
		}
		sprite.data[2] += 12;
		TryFlipX(sprite);
	}

	private void Anim_HorizontalJumpsVerticalStretch(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = -1;
		HandleStartAffineAnim(sprite);
		sprite.data[3] = 0;
		HorizontalJumpsVerticalStretch_0(sprite);
		sprite.callback = HorizontalJumpsVerticalStretch_0;
	}

	private void HorizontalJumpsVerticalStretch_0(Sprite sprite)
	{
		if (sAnims[sprite.data[0]].delay != 0)
		{
			sAnims[sprite.data[0]].delay--;
			return;
		}
		TryFlipX(sprite);
		int counter = sprite.data[2];
		if (sprite.data[2] > 128)
		{
			sprite.data[2] = 0;
			sprite.callback = HorizontalJumpsVerticalStretch_1;
		}
		else
		{
			int var_ = 8 * sAnims[sprite.data[0]].data;
			sprite.x2 = var_ * (counter % 128) / 128;
			sprite.y2 = -Sin(counter % 128, 8);
			sprite.data[2] += 12;
		}
		TryFlipX(sprite);
	}

	private void HorizontalJumpsVerticalStretch_1(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 48)
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.y2 = 0;
			sprite.data[2] = 0;
			sprite.callback = HorizontalJumpsVerticalStretch_2;
		}
		else
		{
			short yScale = (short)(Sin(sprite.data[4], 64) + 256);
			if (sprite.data[2] >= 16 && sprite.data[2] <= 31)
			{
				sprite.data[3] += 8;
				sprite.x2 -= sAnims[sprite.data[0]].data;
			}
			short yDelta = 0;
			if (yScale > 256)
			{
				yDelta = (short)((256 - yScale) / 8);
			}
			sprite.y2 = -Sin(sprite.data[3], 20) - yDelta;
			HandleSetAffineData(sprite, 256 - Sin(sprite.data[4], 32), yScale, 0);
			sprite.data[2]++;
			sprite.data[4] += 8;
			sprite.data[4] &= 255;
		}
		TryFlipX(sprite);
	}

	private void HorizontalJumpsVerticalStretch_2(Sprite sprite)
	{
		TryFlipX(sprite);
		int counter = sprite.data[2];
		if (counter > 128)
		{
			if (sAnims[sprite.data[0]].runs > 1)
			{
				sAnims[sprite.data[0]].runs--;
				sAnims[sprite.data[0]].delay = 10;
				sprite.data[3] = 0;
				sprite.data[2] = 0;
				sprite.data[4] = 0;
				sprite.callback = HorizontalJumpsVerticalStretch_0;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
			sprite.x2 = 0;
			sprite.y2 = 0;
		}
		else
		{
			int var_ = sAnims[sprite.data[0]].data;
			sprite.x2 = var_ * (counter % 128 * 8) / 128 + 8 * -var_;
			sprite.y2 = -Sin(counter % 128, 8);
		}
		sprite.data[2] += 12;
		TryFlipX(sprite);
	}

	private void RotateToSides(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
		}
		TryFlipX(sprite);
		if (sprite.data[7] > 254)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			if (sAnims[sprite.data[0]].runs > 1)
			{
				sAnims[sprite.data[0]].runs--;
				sprite.data[2] = 0;
				sprite.data[7] = 0;
			}
			else
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
			TryFlipX(sprite);
		}
		else
		{
			sprite.x2 = -Sin(sprite.data[7], 16);
			ushort rotation = (ushort)Sin(sprite.data[7], 32);
			HandleSetAffineData(sprite, 256, 256, rotation << 8);
			sprite.data[7] += sAnims[sprite.data[0]].rotation;
			TryFlipX(sprite);
		}
	}

	private void Anim_RotateToSides_Fast(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 4;
		RotateToSides(sprite);
		sprite.callback = RotateToSides;
	}

	private void Anim_RotateUpToSides(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
		}
		TryFlipX(sprite);
		if (sprite.data[7] > 254)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			TryFlipX(sprite);
		}
		else
		{
			sprite.x2 = -Sin(sprite.data[7], 16);
			sprite.y2 = -Sin(sprite.data[7] % 128, 16);
			ushort rotation = (ushort)Sin(sprite.data[7], 32);
			HandleSetAffineData(sprite, 256, 256, rotation << 8);
			sprite.data[7] += 8;
			TryFlipX(sprite);
		}
	}

	private void Anim_FlickerIncreasing(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = 0;
		}
		if (sprite.data[2] == sprite.data[7])
		{
			sprite.data[7] = 0;
			sprite.data[2]++;
			sprite.invisible = 0;
		}
		else
		{
			sprite.data[7]++;
			sprite.invisible = 1;
		}
		if (sprite.data[2] > 10)
		{
			sprite.invisible = 0;
			sprite.callback = WaitAnimEnd;
		}
	}

	private void Anim_TipHopForward(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[7] = 0;
		sprite.callback = TipHopForward_0;
	}

	private void TipHopForward_0(Sprite sprite)
	{
		if (sprite.data[7] > 31)
		{
			sprite.data[7] = 32;
			sprite.data[2] = 0;
			sprite.callback = TipHopForward_1;
		}
		else
		{
			sprite.data[7] += 4;
		}
		HandleSetAffineData(sprite, 256, 256, sprite.data[7] << 8);
	}

	private void TipHopForward_1(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 512)
		{
			sprite.callback = TipHopForward_2;
			sprite.data[6] = 0;
		}
		else
		{
			sprite.x2 = -(sprite.data[2] * 16) / 512;
			sprite.y2 = -Sin(sprite.data[2] % 128, 4);
			sprite.data[2] += 12;
		}
		TryFlipX(sprite);
	}

	private void TipHopForward_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[7] -= 2;
		if (sprite.data[7] < 0)
		{
			sprite.data[7] = 0;
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.x2 = -Sin(sprite.data[7] * 2, 16);
		}
		HandleSetAffineData(sprite, 256, 256, sprite.data[7] << 8);
		TryFlipX(sprite);
	}

	private void Anim_PivotShake(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		TryFlipX(sprite);
		if (sprite.data[7] > 255)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.data[7] = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.data[7] += 16;
			sprite.x2 = -Sin(sprite.data[7] % 128, 8);
			sprite.y2 = -Sin(sprite.data[7] % 128, 8);
		}
		ushort rotation = (ushort)Sin(sprite.data[7] % 128, 16);
		HandleSetAffineData(sprite, 256, 256, rotation << 8);
		TryFlipX(sprite);
	}

	private void Anim_TipAndShake(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[7] = 0;
		sprite.data[4] = 0;
		sprite.callback = TipAndShake_0;
	}

	private void TipAndShake_0(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[7] > 24)
		{
			if (++sprite.data[4] > 4)
			{
				sprite.data[4] = 0;
				sprite.callback = TipAndShake_1;
			}
		}
		else
		{
			sprite.data[7] += 2;
			sprite.x2 = Sin(sprite.data[7], 8);
			sprite.y2 = -Sin(sprite.data[7], 8);
		}
		HandleSetAffineData(sprite, 256, 256, -sprite.data[7] << 8);
		TryFlipX(sprite);
	}

	private void TipAndShake_1(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[7] > 32)
		{
			sprite.data[6] = 1;
			sprite.callback = TipAndShake_2;
		}
		else
		{
			sprite.data[7] += 2;
			sprite.x2 = Sin(sprite.data[7], 8);
			sprite.y2 = -Sin(sprite.data[7], 8);
		}
		HandleSetAffineData(sprite, 256, 256, -sprite.data[7] << 8);
		TryFlipX(sprite);
	}

	private void TipAndShake_2(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.data[7] += sprite.data[6] * 4;
		if (sprite.data[5] > 9)
		{
			sprite.data[7] = 32;
			sprite.callback = TipAndShake_3;
		}
		sprite.x2 = Sin(sprite.data[7], 8);
		sprite.y2 = -Sin(sprite.data[7], 8);
		if (sprite.data[7] <= 28 || sprite.data[7] >= 36)
		{
			sprite.data[6] *= -1;
			sprite.data[5]++;
		}
		HandleSetAffineData(sprite, 256, 256, -sprite.data[7] << 8);
		TryFlipX(sprite);
	}

	private void TipAndShake_3(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[7] <= 0)
		{
			sprite.data[7] = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.data[7] -= 2;
			sprite.x2 = Sin(sprite.data[7], 8);
			sprite.y2 = -Sin(sprite.data[7], 8);
		}
		HandleSetAffineData(sprite, 256, 256, -sprite.data[7] << 8);
		TryFlipX(sprite);
	}

	private void Anim_VibrateToCorners(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 40)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(((sprite.data[2] & 1) == 0) ? 1 : (-1));
			if (sprite.data[2] % 4 / 2 == 0)
			{
				sprite.x2 = Sin(sprite.data[2] * 128 / 40 % 256, 16) * sign;
				sprite.y2 = -sprite.x2;
			}
			else
			{
				sprite.x2 = -Sin(sprite.data[2] * 128 / 40 % 256, 16) * sign;
				sprite.y2 = sprite.x2;
			}
		}
		sprite.data[2]++;
		TryFlipX(sprite);
	}

	private void Anim_GrowInStages(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[5] = 0;
			sprite.data[6] = 0;
			sprite.data[7] = 0;
			sprite.data[2]++;
		}
		if (sprite.data[6] > 0)
		{
			sprite.data[6]--;
			if (sprite.data[5] != 3)
			{
				short scale = (short)(8 * sprite.data[6] / 20);
				scale = (short)Sin(sprite.data[7] - scale, 64);
				HandleSetAffineData(sprite, 256 - scale, 256 - scale, 0);
			}
		}
		else
		{
			short var_;
			if (sprite.data[5] == 3)
			{
				if (sprite.data[7] > 63)
				{
					sprite.data[7] = 64;
					HandleSetAffineData(sprite, 256, 256, 0);
					ResetSpriteAfterAnim(sprite);
					sprite.callback = WaitAnimEnd;
				}
				var_ = (short)Cos(sprite.data[7], 64);
			}
			else
			{
				var_ = (short)Sin(sprite.data[7], 64);
				if (sprite.data[7] > 63)
				{
					sprite.data[5] = 3;
					sprite.data[6] = 10;
					sprite.data[7] = 0;
				}
				else if (var_ > 48 && sprite.data[5] == 1)
				{
					sprite.data[5] = 2;
					sprite.data[6] = 20;
				}
				else if (var_ > 16 && sprite.data[5] == 0)
				{
					sprite.data[5] = 1;
					sprite.data[6] = 20;
				}
			}
			sprite.data[7] += 2;
			HandleSetAffineData(sprite, 256 - var_, 256 - var_, 0);
		}
		TryFlipX(sprite);
	}

	private void Anim_VerticalSpring(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		if (sprite.data[7] > 512)
		{
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.y2 = Sin(sprite.data[7] % 256, 8);
			sprite.data[7] += 8;
			short yScale = (short)Sin(sprite.data[7] % 128, 96);
			HandleSetAffineData(sprite, 256, yScale + 256, 0);
		}
	}

	private void Anim_VerticalRepeatedSpring(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		if (sprite.data[7] > 256)
		{
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.y2 = Sin(sprite.data[7], 16);
			sprite.data[7] += 4;
			short yScale = (short)Sin(sprite.data[7] % 64 * 2, 128);
			HandleSetAffineData(sprite, 256, yScale + 256, 0);
		}
	}

	private void Anim_SpringRising(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.callback = SpringRising_0;
		sprite.data[7] = 0;
	}

	private void SpringRising_0(Sprite sprite)
	{
		sprite.data[7] += 8;
		short yScale;
		if (sprite.data[7] > 63)
		{
			sprite.data[7] = 0;
			sprite.data[6] = 0;
			sprite.callback = SpringRising_1;
			yScale = (short)Sin(64, 128);
		}
		else
		{
			yScale = (short)Sin(sprite.data[7], 128);
		}
		HandleSetAffineData(sprite, 256, 256 + yScale, 0);
	}

	private void SpringRising_1(Sprite sprite)
	{
		sprite.data[7] += 4;
		short yScale;
		if (sprite.data[7] > 95)
		{
			yScale = (short)Cos(0, 128);
			sprite.data[7] = 0;
			sprite.data[6]++;
		}
		else
		{
			sprite.y2 = -(sprite.data[6] * 4) - Sin(sprite.data[7], 8);
			short sign;
			short index;
			if (sprite.data[7] > 63)
			{
				sign = -1;
				index = (short)(sprite.data[7] - 64);
			}
			else
			{
				sign = 1;
				index = 0;
			}
			yScale = (short)(Cos(index * 2 + sprite.data[7], 128) * sign);
		}
		HandleSetAffineData(sprite, 256, 256 + yScale, 0);
		if (sprite.data[6] == 3)
		{
			sprite.data[7] = 0;
			sprite.callback = SpringRising_2;
		}
	}

	private void SpringRising_2(Sprite sprite)
	{
		sprite.data[7] += 8;
		short yScale = (short)Cos(sprite.data[7], 128);
		sprite.y2 = -Cos(sprite.data[7], 12);
		if (sprite.data[7] > 63)
		{
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
		}
		HandleSetAffineData(sprite, 256, 256 + yScale, 0);
	}

	private void HorizontalSpring(Sprite sprite)
	{
		if (sprite.data[7] > sprite.data[5])
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			HandleSetAffineData(sprite, 256, 256, 0);
		}
		else
		{
			sprite.x2 = Sin(sprite.data[7] % 256, sprite.data[4]);
			sprite.data[7] += sprite.data[6];
			short xScale = (short)Sin(sprite.data[7] % 128, 96);
			HandleSetAffineData(sprite, 256 + xScale, 256, 0);
		}
	}

	private void Anim_HorizontalSpring(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 8;
			sprite.data[5] = 512;
			sprite.data[4] = 8;
		}
		HorizontalSpring(sprite);
	}

	private void HorizontalRepeatedSpring(Sprite sprite)
	{
		if (sprite.data[7] > sprite.data[5])
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
			HandleSetAffineData(sprite, 256, 256, 0);
		}
		else
		{
			sprite.x2 = Sin(sprite.data[7] % 256, sprite.data[4]);
			sprite.data[7] += sprite.data[6];
			short xScale = (short)Sin(sprite.data[7] % 64 * 2, 128);
			HandleSetAffineData(sprite, 256 + xScale, 256, 0);
		}
	}

	private void Anim_HorizontalRepeatedSpring_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 4;
			sprite.data[5] = 256;
			sprite.data[4] = 16;
		}
		HorizontalRepeatedSpring(sprite);
	}

	private void Anim_HorizontalSlideShrink(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		if (sprite.data[7] > 512)
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.x2 = Sin(sprite.data[7] % 256, 8);
			sprite.data[7] += 8;
			short scale = (short)Sin(sprite.data[7] % 128, 96);
			HandleSetAffineData(sprite, 256 + scale, 256 + scale, 0);
		}
		TryFlipX(sprite);
	}

	private void Anim_LungeGrow(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		if (sprite.data[7] > 512)
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.x2 = -Sin(sprite.data[7] % 256 / 2, 16);
			sprite.data[7] += 8;
			short scale = (short)(-Sin(sprite.data[7] % 256 / 2, 64));
			HandleSetAffineData(sprite, 256 + scale, 256 + scale, 0);
		}
		TryFlipX(sprite);
	}

	private void Anim_CircleIntoBackground(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
		}
		if (sprite.data[7] > 512)
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.x2 = -Sin(sprite.data[7] % 256, 8);
			sprite.data[7] += 8;
			short scale = (short)Sin(sprite.data[7] % 256 / 2, 96);
			HandleSetAffineData(sprite, 256 + scale, 256 + scale, 0);
		}
		TryFlipX(sprite);
	}

	private void Anim_RapidHorizontalHops(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 2048)
		{
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.callback = WaitAnimEnd;
			sprite.data[6] = 0;
		}
		else
		{
			switch ((short)(sprite.data[2] / 512 % 4))
			{
			case 0:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512;
				break;
			case 1:
				sprite.x2 = sprite.data[2] % 512 / 32 - 16;
				break;
			case 2:
				sprite.x2 = sprite.data[2] % 512 / 32;
				break;
			case 3:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512 + 16;
				break;
			}
			sprite.y2 = -Sin(sprite.data[2] % 128, 4);
			sprite.data[2] += 24;
		}
		TryFlipX(sprite);
	}

	private void Anim_FourPetal(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			sprite.data[6] = 0;
			sprite.data[7] = 64;
			sprite.data[2]++;
		}
		sprite.data[7] += 8;
		if (sprite.data[6] == 4)
		{
			if (sprite.data[7] > 63)
			{
				sprite.data[7] = 0;
				sprite.data[6]++;
			}
		}
		else if (sprite.data[7] > 127)
		{
			sprite.data[7] = 0;
			sprite.data[6]++;
		}
		switch (sprite.data[6])
		{
		case 1:
			sprite.x2 = -Cos(sprite.data[7], 8);
			sprite.y2 = Sin(sprite.data[7], 8) - 8;
			break;
		case 2:
			sprite.x2 = Sin(sprite.data[7] + 128, 8) + 8;
			sprite.y2 = -Cos(sprite.data[7], 8);
			break;
		case 3:
			sprite.x2 = Cos(sprite.data[7], 8);
			sprite.y2 = Sin(sprite.data[7] + 128, 8) + 8;
			break;
		case 0:
		case 4:
			sprite.x2 = Sin(sprite.data[7], 8) - 8;
			sprite.y2 = Cos(sprite.data[7], 8);
			break;
		default:
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.callback = WaitAnimEnd;
			break;
		}
		TryFlipX(sprite);
	}

	private void Anim_VerticalSquishBounce_Slow(Sprite sprite)
	{
		sprite.data[0] = 32;
		VerticalSquishBounce(sprite);
		sprite.callback = VerticalSquishBounce;
	}

	private void Anim_HorizontalSlide_Slow(Sprite sprite)
	{
		sprite.data[0] = 80;
		HorizontalSlide(sprite);
		sprite.callback = HorizontalSlide;
	}

	private void Anim_VerticalSlide_Slow(Sprite sprite)
	{
		sprite.data[0] = 80;
		VerticalSlide(sprite);
		sprite.callback = VerticalSlide;
	}

	private void Anim_BounceRotateToSides_Small(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 2048;
		sAnims[id].data = sprite.data[6];
		BounceRotateToSides(sprite);
		sprite.callback = BounceRotateToSides;
	}

	private void Anim_BounceRotateToSides_Slow(Sprite sprite)
	{
		sprite.data[6] = 1;
		Anim_BounceRotateToSides(sprite);
	}

	private void Anim_BounceRotateToSides_SmallSlow(Sprite sprite)
	{
		sprite.data[6] = 1;
		Anim_BounceRotateToSides_Small(sprite);
	}

	private void Anim_ZigzagSlow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[0] = 0;
		}
		if (sprite.data[0] <= 0)
		{
			Zigzag(sprite);
			sprite.data[0] = 1;
		}
		else
		{
			sprite.data[0]--;
		}
	}

	private void Anim_HorizontalShake_Slow(Sprite sprite)
	{
		sprite.data[0] = 30;
		sprite.data[7] = 3;
		HorizontalShake(sprite);
		sprite.callback = HorizontalShake;
	}

	private void Anim_VertialShake_Slow(Sprite sprite)
	{
		sprite.data[0] = 30;
		VerticalShake(sprite);
		sprite.callback = VerticalShake;
	}

	private void Anim_Twist_Twice(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 1024;
		sAnims[id].delay = 0;
		sAnims[id].runs = 2;
		Twist(sprite);
		sprite.callback = Twist;
	}

	private void Anim_CircleCounterclockwise_Slow(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 512;
		sAnims[id].data = 3;
		sAnims[id].speed = 12;
		CircleCounterclockwise(sprite);
		sprite.callback = CircleCounterclockwise;
	}

	private void Anim_VerticalShakeTwice_Slow(Sprite sprite)
	{
		sprite.data[0] = 24;
		VerticalShakeTwice(sprite);
		sprite.callback = VerticalShakeTwice;
	}

	private void Anim_VerticalSlideWobble_Small(Sprite sprite)
	{
		sprite.data[0] = 5;
		VerticalSlideWobble(sprite);
		sprite.callback = VerticalSlideWobble;
	}

	private void Anim_VerticalJumps_Small(Sprite sprite)
	{
		sprite.data[0] = 3;
		VerticalJumps(sprite);
		sprite.callback = VerticalJumps;
	}

	private void Anim_Spin(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].delay = 60;
		sAnims[id].data = 30;
		Spin(sprite);
		sprite.callback = Spin;
	}

	private void Anim_TumblingFrontFlip_Twice(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].speed = 1;
		sAnims[id].runs = 2;
		TumblingFrontFlip(sprite);
		sprite.callback = TumblingFrontFlip;
	}

	private void Anim_DeepVerticalSquishBounce_Twice(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 4;
		sAnims[id].runs = 2;
		DeepVerticalSquishBounce(sprite);
		sprite.callback = DeepVerticalSquishBounce;
	}

	private void Anim_HorizontalJumpsVerticalStretch_Twice(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 1;
		sAnims[id].runs = 2;
		HandleStartAffineAnim(sprite);
		sprite.data[3] = 0;
		HorizontalJumpsVerticalStretch_0(sprite);
		sprite.callback = HorizontalJumpsVerticalStretch_0;
	}

	private void Anim_RotateToSides(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 2;
		RotateToSides(sprite);
		sprite.callback = RotateToSides;
	}

	private void Anim_RotateToSides_Twice(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 4;
		sAnims[id].runs = 2;
		RotateToSides(sprite);
		sprite.callback = RotateToSides;
	}

	private void Anim_SwingConcave(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 100;
		SwingConcave(sprite);
		sprite.callback = SwingConcave;
	}

	private void Anim_SwingConcave_Fast(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 50;
		sAnims[id].runs = 2;
		SwingConcave(sprite);
		sprite.callback = SwingConcave;
	}

	private void Anim_SwingConvex(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 100;
		SwingConvex(sprite);
		sprite.callback = SwingConvex;
	}

	private void Anim_SwingConvex_Fast(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].data = 50;
		sAnims[id].runs = 2;
		SwingConvex(sprite);
		sprite.callback = SwingConvex;
	}

	private void VerticalShakeBack(Sprite sprite)
	{
		int counter = sprite.data[2];
		if (counter > 2304)
		{
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
		}
		else
		{
			sprite.y2 = Sin((counter + 192) % 256, sprite.data[7]) + sprite.data[7];
		}
		sprite.data[2] += sprite.data[0];
	}

	private void Anim_VerticalShakeBack(Sprite sprite)
	{
		sprite.data[0] = 60;
		sprite.data[7] = 3;
		VerticalShakeBack(sprite);
		sprite.callback = VerticalShakeBack;
	}

	private void Anim_VerticalShakeBack_Slow(Sprite sprite)
	{
		sprite.data[0] = 30;
		sprite.data[7] = 3;
		VerticalShakeBack(sprite);
		sprite.callback = VerticalShakeBack;
	}

	private void Anim_VerticalShakeHorizontalSlide_Slow(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 2048)
		{
			sprite.callback = WaitAnimEnd;
			sprite.data[6] = 0;
		}
		else
		{
			switch ((short)(sprite.data[2] / 512 % 4))
			{
			case 0:
				sprite.x2 = sprite.data[2] % 512 / 32;
				break;
			case 2:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512;
				break;
			case 1:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512 + 16;
				break;
			case 3:
				sprite.x2 = sprite.data[2] % 512 / 32 - 16;
				break;
			}
			sprite.y2 = Sin(sprite.data[2] % 128, 4);
			sprite.data[2] += 24;
		}
		TryFlipX(sprite);
	}

	private void VerticalStretchBothEnds(Sprite sprite)
	{
		short index1 = 0;
		short index2 = 0;
		if (sprite.data[5] > sprite.data[6])
		{
			sprite.y2 = 0;
			sprite.data[5] = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			if (sprite.data[4] <= 1)
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[4]--;
				sprite.data[7] = 0;
			}
			return;
		}
		index2 = (short)(sprite.data[5] * 128 / sprite.data[6]);
		byte cmpVal1 = (byte)(sprite.data[6] / 4);
		byte cmpVal2 = (byte)(cmpVal1 * 3);
		if (sprite.data[5] >= cmpVal1 && sprite.data[5] < cmpVal2)
		{
			sprite.data[7] += 51;
			index1 = (short)(sprite.data[7] & 0xFF);
		}
		short xScale = ((sprite.sDontFlip != 0) ? ((short)(256 + Sin(index2, 16))) : ((short)(-256 - Sin(index2, 16))));
		byte amplitude = (byte)sprite.data[3];
		short yScale = (short)(256 - Sin(index2, amplitude) - Sin(index1, amplitude / 5));
		SetAffineData(sprite, xScale, yScale, 0);
		sprite.data[5]++;
	}

	private void Anim_VerticalStretchBothEnds_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 40;
			sprite.data[3] = 40;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		VerticalStretchBothEnds(sprite);
	}

	private void HorizontalStretchFar(Sprite sprite)
	{
		short index1 = 0;
		if (sprite.data[5] > sprite.data[6])
		{
			sprite.data[5] = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			if (sprite.data[4] <= 1)
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[4]--;
				sprite.data[7] = 0;
			}
			return;
		}
		short index2 = (short)(sprite.data[5] * 128 / sprite.data[6]);
		byte cmpVal1 = (byte)(sprite.data[6] / 4);
		byte cmpVal2 = (byte)(cmpVal1 * 3);
		if (sprite.data[5] >= cmpVal1 && sprite.data[5] < cmpVal2)
		{
			sprite.data[7] += 51;
			index1 = (short)(sprite.data[7] & 0xFF);
		}
		byte amplitude = (byte)sprite.data[3];
		short xScale = ((sprite.sDontFlip != 0) ? ((short)(256 - Sin(index2, amplitude) - Sin(index1, amplitude / 5 * 2))) : ((short)(-256 + Sin(index2, amplitude) + Sin(index1, amplitude / 5 * 2))));
		SetAffineData(sprite, xScale, 256, 0);
		sprite.data[5]++;
	}

	private void Anim_HorizontalStretchFar_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 40;
			sprite.data[3] = 40;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		HorizontalStretchFar(sprite);
	}

	private void VerticalShakeLowTwice(Sprite sprite)
	{
		byte var8 = (byte)sprite.data[2];
		byte var9 = (byte)sprite.data[6];
		byte var10 = sVerticalShakeData[sprite.data[5]][0];
		if (var10 != byte.MaxValue)
		{
			var10 = (byte)sprite.data[7];
		}
		byte var11 = sVerticalShakeData[sprite.data[5]][1];
		byte var12 = 0;
		var12 = (byte)((sVerticalShakeData[sprite.data[5]][0] != 254) ? ((byte)SafeDiv((var11 - var9) * var10, var11)) : 0);
		if (var10 == byte.MaxValue)
		{
			sprite.callback = WaitAnimEnd;
			sprite.y2 = 0;
			return;
		}
		sprite.y2 = Sin((var8 + 192) % 256, var12) + var12;
		if (var9 == var11)
		{
			sprite.data[5]++;
			sprite.data[6] = 0;
		}
		else
		{
			sprite.data[2] += sprite.data[0];
			sprite.data[6]++;
		}
	}

	private void Anim_VerticalShakeLowTwice(Sprite sprite)
	{
		sprite.data[0] = 40;
		sprite.data[7] = 6;
		VerticalShakeLowTwice(sprite);
		sprite.callback = VerticalShakeLowTwice;
	}

	private void Anim_HorizontalShake_Fast(Sprite sprite)
	{
		sprite.data[0] = 70;
		sprite.data[7] = 6;
		HorizontalShake(sprite);
		sprite.callback = HorizontalShake;
	}

	private void Anim_HorizontalSlide_Fast(Sprite sprite)
	{
		sprite.data[0] = 20;
		HorizontalSlide(sprite);
		sprite.callback = HorizontalSlide;
	}

	private void Anim_HorizontalVibrate_Fast(Sprite sprite)
	{
		if (sprite.data[2] > 40)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(((sprite.data[2] & 1) == 0) ? 1 : (-1));
			sprite.x2 = Sin(sprite.data[2] * 128 / 40 % 256, 9) * sign;
		}
		sprite.data[2]++;
	}

	private void Anim_HorizontalVibrate_Fastest(Sprite sprite)
	{
		if (sprite.data[2] > 40)
		{
			sprite.callback = WaitAnimEnd;
			sprite.x2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(((sprite.data[2] & 1) == 0) ? 1 : (-1));
			sprite.x2 = Sin(sprite.data[2] * 128 / 40 % 256, 12) * sign;
		}
		sprite.data[2]++;
	}

	private void Anim_VerticalShakeBack_Fast(Sprite sprite)
	{
		sprite.data[0] = 70;
		sprite.data[7] = 6;
		VerticalShakeBack(sprite);
		sprite.callback = VerticalShakeBack;
	}

	private void Anim_VerticalShakeLowTwice_Slow(Sprite sprite)
	{
		sprite.data[0] = 24;
		sprite.data[7] = 6;
		VerticalShakeLowTwice(sprite);
		sprite.callback = VerticalShakeLowTwice;
	}

	private void Anim_VerticalShakeLowTwice_Fast(Sprite sprite)
	{
		sprite.data[0] = 56;
		sprite.data[7] = 9;
		VerticalShakeLowTwice(sprite);
		sprite.callback = VerticalShakeLowTwice;
	}

	private void Anim_CircleCounterclockwise_Long(Sprite sprite)
	{
		int num = (sprite.data[0] = AddNewAnim());
		byte id = (byte)num;
		sAnims[id].rotation = 1024;
		sAnims[id].data = 6;
		sAnims[id].speed = 24;
		CircleCounterclockwise(sprite);
		sprite.callback = CircleCounterclockwise;
	}

	private void GrowStutter(Sprite sprite)
	{
		short index1 = 0;
		short index2 = 0;
		if (sprite.data[5] > sprite.data[6])
		{
			sprite.y2 = 0;
			sprite.data[5] = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			if (sprite.data[4] <= 1)
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[4]--;
				sprite.data[7] = 0;
			}
			return;
		}
		index2 = (short)(sprite.data[5] * 128 / sprite.data[6]);
		byte cmpVal1 = (byte)(sprite.data[6] / 4);
		byte cmpVal2 = (byte)(cmpVal1 * 3);
		if (sprite.data[5] >= cmpVal1 && sprite.data[5] < cmpVal2)
		{
			sprite.data[7] += 51;
			index1 = (short)(sprite.data[7] & 0xFF);
		}
		byte amplitude = (byte)sprite.data[3];
		short xScale = ((sprite.sDontFlip != 0) ? ((short)(256 - Sin(index1, amplitude / 5 * 2) - Sin(index2, amplitude))) : ((short)(Sin(index2, amplitude) + (Sin(index1, amplitude / 5 * 2) - 256))));
		short yScale = (short)(256 - Sin(index1, amplitude / 5) - Sin(index2, amplitude));
		SetAffineData(sprite, xScale, yScale, 0);
		sprite.data[5]++;
	}

	private void Anim_GrowStutter_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 40;
			sprite.data[3] = 40;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		GrowStutter(sprite);
	}

	private void Anim_VerticalShakeHorizontalSlide(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 2048)
		{
			sprite.callback = WaitAnimEnd;
			sprite.data[6] = 0;
		}
		else
		{
			switch ((short)(sprite.data[2] / 512 % 4))
			{
			case 0:
				sprite.x2 = sprite.data[2] % 512 / 32;
				break;
			case 2:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512;
				break;
			case 1:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512 + 16;
				break;
			case 3:
				sprite.x2 = sprite.data[2] % 512 / 32 - 16;
				break;
			}
			sprite.y2 = Sin(sprite.data[2] % 128, 4);
			sprite.data[2] += 48;
		}
		TryFlipX(sprite);
	}

	private void Anim_VerticalShakeHorizontalSlide_Fast(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] > 2048)
		{
			sprite.callback = WaitAnimEnd;
			sprite.data[6] = 0;
		}
		else
		{
			switch ((short)(sprite.data[2] / 512 % 4))
			{
			case 0:
				sprite.x2 = sprite.data[2] % 512 / 32;
				break;
			case 2:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512;
				break;
			case 1:
				sprite.x2 = -(sprite.data[2] % 512 * 16) / 512 + 16;
				break;
			case 3:
				sprite.x2 = sprite.data[2] % 512 / 32 - 16;
				break;
			}
			sprite.y2 = Sin(sprite.data[2] % 96, 4);
			sprite.data[2] += 64;
		}
		TryFlipX(sprite);
	}

	private void TriangleDown(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			sprite.data[3] = 0;
		}
		if (sTriangleDownData[sprite.data[3]][2] / sprite.data[5] == sprite.data[2])
		{
			sprite.data[3]++;
			sprite.data[2] = 0;
		}
		if (sTriangleDownData[sprite.data[3]][2] / sprite.data[5] == 0)
		{
			if (--sprite.data[6] == 0)
			{
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[2] = 0;
			}
		}
		else
		{
			int amplitude = sprite.data[5];
			sprite.x2 += sTriangleDownData[sprite.data[3]][0] * amplitude;
			sprite.y2 += sTriangleDownData[sprite.data[3]][1] * sprite.data[5];
			sprite.data[2]++;
			TryFlipX(sprite);
		}
	}

	private void Anim_TriangleDown_Slow(Sprite sprite)
	{
		sprite.data[5] = 1;
		sprite.data[6] = 1;
		TriangleDown(sprite);
		sprite.callback = TriangleDown;
	}

	private void Anim_TriangleDown(Sprite sprite)
	{
		sprite.data[5] = 2;
		sprite.data[6] = 1;
		TriangleDown(sprite);
		sprite.callback = TriangleDown;
	}

	private void Anim_TriangleDown_Fast(Sprite sprite)
	{
		sprite.data[5] = 2;
		sprite.data[6] = 2;
		TriangleDown(sprite);
		sprite.callback = TriangleDown;
	}

	private void Grow(Sprite sprite)
	{
		if (sprite.data[7] > 255)
		{
			if (sprite.data[5] <= 1)
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
				HandleSetAffineData(sprite, 256, 256, 0);
			}
			else
			{
				sprite.data[5]--;
				sprite.data[7] = 0;
			}
		}
		else
		{
			sprite.data[7] += sprite.data[6];
			if (sprite.data[7] > 256)
			{
				sprite.data[7] = 256;
			}
			short scale = (short)Sin(sprite.data[7] / 2, 64);
			HandleSetAffineData(sprite, 256 - scale, 256 - scale, 0);
		}
	}

	private void Anim_Grow(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 4;
			sprite.data[5] = 1;
		}
		Grow(sprite);
		TryFlipX(sprite);
	}

	private void Anim_Grow_Twice(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 8;
			sprite.data[5] = 2;
		}
		Grow(sprite);
		TryFlipX(sprite);
	}

	private void Anim_HorizontalSpring_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 8;
			sprite.data[5] = 512;
			sprite.data[4] = 16;
		}
		HorizontalSpring(sprite);
	}

	private void Anim_HorizontalSpring_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 4;
			sprite.data[5] = 256;
			sprite.data[4] = 16;
		}
		HorizontalSpring(sprite);
	}

	private void Anim_HorizontalRepeatedSpring_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 8;
			sprite.data[5] = 512;
			sprite.data[4] = 16;
		}
		HorizontalRepeatedSpring(sprite);
	}

	private void Anim_HorizontalRepeatedSpring(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[2]++;
			sprite.data[7] = 0;
			sprite.data[6] = 8;
			sprite.data[5] = 512;
			sprite.data[4] = 8;
		}
		HorizontalRepeatedSpring(sprite);
	}

	private void Anim_ShrinkGrow_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 5;
			sprite.data[6] = 8;
		}
		ShrinkGrow(sprite);
	}

	private void Anim_ShrinkGrow_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 3;
			sprite.data[6] = 4;
		}
		ShrinkGrow(sprite);
	}

	private void Anim_VerticalStretchBothEnds(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 30;
			sprite.data[3] = 60;
			sprite.data[7] = 0;
		}
		VerticalStretchBothEnds(sprite);
	}

	private void Anim_VerticalStretchBothEnds_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 2;
			sprite.data[6] = 20;
			sprite.data[3] = 70;
			sprite.data[7] = 0;
		}
		VerticalStretchBothEnds(sprite);
	}

	private void Anim_HorizontalStretchFar_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 2;
			sprite.data[6] = 20;
			sprite.data[3] = 70;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		HorizontalStretchFar(sprite);
	}

	private void Anim_HorizontalStretchFar(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 30;
			sprite.data[3] = 60;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		HorizontalStretchFar(sprite);
	}

	private void Anim_GrowStutter_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 2;
			sprite.data[6] = 20;
			sprite.data[3] = 70;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		GrowStutter(sprite);
	}

	private void Anim_GrowStutter(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			HandleStartAffineAnim(sprite);
			sprite.data[4] = 1;
			sprite.data[6] = 30;
			sprite.data[3] = 60;
			sprite.data[5] = 0;
			sprite.data[7] = 0;
		}
		GrowStutter(sprite);
	}

	private void ConcaveArc(Sprite sprite)
	{
		if (sprite.data[7] > 255)
		{
			if (sprite.data[6] <= 1)
			{
				sprite.callback = WaitAnimEnd;
				sprite.x2 = 0;
				sprite.y2 = 0;
			}
			else
			{
				sprite.data[7] %= 256;
				sprite.data[6]--;
			}
			return;
		}
		sprite.x2 = -Sin(sprite.data[7], sprite.data[5]);
		sprite.y2 = Sin((sprite.data[7] + 192) % 256, sprite.data[4]);
		if (sprite.y2 > 0)
		{
			sprite.y2 *= -1;
		}
		sprite.y2 += sprite.data[4];
		sprite.data[7] += sprite.data[3];
	}

	private void Anim_ConcaveArcLarge_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 1;
			sprite.data[7] = 0;
			sprite.data[5] = 12;
			sprite.data[4] = 12;
			sprite.data[3] = 4;
		}
		ConcaveArc(sprite);
	}

	private void Anim_ConcaveArcLarge(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 1;
			sprite.data[7] = 0;
			sprite.data[5] = 12;
			sprite.data[4] = 12;
			sprite.data[3] = 6;
		}
		ConcaveArc(sprite);
	}

	private void Anim_ConcaveArcLarge_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 2;
			sprite.data[7] = 0;
			sprite.data[5] = 12;
			sprite.data[4] = 12;
			sprite.data[3] = 8;
		}
		ConcaveArc(sprite);
	}

	private void ConvexDoubleArc(Sprite sprite)
	{
		if (sprite.data[7] > 256)
		{
			if (sprite.data[6] <= sprite.data[4])
			{
				sprite.callback = WaitAnimEnd;
			}
			else
			{
				sprite.data[4]++;
				sprite.data[7] = 0;
			}
			sprite.x2 = 0;
			sprite.y2 = 0;
			return;
		}
		if (sprite.data[7] > 159)
		{
			if (sprite.data[7] > 256)
			{
				sprite.data[7] = 256;
			}
			sprite.y2 = -Sin(sprite.data[7] % 256, 8);
		}
		else if (sprite.data[7] > 95)
		{
			sprite.y2 = Sin(96, 6) - Sin((sprite.data[7] - 96) * 2, 4);
		}
		else
		{
			sprite.y2 = Sin(sprite.data[7], 6);
		}
		short posX = (short)(-Sin(sprite.data[7] / 2, sprite.data[5]));
		if (sprite.data[4] % 2 == 0)
		{
			posX *= -1;
		}
		sprite.x2 = posX;
		sprite.data[7] += sprite.data[3];
	}

	private void Anim_ConvexDoubleArc_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 2;
			sprite.data[7] = 0;
			sprite.data[5] = 16;
			sprite.data[4] = 1;
			sprite.data[3] = 4;
		}
		ConvexDoubleArc(sprite);
	}

	private void Anim_ConvexDoubleArc(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 2;
			sprite.data[7] = 0;
			sprite.data[5] = 16;
			sprite.data[4] = 1;
			sprite.data[3] = 6;
		}
		ConvexDoubleArc(sprite);
	}

	private void Anim_ConvexDoubleArc_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 3;
			sprite.data[7] = 0;
			sprite.data[5] = 16;
			sprite.data[4] = 1;
			sprite.data[3] = 8;
		}
		ConvexDoubleArc(sprite);
	}

	private void Anim_ConcaveArcSmall_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 1;
			sprite.data[7] = 0;
			sprite.data[5] = 4;
			sprite.data[4] = 6;
			sprite.data[3] = 4;
		}
		ConcaveArc(sprite);
	}

	private void Anim_ConcaveArcSmall(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 1;
			sprite.data[7] = 0;
			sprite.data[5] = 4;
			sprite.data[4] = 6;
			sprite.data[3] = 6;
		}
		ConcaveArc(sprite);
	}

	private void Anim_ConcaveArcSmall_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[2] = 1;
			sprite.data[6] = 2;
			sprite.data[7] = 0;
			sprite.data[5] = 4;
			sprite.data[4] = 6;
			sprite.data[3] = 8;
		}
		ConcaveArc(sprite);
	}

	private void SetHorizontalDip(Sprite sprite)
	{
		ushort index = (ushort)Sin(sprite.data[2] * 128 / sprite.data[7], sprite.data[5]);
		sprite.data[6] = -(index << 8);
		SetPosForRotation(sprite, index, sprite.data[4], 0);
		HandleSetAffineData(sprite, 256, 256, sprite.data[6]);
	}

	private void Anim_HorizontalDip(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 60;
			sprite.data[5] = 8;
			sprite.data[4] = -32;
			sprite.data[3] = 1;
			sprite.data[0] = 0;
		}
		if (sprite.data[2] > sprite.data[7])
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.data[0]++;
			if (sprite.data[3] <= sprite.data[0])
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
				return;
			}
			sprite.data[2] = 0;
		}
		else
		{
			SetHorizontalDip(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_HorizontalDip_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 90;
			sprite.data[5] = 8;
			sprite.data[4] = -32;
			sprite.data[3] = 1;
			sprite.data[0] = 0;
		}
		if (sprite.data[2] > sprite.data[7])
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.data[0]++;
			if (sprite.data[3] <= sprite.data[0])
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
				return;
			}
			sprite.data[2] = 0;
		}
		else
		{
			SetHorizontalDip(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_HorizontalDip_Twice(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.data[7] = 30;
			sprite.data[5] = 8;
			sprite.data[4] = -32;
			sprite.data[3] = 2;
			sprite.data[0] = 0;
		}
		if (sprite.data[2] > sprite.data[7])
		{
			HandleSetAffineData(sprite, 256, 256, 0);
			sprite.x2 = 0;
			sprite.y2 = 0;
			sprite.data[0]++;
			if (sprite.data[3] <= sprite.data[0])
			{
				ResetSpriteAfterAnim(sprite);
				sprite.callback = WaitAnimEnd;
				return;
			}
			sprite.data[2] = 0;
		}
		else
		{
			SetHorizontalDip(sprite);
		}
		sprite.data[2]++;
	}

	private void ShrinkGrowVibrate(Sprite sprite)
	{
		if (sprite.data[2] > sprite.data[7])
		{
			sprite.y2 = 0;
			HandleSetAffineData(sprite, 256, 256, 0);
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			short index = (short)(ToU16(sprite.data[2] % sprite.data[6] * 256) / sprite.data[6] % 256);
			sbyte sinY;
			if (sprite.data[2] % 2 == 0)
			{
				sprite.data[4] = Sin(index, 32) + 256;
				sprite.data[5] = Sin(index, 32) + 256;
				sinY = (sbyte)Sin(index, 32);
			}
			else
			{
				sprite.data[4] = Sin(index, 8) + 256;
				sprite.data[5] = Sin(index, 8) + 256;
				sinY = (sbyte)Sin(index, 8);
			}
			ushort y = (ushort)(sinY / 8);
			sprite.y2 = y;
			HandleSetAffineData(sprite, sprite.data[4], sprite.data[5], 0);
		}
		sprite.data[2]++;
	}

	private void Anim_ShrinkGrowVibrate_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.y2 += 2;
			sprite.data[6] = 40;
			sprite.data[7] = 80;
		}
		ShrinkGrowVibrate(sprite);
	}

	private void Anim_ShrinkGrowVibrate(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.y2 += 2;
			sprite.data[6] = 40;
			sprite.data[7] = 40;
		}
		ShrinkGrowVibrate(sprite);
	}

	private void Anim_ShrinkGrowVibrate_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			HandleStartAffineAnim(sprite);
			sprite.y2 += 2;
			sprite.data[6] = 80;
			sprite.data[7] = 80;
		}
		ShrinkGrowVibrate(sprite);
	}

	private void JoltRight(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 -= sprite.data[2];
		if (sprite.x2 <= -sprite.data[6])
		{
			sprite.x2 = -sprite.data[6];
			sprite.data[7] = 2;
			sprite.callback = JoltRight_0;
		}
		TryFlipX(sprite);
	}

	private void JoltRight_0(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 += sprite.data[7];
		sprite.data[7]++;
		if (sprite.x2 >= 0)
		{
			sprite.callback = JoltRight_1;
		}
		TryFlipX(sprite);
	}

	private void JoltRight_1(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 += sprite.data[7];
		sprite.data[7]++;
		if (sprite.x2 > sprite.data[6])
		{
			sprite.x2 = sprite.data[6];
			sprite.callback = JoltRight_2;
		}
		TryFlipX(sprite);
	}

	private void JoltRight_2(Sprite sprite)
	{
		TryFlipX(sprite);
		if (sprite.data[3] >= sprite.data[5])
		{
			sprite.callback = JoltRight_3;
		}
		else
		{
			sprite.x2 += sprite.data[4];
			sprite.data[4] *= -1;
			sprite.data[3]++;
		}
		TryFlipX(sprite);
	}

	private void JoltRight_3(Sprite sprite)
	{
		TryFlipX(sprite);
		sprite.x2 -= 2;
		if (sprite.x2 <= 0)
		{
			sprite.x2 = 0;
			ResetSpriteAfterAnim(sprite);
			sprite.callback = WaitAnimEnd;
		}
		TryFlipX(sprite);
	}

	private void Anim_JoltRight_Fast(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[7] = 4;
		sprite.data[6] = 12;
		sprite.data[5] = 16;
		sprite.data[4] = 4;
		sprite.data[3] = 0;
		sprite.data[2] = 2;
		sprite.callback = JoltRight;
	}

	private void Anim_JoltRight(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[7] = 2;
		sprite.data[6] = 8;
		sprite.data[5] = 12;
		sprite.data[4] = 2;
		sprite.data[3] = 0;
		sprite.data[2] = 1;
		sprite.callback = JoltRight;
	}

	private void Anim_JoltRight_Slow(Sprite sprite)
	{
		HandleStartAffineAnim(sprite);
		sprite.data[7] = 0;
		sprite.data[6] = 6;
		sprite.data[5] = 6;
		sprite.data[4] = 2;
		sprite.data[3] = 0;
		sprite.data[2] = 1;
		sprite.callback = JoltRight;
	}

	private void SetShakeFlashYellowPos(Sprite sprite)
	{
		sprite.x2 = sprite.data[1];
		if (sprite.data[0] > 1)
		{
			sprite.data[1] *= -1;
			sprite.data[0] = 0;
		}
		else
		{
			sprite.data[0]++;
		}
	}

	private void ShakeFlashYellow(Sprite sprite)
	{
		YellowFlashData[] array = sShakeYellowFlashData[sprite.data[3]];
		SetShakeFlashYellowPos(sprite);
		if (array[sprite.data[6]].time == byte.MaxValue)
		{
			sprite.x2 = 0;
			sprite.callback = WaitAnimEnd;
			return;
		}
		if (sprite.data[4] == 1)
		{
			if (array[sprite.data[6]].isYellow)
			{
				BlendPalette(sprite.data[7], 16, 16, 1023);
			}
			else
			{
				BlendPalette(sprite.data[7], 16, 0, 1023);
			}
			sprite.data[4] = 0;
		}
		if (array[sprite.data[6]].time == sprite.data[5])
		{
			sprite.data[4] = 1;
			sprite.data[5] = 0;
			sprite.data[6]++;
		}
		else
		{
			sprite.data[5]++;
		}
	}

	private void Anim_ShakeFlashYellow_Fast(Sprite sprite)
	{
		if (++sprite.data[2] == 1)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[6] = 0;
			sprite.data[5] = 0;
			sprite.data[4] = 0;
			sprite.data[3] = 0;
		}
		ShakeFlashYellow(sprite);
	}

	private void Anim_ShakeFlashYellow(Sprite sprite)
	{
		if (++sprite.data[2] == 1)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[6] = 0;
			sprite.data[5] = 0;
			sprite.data[4] = 0;
			sprite.data[3] = 1;
		}
		ShakeFlashYellow(sprite);
	}

	private void Anim_ShakeFlashYellow_Slow(Sprite sprite)
	{
		if (++sprite.data[2] == 1)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[6] = 0;
			sprite.data[5] = 0;
			sprite.data[4] = 0;
			sprite.data[3] = 2;
		}
		ShakeFlashYellow(sprite);
	}

	private void ShakeGlow_Blend(Sprite sprite)
	{
		if (sprite.data[2] > 127)
		{
			BlendPalette(sprite.data[7], 16, 0, 31);
			sprite.callback = WaitAnimEnd;
		}
		else
		{
			sprite.data[6] = Sin(sprite.data[2], 12);
			BlendPalette(sprite.data[7], 16, sprite.data[6], sColors[sprite.data[1]]);
		}
	}

	private void ShakeGlow_Move(Sprite sprite)
	{
		if (sprite.data[3] >= sprite.data[4])
		{
			return;
		}
		TryFlipX(sprite);
		if (sprite.data[5] > sprite.data[0])
		{
			if (++sprite.data[3] < sprite.data[4])
			{
				sprite.data[5] = 0;
			}
			sprite.x2 = 0;
		}
		else
		{
			sbyte sign = (sbyte)(1 - sprite.data[3] % 2 * 2);
			sprite.x2 = sign * Sin(sprite.data[5] * 384 / sprite.data[0] % 256, 6);
			sprite.data[5]++;
		}
		TryFlipX(sprite);
	}

	private void Anim_ShakeGlowRed_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 10;
			sprite.data[5] = 0;
			sprite.data[4] = 2;
			sprite.data[3] = 0;
			sprite.data[1] = 0;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowRed(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 20;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 0;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowRed_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 0;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowGreen_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 10;
			sprite.data[5] = 0;
			sprite.data[4] = 2;
			sprite.data[3] = 0;
			sprite.data[1] = 1;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowGreen(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 20;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 1;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowGreen_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 1;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowBlue_Fast(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 10;
			sprite.data[5] = 0;
			sprite.data[4] = 2;
			sprite.data[3] = 0;
			sprite.data[1] = 2;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowBlue(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 20;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 2;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowBlue_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = OBJ_PLTT_ID(sprite.oam.paletteNum);
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 2;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowBlack_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = sprite.oam.paletteNum * 16 + 256;
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 3;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowWhite_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = sprite.oam.paletteNum * 16 + 256;
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 4;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void Anim_ShakeGlowPurple_Slow(Sprite sprite)
	{
		if (sprite.data[2] == 0)
		{
			sprite.data[7] = sprite.oam.paletteNum * 16 + 256;
			sprite.data[0] = 80;
			sprite.data[5] = 0;
			sprite.data[4] = 1;
			sprite.data[3] = 0;
			sprite.data[1] = 5;
		}
		if (sprite.data[2] % 2 == 0)
		{
			ShakeGlow_Blend(sprite);
		}
		if (sprite.data[2] >= (128 - sprite.data[0] * sprite.data[4]) / 2)
		{
			ShakeGlow_Move(sprite);
		}
		sprite.data[2]++;
	}

	private void WaitAnimEnd(Sprite sprite)
	{
		if (sprite.animEnded)
		{
			sprite.callback = SpriteCallbackDummy;
		}
	}
}
