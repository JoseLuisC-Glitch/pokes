using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class OverworldSpriteListRun : BaseRun, ITableRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload, ISpriteRun, IPagedRun
{
	private const int MaxOverworldSprites = 27;

	private readonly IDataModel model;

	private readonly IReadOnlyList<ArrayRunElementSegment> parent;

	public static readonly string SharedFormatString = "`osl`";

	private const int MaxSheetFrames = 64;

	/// <summary>
	/// The shapes an OAM entry can have: [shape][size] -&gt; (width, height) in pixels. Shape 3 does not exist.
	/// Attribute 0 (u16) holds the shape in bits 14-15, attribute 1 (u16) holds the size in bits 14-15.
	/// </summary>
	private static readonly (int width, int height)[][] OamShapes = new (int, int)[3][]
	{
		new (int, int)[4]
		{
			(8, 8),
			(16, 16),
			(32, 32),
			(64, 64)
		},
		new (int, int)[4]
		{
			(16, 8),
			(32, 8),
			(32, 16),
			(64, 32)
		},
		new (int, int)[4]
		{
			(8, 16),
			(8, 32),
			(16, 32),
			(32, 64)
		}
	};

	private const int TileSize = 32;

	public override int Length { get; }

	public int DecompressedLength => Length;

	public int ElementCount { get; }

	public string PaletteHint { get; }

	public override string FormatString
	{
		get
		{
			if (string.IsNullOrEmpty(PaletteHint))
			{
				return SharedFormatString;
			}
			return "`osl|" + PaletteHint + "`";
		}
	}

	public int ElementLength => 8;

	public IReadOnlyList<string> ElementNames { get; }

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public SpriteFormat SpriteFormat { get; }

	public int Pages => ElementCount;

	public int RunIndex { get; }

	public bool SupportsImport => true;

	public bool SupportsEdit => true;

	public bool CanAppend => true;

	public OverworldSpriteListRun(IDataModel model, IReadOnlyList<ArrayRunElementSegment> parent, string paletteHint, int runIndex, int start, SortedSpan<int> sources = null)
		: this(model, parent, paletteHint, runIndex, start, -1, sources)
	{
	}

	private OverworldSpriteListRun(IDataModel model, IReadOnlyList<ArrayRunElementSegment> parent, string paletteHint, int runIndex, int start, int elementCount = -1, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.model = model;
		this.parent = parent;
		PaletteHint = paletteHint;
		RunIndex = runIndex;
		List<int> nextStartBuilder = new List<int>();
		int parentLength = parent.Sum((ArrayRunElementSegment seg) => seg.Length);
		if (parent != null && sources != null && sources.Count > 0)
		{
			int nextSource = sources[0] + parentLength;
			while (true)
			{
				int nextDest = model.ReadPointer(nextSource);
				if (nextDest < 0 || nextDest >= model.Count)
				{
					break;
				}
				nextStartBuilder.Add(nextDest);
				nextSource += parentLength;
			}
		}
		int[] nextStart = nextStartBuilder.ToArray();
		List<ArrayRunElementSegment> segments = (List<ArrayRunElementSegment>)(ElementContent = new List<ArrayRunElementSegment>
		{
			new ArrayRunPointerSegment(model.FormatRunFactory, "sprite", "`ucs4x1x2`"),
			new ArrayRunElementSegment("length", ElementContentType.Integer, 2),
			new ArrayRunElementSegment("unused", ElementContentType.Integer, 2)
		});
		ElementCount = 1;
		ElementNames = new string[1] { "" };
		Length = ElementLength;
		SpriteFormat = new SpriteFormat(4, 1, 1, string.Empty);
		if (sources == null || sources.Count == 0)
		{
			return;
		}
		if (start < 0 || start + ElementLength > model.Count)
		{
			Length = 0;
			return;
		}
		int listOffset = GetOffset(parent, (ArrayRunPointerSegment pSeg) => pSeg.InnerFormat.StartsWith("`osl"));
		int widthOffset = GetOffset(parent, (ArrayRunElementSegment seg) => seg.Name == "width");
		int heightOffset = GetOffset(parent, (ArrayRunElementSegment seg) => seg.Name == "height");
		int keyOffset = GetOffset(parent, (ArrayRunElementSegment seg) => seg.Name == "paletteid");
		if (widthOffset == parentLength)
		{
			widthOffset = -1;
		}
		if (heightOffset == parentLength)
		{
			heightOffset = -1;
		}
		if (keyOffset == parentLength)
		{
			keyOffset = -1;
		}
		int elementStart = ParentSource(model, parent, sources) - listOffset;
		int width = ((widthOffset >= 0) ? Math.Max(1, model.ReadMultiByteValue(elementStart + widthOffset, 2)) : 0);
		int height = ((heightOffset >= 0) ? Math.Max(1, model.ReadMultiByteValue(elementStart + heightOffset, 2)) : 0);
		int pixelCount = model.ReadMultiByteValue(start + 4, 2) * 2;
		int oamWidth = 0;
		int oamHeight = 0;
		int num;
		if (widthOffset < 0 && heightOffset < 0)
		{
			num = (TryReadOamShape(model, parent, elementStart, listOffset, pixelCount, out oamWidth, out oamHeight) ? 1 : 0);
			if (num != 0)
			{
				int num2 = oamWidth;
				int num3 = oamHeight;
				width = num2;
				height = num3;
			}
		}
		else
		{
			num = 0;
		}
		bool adjustDimensions = num == 0;
		if (width == 0)
		{
			width = (int)Math.Sqrt(pixelCount);
			adjustDimensions = true;
		}
		if (height == 0)
		{
			height = width;
			adjustDimensions = true;
		}
		int tileWidth = (int)Math.Max(1.0, Math.Ceiling((double)width / 8.0));
		int tileHeight = (int)Math.Max(1.0, Math.Ceiling((double)height / 8.0));
		if (tileWidth > 30 || tileHeight > 20)
		{
			return;
		}
		while (adjustDimensions && pixelCount > 0)
		{
			adjustDimensions = false;
			while (tileWidth * tileHeight * 64 > pixelCount)
			{
				adjustDimensions = true;
				tileHeight--;
			}
			if (tileHeight == 0)
			{
				break;
			}
			for (; tileWidth * tileHeight * 64 < pixelCount && tileWidth <= 500; tileWidth++)
			{
				adjustDimensions = true;
			}
		}
		int key = model.ReadMultiByteValue(elementStart + keyOffset, 2);
		string hint = $"{"graphics.overworld.palettes"}:id={key:X4}";
		if (!string.IsNullOrEmpty(paletteHint))
		{
			hint = PaletteHint + $"={runIndex:X4}";
		}
		if (paletteHint != null && paletteHint.Contains("="))
		{
			hint = PaletteHint + $"{key:X4}";
		}
		string format = $"`ucs4x{tileWidth}x{tileHeight}|{hint}`";
		if (keyOffset == -1 && string.IsNullOrEmpty(paletteHint))
		{
			format = $"`ucs4x{tileWidth}x{tileHeight}`";
			hint = string.Empty;
		}
		int byteLength = tileWidth * tileHeight * 32;
		bool relativeFrames = model.ReadMultiByteValue(start + 6, 1) != 0;
		int firstFrame = model.ReadPointer(start);
		int compressedFrames = 0;
		if (relativeFrames && firstFrame >= 0 && firstFrame + 4 <= model.Count && model[firstFrame] == 16)
		{
			int decompressedLength = model.ReadMultiByteValue(firstFrame + 1, 3);
			if (byteLength > 0 && decompressedLength % byteLength == 0 && decompressedLength / byteLength <= 64)
			{
				compressedFrames = decompressedLength / byteLength;
			}
		}
		if (compressedFrames > 0)
		{
			format = (string.IsNullOrEmpty(hint) ? $"`lzs4x{tileWidth}x{tileHeight * compressedFrames}`" : $"`lzs4x{tileWidth}x{tileHeight * compressedFrames}|{hint}`");
		}
		int nextAnchorStart = model.GetNextAnchor(Start + 1).Start;
		ElementCount = 0;
		Length = 0;
		if (compressedFrames > 0)
		{
			ElementCount = 1;
			Length = ElementLength;
		}
		else if (elementCount == -1)
		{
			while (Start + Length < nextAnchorStart && start + Length + ElementLength <= model.Count)
			{
				int destination = model.ReadPointer(start + Length);
				if (destination < 0 || destination >= model.Count || model.ReadMultiByteValue(start + Length + 4, 2) != byteLength)
				{
					break;
				}
				model.GetNextRun(start + Length);
				if (Length > 0 && (start + Length).IsAny(nextStart))
				{
					break;
				}
				ElementCount++;
				Length += ElementLength;
				if (ElementCount == 27)
				{
					break;
				}
			}
		}
		else
		{
			ElementCount = elementCount;
			Length = ElementCount * ElementLength;
		}
		ElementCount = Math.Max(ElementCount, 1);
		Length = Math.Max(ElementLength, Length);
		int sheetFrames = 0;
		if (((compressedFrames == 0 && ElementCount == 1) & relativeFrames) && firstFrame >= 0 && byteLength > 0 && listOffset >= 4)
		{
			sheetFrames = CountAnimationFrames(model, parent, elementStart, listOffset);
			if (sheetFrames > 64 || firstFrame + (long)sheetFrames * (long)byteLength > model.Count)
			{
				sheetFrames = 0;
			}
		}
		if (sheetFrames > 1)
		{
			format = (string.IsNullOrEmpty(hint) ? $"`ucs4x{tileWidth}x{tileHeight * sheetFrames}`" : $"`ucs4x{tileWidth}x{tileHeight * sheetFrames}|{hint}`");
		}
		segments[0] = new ArrayRunPointerSegment(model.FormatRunFactory, "sprite", format);
		int frameStack = Math.Max(compressedFrames, sheetFrames);
		SpriteFormat = new SpriteFormat(4, tileWidth, (frameStack > 1) ? (tileHeight * frameStack) : tileHeight, hint);
		ElementNames = (from i in ElementCount.Range()
			select string.Empty).ToList();
	}

	/// <summary>The pixel size of an OAM entry (a pair of attribute words), or false if the shape is not one a sprite can have.</summary>
	public static bool TryGetOamSize(int attribute0, int attribute1, out int width, out int height)
	{
		width = (height = 0);
		int shape = (attribute0 >> 14) & 3;
		int size = (attribute1 >> 14) & 3;
		if (shape >= OamShapes.Length)
		{
			return false;
		}
		(width, height) = OamShapes[shape][size];
		return true;
	}

	/// <summary>
	/// A sprite template is { tileTag, paletteTag, oam, anims, images, affineAnims, callback }: the two pointers in front of the image list are the OAM data and the animations.
	/// Returns the size the OAM data gives the sprite, but only if it fits the number of pixels the first image says it has.
	/// </summary>
	private static bool TryReadOamShape(IDataModel model, IReadOnlyList<ArrayRunElementSegment> parent, int elementStart, int listOffset, int pixelCount, out int width, out int height)
	{
		width = (height = 0);
		if (listOffset < 8 || pixelCount <= 0 || !IsPointerAt(parent, listOffset - 8) || !IsPointerAt(parent, listOffset - 4))
		{
			return false;
		}
		int oam = model.ReadPointer(elementStart + listOffset - 8);
		if (oam < 0 || oam + 4 > model.Count)
		{
			return false;
		}
		if (!TryGetOamSize(model.ReadMultiByteValue(oam, 2), model.ReadMultiByteValue(oam + 2, 2), out width, out height))
		{
			return false;
		}
		if (width * height != pixelCount)
		{
			width = (height = 0);
			return false;
		}
		return true;
	}

	/// <summary>
	/// How many different images the animations of a sprite template show: the biggest frame number in any of its animation sequences, plus one. Returns 0 if the template has no usable animations.
	/// The animation table is a list of pointers to sequences of 4-byte commands: frame (image number first, as a signed 16-bit value), loop (-3), jump (-2) and end (-1).
	/// </summary>
	private static int CountAnimationFrames(IDataModel model, IReadOnlyList<ArrayRunElementSegment> parent, int elementStart, int listOffset)
	{
		if (!IsPointerAt(parent, listOffset - 4))
		{
			return 0;
		}
		int table = model.ReadPointer(elementStart + listOffset - 4);
		if (table < 0 || table + 4 > model.Count)
		{
			return 0;
		}
		int nextAnchor = model.GetNextAnchor(table + 1).Start;
		int limit = ((nextAnchor > table && nextAnchor < model.Count) ? (nextAnchor - table) : 0);
		return OverworldAnimations.BiggestFrame(OverworldAnimations.Read(model, table, limit)) + 1;
	}

	private static bool IsPointerAt(IReadOnlyList<ArrayRunElementSegment> segments, int offset)
	{
		int current = 0;
		foreach (ArrayRunElementSegment segment in segments)
		{
			if (current == offset)
			{
				return segment.Type == ElementContentType.Pointer && segment.Length == 4;
			}
			if (current > offset)
			{
				return false;
			}
			current += segment.Length;
		}
		return false;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return this.CreateSegmentDataFormat(data, index);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new OverworldSpriteListRun(model, parent, PaletteHint, RunIndex, Start, ElementCount, newPointerSources);
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		int naturalLength = Length;
		OverworldSpriteListRun newRun = model.RelocateForExpansion(token, this, naturalLength + length * ElementLength);
		for (int i = 0; i < ElementLength * length; i++)
		{
			int prevIndex;
			for (prevIndex = newRun.Start + naturalLength + i - newRun.ElementLength * length; prevIndex < newRun.Start; prevIndex += newRun.ElementLength)
			{
			}
			byte prevData = (byte)((prevIndex >= newRun.Start) ? model[prevIndex] : 0);
			token.ChangeData(model, newRun.Start + naturalLength + i, prevData);
		}
		for (int j = naturalLength + length * ElementLength; j < naturalLength; j++)
		{
			token.ChangeData(model, newRun.Start + j, byte.MaxValue);
		}
		return new OverworldSpriteListRun(model, parent, PaletteHint, RunIndex, newRun.Start, PointerSources);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		throw new NotImplementedException();
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
	}

	public OverworldSpriteListRun UpdateFromParent(ModelDelta token, int segmentIndex, int pointerSource, out bool spritesMoved)
	{
		spritesMoved = false;
		if (!(model.GetNextRun(pointerSource) is ITableRun tableSource))
		{
			return this;
		}
		string segName = tableSource.ElementContent[segmentIndex].Name;
		if (!segName.IsAny("width", "height", "paletteid"))
		{
			return this;
		}
		if (segName == "width" || segName == "height")
		{
			int listOffset = GetOffset(parent, (ArrayRunPointerSegment pSeg) => pSeg.InnerFormat.StartsWith("`osl"));
			int elementStart = pointerSource - listOffset;
			int widthOffset = GetOffset(parent, (ArrayRunElementSegment seg) => seg.Name == "width");
			int heightOffset = GetOffset(parent, (ArrayRunElementSegment seg) => seg.Name == "height");
			int width = Math.Max(1, model.ReadMultiByteValue(elementStart + widthOffset, 2));
			int height = Math.Max(1, model.ReadMultiByteValue(elementStart + heightOffset, 2));
			int newTileWidth = (int)Math.Max(1.0, Math.Ceiling((double)width / 8.0));
			int newTileHeight = (int)Math.Max(1.0, Math.Ceiling((double)height / 8.0));
			if (newTileWidth > 30 || newTileHeight > 20)
			{
				return this;
			}
			List<ISpriteRun> movedRuns = new List<ISpriteRun>();
			for (int i = 0; i < ElementCount; i++)
			{
				int spriteStart = model.ReadPointer(Start + ElementLength * i);
				ISpriteRun sprite = GetPageSprite(model, i);
				if (!(sprite is LzSpriteRun))
				{
					if (!movedRuns.Contains(sprite) && sprite != null)
					{
						sprite = Resize(model, token, sprite, newTileWidth, newTileHeight);
						movedRuns.Add(sprite);
					}
					int spriteLengthStart = Start + ElementLength * i + 4;
					model.WriteMultiByteValue(spriteLengthStart, 4, token, newTileWidth * newTileHeight * 32);
					if (sprite != null)
					{
						spritesMoved |= spriteStart != sprite.Start;
					}
				}
			}
		}
		return new OverworldSpriteListRun(model, parent, PaletteHint, RunIndex, Start, PointerSources);
	}

	/// <summary>
	/// A list of frames can be pointed at from more than one table: a berry tree's picture table is used by the berry tree graphics
	/// and also listed in the berry stats. The size and palette come from the table that is laid out like the parent segments,
	/// not from whichever pointer happens to be first.
	/// </summary>
	private static int ParentSource(IDataModel model, IReadOnlyList<ArrayRunElementSegment> parent, SortedSpan<int> sources)
	{
		foreach (int source in sources)
		{
			if (model.GetNextRun(source) is ITableRun table && table.ElementContent.Count == parent.Count)
			{
				bool sameLayout = true;
				for (int i = 0; (i < parent.Count) & sameLayout; i++)
				{
					sameLayout = table.ElementContent[i].Name == parent[i].Name && table.ElementContent[i].Length == parent[i].Length;
				}
				if (sameLayout)
				{
					return source;
				}
			}
		}
		return sources[0];
	}

	private static int GetOffset<T>(IReadOnlyList<ArrayRunElementSegment> segments, Func<T, bool> segmentIdentifier) where T : ArrayRunElementSegment
	{
		return segments.Until((ArrayRunElementSegment seg) => seg is T arg && segmentIdentifier(arg)).Sum((ArrayRunElementSegment seg) => seg.Length);
	}

	private static int GetOffset(IReadOnlyList<ArrayRunElementSegment> segments, Func<ArrayRunElementSegment, bool> segmentIdentifier)
	{
		return segments.Until(segmentIdentifier).Sum((ArrayRunElementSegment seg) => seg.Length);
	}

	private static ISpriteRun Resize(IDataModel model, ModelDelta token, ISpriteRun spriteRun, int tileWidth, int tileHeight)
	{
		if (spriteRun == null)
		{
			return spriteRun;
		}
		spriteRun = model.RelocateForExpansion(token, spriteRun, tileWidth * tileHeight * 32);
		SpriteFormat format = spriteRun.SpriteFormat;
		byte[,][] existingTiles = new byte[format.TileWidth, format.TileHeight][];
		for (int x = 0; x < format.TileWidth; x++)
		{
			for (int y = 0; y < format.TileHeight; y++)
			{
				int tileIndex = y * format.TileWidth + x;
				existingTiles[x, y] = new byte[32];
				Array.Copy(model.RawData, spriteRun.Start + tileIndex * 32, existingTiles[x, y], 0, 32);
			}
		}
		for (int i = 0; i < tileWidth; i++)
		{
			for (int j = 0; j < tileHeight; j++)
			{
				int tileIndex2 = j * tileWidth + i;
				int start = spriteRun.Start + tileIndex2 * 32;
				for (int k = 0; k < 32; k++)
				{
					if (i < format.TileWidth && j < format.TileHeight)
					{
						token.ChangeData(model, start + k, existingTiles[i, j][k]);
					}
					else
					{
						token.ChangeData(model, start + k, 0);
					}
				}
			}
		}
		return spriteRun;
	}

	/// <summary>
	/// The sprite that entry 'page' of the list points to, or null if the entry does not point at a sprite.
	/// An entry that is not a pointer reads as a negative address (not always -1), and the 'next run' from a negative address is the first run of the file: possibly some unrelated sprite (which would be drawn, or resized), or this very list.
	/// A list never holds a list either: a pointer back at a list (also at itself) would be followed forever.
	/// </summary>
	private ISpriteRun GetPageSprite(IDataModel model, int page)
	{
		int spriteStart = model.ReadPointer(Start + ElementLength * page);
		if (spriteStart < 0 || spriteStart >= model.Count)
		{
			return null;
		}
		IFormattedRun run = model.GetNextRun(spriteStart);
		if (run is OverworldSpriteListRun)
		{
			return null;
		}
		return run as ISpriteRun;
	}

	public byte[] GetData()
	{
		int pageSize = SpriteFormat.TileWidth * SpriteFormat.TileHeight * 32;
		byte[] result = new byte[pageSize * Pages];
		for (int i = 0; i < Pages; i++)
		{
			Array.Copy(GetPageSprite(model, i)?.GetData() ?? new byte[pageSize], 0, result, pageSize * i, pageSize);
		}
		return result;
	}

	public int[,] GetPixels(IDataModel model, int page, int arrayIndex)
	{
		int width = SpriteFormat.TileWidth * 8;
		int height = SpriteFormat.TileHeight * 8;
		ISpriteRun spriteRun = GetPageSprite(model, page);
		if (spriteRun == null)
		{
			return new int[width, height];
		}
		int[,] spritePixels = spriteRun.GetPixels(model, 0, -1);
		if (spritePixels.GetLength(0) < width || spritePixels.GetLength(1) < height)
		{
			return new int[width, height];
		}
		return spritePixels;
	}

	private int[,] GetPixels1(IDataModel model, int page)
	{
		int width = SpriteFormat.TileWidth * 8 / ElementCount;
		int height = SpriteFormat.TileHeight * 8;
		int[,] overallPixels = new int[width * ElementCount, height];
		for (int i = 0; i < ElementCount; i++)
		{
			ISpriteRun spriteRun = GetPageSprite(model, i);
			if (spriteRun == null)
			{
				continue;
			}
			int[,] spritePixels = spriteRun.GetPixels(model, 0, -1);
			if (spritePixels.GetLength(0) < width || spritePixels.GetLength(1) < height)
			{
				continue;
			}
			int offset = width * i;
			for (int x = 0; x < width; x++)
			{
				for (int y = 0; y < height; y++)
				{
					overallPixels[offset + x, y] = spritePixels[x, y];
				}
			}
		}
		return overallPixels;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		ISpriteRun spriteRun = GetPageSprite(model, page);
		if (spriteRun == null)
		{
			return this;
		}
		spriteRun.SetPixels(model, token, 0, pixels);
		return this;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		throw new NotImplementedException();
	}

	public ISpriteRun Duplicate(SpriteFormat newFormat)
	{
		return new OverworldSpriteListRun(model, parent, PaletteHint, RunIndex, Start, PointerSources);
	}
}
