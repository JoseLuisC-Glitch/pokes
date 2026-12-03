using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// Installs and edits table-driven tileset animations in a pokeemerald/pokeemerald-expansion ROM.
/// The table format is the same one HexManiacAdvance uses for FireRed: [animations{mat} frames: timer. tiles. tileOffset::]!FEFEFEFE,
/// and a small thumb routine (written into free space) plays it. The tileset's own animation (flowers, water...) keeps running:
/// the generated code calls the original animation first.
/// </summary>
public class TilesetAnimations
{
	public const string AnchorPrefix = "graphics.maps.tilesets.animations.";

	public const string TableFormat = "[animations<`mat`> frames: timer. tiles. tileOffset::]!FEFEFEFE";

	public const int EntryLength = 12;

	public const int MaxTimer = 7;

	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly ThumbParser parser;

	public const string BuiltInTableName = "data.maps.tilesets.builtinanimations";

	private const int BuiltInNameOffset = 16;

	private const int BuiltInNameLength = 32;

	public bool HasBuiltInTable => model.GetTable("data.maps.tilesets.builtinanimations") != null;

	public TilesetAnimations(IDataModel model, Func<ModelDelta> tokenFactory, ThumbParser parser)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
		this.parser = parser;
	}

	public static bool IsSupported(IDataModel model)
	{
		TilesetAnimationConstants constants;
		return TilesetAnimationConstants.TryRead(model, out constants);
	}

	/// <summary>
	/// The offset of the 'animation' (callback) pointer within a tileset header: isCompressed. isSecondary. (2 bytes) tiles palette blocks attributes animation
	/// </summary>
	public static int CallbackOffset(IDataModel model)
	{
		if (!model.IsFRLG())
		{
			return 20;
		}
		return 16;
	}

	public int ReadCallback(int tilesetStart)
	{
		return model.ReadPointer(tilesetStart + CallbackOffset(model));
	}

	/// <summary>
	/// If this tileset already uses a HexManiac animation table, return it.
	/// </summary>
	public bool TryGetTable(int tilesetStart, out ITableRun table, out string baseName)
	{
		table = null;
		baseName = null;
		int callback = ReadCallback(tilesetStart);
		if (callback < 0 || callback >= model.Count)
		{
			return false;
		}
		string anchor = model.GetAnchorFromAddress(-1, callback);
		if (string.IsNullOrEmpty(anchor) || !anchor.StartsWith("graphics.maps.tilesets.animations.") || !anchor.EndsWith(".init"))
		{
			return false;
		}
		baseName = anchor.Substring(0, anchor.Length - ".init".Length);
		int tableAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, baseName + ".table");
		if (tableAddress < 0)
		{
			return false;
		}
		table = model.GetNextRun(tableAddress) as ITableRun;
		if (table != null)
		{
			return table.Start == tableAddress;
		}
		return false;
	}

	/// <summary>
	/// Describes what animates this tileset right now.
	/// </summary>
	public string DescribeCallback(int tilesetStart)
	{
		int callback = ReadCallback(tilesetStart);
		if (callback < 0 || callback >= model.Count)
		{
			return "This tileset has no animation.";
		}
		if (TryGetTable(tilesetStart, out ITableRun table, out string _))
		{
			return $"{table.ElementCount} custom animation{((table.ElementCount == 1) ? "" : "s")} (HexManiac table).";
		}
		string anchor = model.GetAnchorFromAddress(-1, callback);
		if (!string.IsNullOrEmpty(anchor))
		{
			return "The game's own animation code (" + anchor + "). It keeps running after you add animations.";
		}
		return $"The game's own animation code at {callback:X6}. It keeps running after you add animations.";
	}

	public IReadOnlyList<TilesetAnimationEntry> ReadEntries(ITableRun table, bool isSecondary, TilesetAnimationConstants constants)
	{
		List<TilesetAnimationEntry> results = new List<TilesetAnimationEntry>();
		if (table == null)
		{
			return results;
		}
		int tileBase = (isSecondary ? constants.PrimaryTiles : 0);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int entry = table.Start + table.ElementLength * i;
			results.Add(new TilesetAnimationEntry
			{
				Index = i,
				EntryAddress = entry,
				FramesAddress = model.ReadPointer(entry),
				FrameCount = model.ReadMultiByteValue(entry + 4, 2),
				Timer = model[entry + 6],
				TileCount = model[entry + 7],
				FirstTile = model.ReadMultiByteValue(entry + 8, 4) - tileBase
			});
		}
		return results;
	}

	/// <summary>
	/// The animations the game's own code plays for the tileset that starts at 'tilesetStart'. Empty when the ROM has no such table.
	/// </summary>
	public IReadOnlyList<TilesetAnimationEntry> ReadBuiltInEntries(int tilesetStart, bool isSecondary, TilesetAnimationConstants constants)
	{
		List<TilesetAnimationEntry> results = new List<TilesetAnimationEntry>();
		ITableRun table = model.GetTable("data.maps.tilesets.builtinanimations");
		if (table == null || table.ElementLength < 17)
		{
			return results;
		}
		int tileBase = (isSecondary ? constants.PrimaryTiles : 0);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int entry = table.Start + table.ElementLength * i;
			if (model.ReadPointer(entry) == tilesetStart)
			{
				int frames = model.ReadPointer(entry + 4);
				int frameCount = model.ReadMultiByteValue(entry + 8, 2);
				byte tileCount = model[entry + 12];
				if (frames >= 0 && frameCount >= 1 && tileCount >= 1)
				{
					results.Add(new TilesetAnimationEntry
					{
						IsBuiltIn = true,
						Index = i,
						EntryAddress = entry,
						FramesAddress = frames,
						FrameCount = frameCount,
						FirstTile = model.ReadMultiByteValue(entry + 10, 2) - tileBase,
						TileCount = tileCount,
						Timer = Math.Min(7, (int)model[entry + 13]),
						Phase = model[entry + 14],
						Name = ReadName(entry + 16)
					});
				}
			}
		}
		return results;
	}

	private string ReadName(int start)
	{
		int length;
		for (length = 0; length < 32 && start + length < model.Count && model[start + length] != byte.MaxValue; length++)
		{
		}
		if (length == 0)
		{
			return string.Empty;
		}
		return PCSString.Convert(model.RawData, start, length).Trim('"');
	}

	/// <summary>
	/// Read the raw 4bpp tile data (32 bytes per tile) of a frame. Returns null if the frame pointer is invalid.
	/// </summary>
	public byte[] ReadFrame(TilesetAnimationEntry entry, int frame)
	{
		if (entry.FramesAddress < 0 || entry.FramesAddress + 4 * entry.FrameCount > model.Count || frame >= entry.FrameCount)
		{
			return null;
		}
		int frameAddress = model.ReadPointer(entry.FramesAddress + 4 * frame);
		if (frameAddress < 0 || frameAddress + 32 * entry.TileCount > model.Count)
		{
			return null;
		}
		byte[] data = new byte[32 * entry.TileCount];
		Array.Copy(model.RawData, frameAddress, data, 0, data.Length);
		return data;
	}

	/// <summary>Where the pixels of a frame are, or -1 if the frame table or the pointer is bad.</summary>
	public int FrameAddress(TilesetAnimationEntry entry, int frame)
	{
		if (entry == null || entry.FramesAddress < 0 || frame < 0 || frame >= entry.FrameCount || entry.FramesAddress + 4 * entry.FrameCount > model.Count)
		{
			return -1;
		}
		int frameAddress = model.ReadPointer(entry.FramesAddress + 4 * frame);
		if (frameAddress >= 0 && frameAddress + 32 * entry.TileCount <= model.Count)
		{
			return frameAddress;
		}
		return -1;
	}

	/// <summary>
	/// The tiles of a frame are stored one after the other. To draw them as a picture, they are laid out in rows 'widthTiles' wide
	/// (the last row may be short). The default is as close to a square as possible: 4 tiles are 2x2, which is how a 4-tile flower is built.
	/// </summary>
	public static (int width, int height) PictureShape(int tileCount, int widthTiles)
	{
		if (widthTiles < 1)
		{
			widthTiles = DefaultPictureWidth(tileCount);
		}
		widthTiles = Math.Min(widthTiles, Math.Max(1, tileCount));
		return (width: widthTiles, height: (Math.Max(1, tileCount) + widthTiles - 1) / widthTiles);
	}

	public static int DefaultPictureWidth(int tileCount)
	{
		return (int)Math.Ceiling(Math.Sqrt(Math.Max(1, tileCount)));
	}

	/// <summary>The frame as a picture of palette indices (see <see cref="M:HavenSoft.HexManiac.Core.Models.Map.TilesetAnimations.PictureShape(System.Int32,System.Int32)" />); tiles past the end of the frame are blank.</summary>
	public int[,] ReadFramePixels(TilesetAnimationEntry entry, int frame, int widthTiles)
	{
		var (width, height) = PictureShape(entry.TileCount, widthTiles);
		return SpriteRun.GetPixels(ReadFrame(entry, frame) ?? new byte[32 * entry.TileCount], 0, width, height, 4);
	}

	/// <summary>Write an edited picture (the same shape ReadFramePixels returned) back over the frame's tiles.</summary>
	public void WriteFramePixels(ModelDelta token, TilesetAnimationEntry entry, int frame, int widthTiles, int[,] pixels)
	{
		int address = FrameAddress(entry, frame);
		if (address < 0)
		{
			return;
		}
		byte[] data = new byte[32 * entry.TileCount];
		SpriteRun.SetPixels(data, 0, pixels, 4);
		for (int i = 0; i < data.Length; i++)
		{
			if (model[address + i] != data[i])
			{
				token.ChangeData(model, address + i, data[i]);
			}
		}
	}

	public void WriteFrame(TilesetAnimationEntry entry, int frame, byte[] data)
	{
		if (entry.FramesAddress < 0 || frame >= entry.FrameCount)
		{
			return;
		}
		int frameAddress = model.ReadPointer(entry.FramesAddress + 4 * frame);
		if (frameAddress < 0 || frameAddress + data.Length > model.Count)
		{
			return;
		}
		ModelDelta token = tokenFactory();
		for (int i = 0; i < data.Length; i++)
		{
			if (model[frameAddress + i] != data[i])
			{
				token.ChangeData(model, frameAddress + i, data[i]);
			}
		}
	}

	/// <summary>
	/// Make sure the tileset runs a HexManiac animation table (creating the table and the code if needed), then return the table.
	/// </summary>
	public ITableRun EnsureTable(int tilesetStart, bool isSecondary, TilesetAnimationConstants constants, out string baseName)
	{
		if (TryGetTable(tilesetStart, out ITableRun existing, out baseName))
		{
			return existing;
		}
		ModelDelta token = tokenFactory();
		int originalInit = ReadCallback(tilesetStart);
		if (originalInit < 0 || originalInit >= model.Count)
		{
			originalInit = -134217728;
		}
		int originalCallback = ((originalInit == -134217728) ? (-134217728) : FindCallbackInInit(originalInit));
		baseName = "graphics.maps.tilesets.animations." + $"t{tilesetStart:x6}";
		string tableName = baseName + ".table";
		int tableAddress = model.FindFreeSpace(model.FreeSpaceStart, 16);
		if (tableAddress < 0)
		{
			tableAddress = model.Count;
			model.ExpandData(token, model.Count + 256);
		}
		model.WriteMultiByteValue(tableAddress, 4, token, -16843010);
		for (int i = 4; i < 12; i++)
		{
			token.ChangeData(model, tableAddress + i, byte.MaxValue);
		}
		ErrorInfo error = ArrayRun.TryParse(model, "[animations<`mat`> frames: timer. tiles. tileOffset::]!FEFEFEFE", tableAddress, SortedSpan<int>.None, out ITableRun tableRun);
		if (error.HasError)
		{
			throw new InvalidOperationException(error.ErrorMessage);
		}
		model.ObserveAnchorWritten(token, tableName, tableRun);
		EnsurePaletteAnchor(tilesetStart, baseName, token);
		int callbackAddress = InsertCallback(baseName + ".callback", tableAddress, originalCallback, constants);
		int initAddress = InsertInit(baseName + ".init", tableAddress, callbackAddress, originalInit, isSecondary, constants);
		int pointerAddress = tilesetStart + CallbackOffset(model);
		if (model.GetNextRun(tilesetStart) is ITableRun tilesetRun && tilesetRun.Start == tilesetStart && tilesetRun.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == "animation"))
		{
			new ModelArrayElement(model, tilesetRun.Start, 0, tokenFactory, tilesetRun).SetAddress("animation", initAddress + 1);
		}
		else
		{
			model.ClearFormat(token, pointerAddress, 4);
			model.WritePointer(token, pointerAddress, initAddress + 1);
			model.ObserveRunWritten(token, new PointerRun(pointerAddress));
		}
		return (ITableRun)model.GetNextRun(tableAddress);
	}

	public string EnsurePaletteAnchor(int tilesetStart, string baseName, ModelDelta token)
	{
		string paletteName = baseName + ".palette";
		if (model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, paletteName) >= 0)
		{
			return paletteName;
		}
		int paletteAddress = model.ReadPointer(tilesetStart + 8);
		if (paletteAddress < 0 || paletteAddress + 512 > model.Count)
		{
			return null;
		}
		if (model.GetNextRun(paletteAddress) is IPaletteRun paletteRun && paletteRun.Start == paletteAddress)
		{
			model.ObserveAnchorWritten(token, paletteName, paletteRun);
			return paletteName;
		}
		if (!PaletteRun.TryParsePaletteFormat("`ucp4:0123456789ABCDEF`", out var format))
		{
			return null;
		}
		model.ClearFormat(token, paletteAddress, 512);
		model.ObserveAnchorWritten(token, paletteName, new PaletteRun(paletteAddress, format, SortedSpan.One(tilesetStart + 8)));
		return paletteName;
	}

	/// <summary>
	/// Make sure a frame is registered as tiles that know which palette they use, so the image editor shows them in colour.
	/// Returns the frame's address, or -1 if the frame pointer is bad.
	/// </summary>
	public int EnsureFrameFormat(int tilesetStart, TilesetAnimationEntry entry, int frame)
	{
		if (entry.FramesAddress < 0 || entry.FramesAddress + 4 * entry.FrameCount > model.Count || frame < 0 || frame >= entry.FrameCount)
		{
			return -1;
		}
		int frameAddress = model.ReadPointer(entry.FramesAddress + 4 * frame);
		int length = 32 * entry.TileCount;
		if (frameAddress < 0 || frameAddress + length > model.Count)
		{
			return -1;
		}
		if (!TryGetTable(tilesetStart, out ITableRun _, out string baseName))
		{
			baseName = "graphics.maps.tilesets.animations." + $"t{tilesetStart:x6}";
		}
		ModelDelta token = tokenFactory();
		string hint = EnsurePaletteAnchor(tilesetStart, baseName, token);
		if (hint == null)
		{
			return frameAddress;
		}
		IFormattedRun existing = model.GetNextRun(frameAddress);
		if (existing is ISpriteRun sprite && sprite.Start == frameAddress && sprite.SpriteFormat.PaletteHint == hint && sprite.PointerSources.Count > 0)
		{
			return frameAddress;
		}
		SortedSpan<int> sources = ((existing.Start == frameAddress && existing.PointerSources != null) ? existing.PointerSources : SortedSpan<int>.None);
		for (int f = 0; f < entry.FrameCount; f++)
		{
			if (model.ReadPointer(entry.FramesAddress + 4 * f) == frameAddress)
			{
				sources = sources.Add1(entry.FramesAddress + 4 * f);
			}
		}
		if (existing.Start != frameAddress)
		{
			model.ClearFormat(token, frameAddress, length);
		}
		else if (existing.Length < length)
		{
			model.ClearFormat(token, frameAddress + existing.Length, length - existing.Length);
		}
		model.ObserveRunWritten(token, new TilesetRun(new TilesetFormat(4, entry.TileCount, -1, hint), model, frameAddress, sources));
		return frameAddress;
	}

	private string PaletteHintFor(ITableRun table)
	{
		string anchor = model.GetAnchorFromAddress(-1, table.Start);
		if (string.IsNullOrEmpty(anchor) || !anchor.EndsWith(".table"))
		{
			return null;
		}
		string paletteName = anchor.Substring(0, anchor.Length - ".table".Length) + ".palette";
		if (model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, paletteName) < 0)
		{
			return null;
		}
		return paletteName;
	}

	/// <summary>
	/// Add an animation entry whose frames all start as copies of the tileset's current tiles.
	/// </summary>
	public TilesetAnimationEntry AddEntry(ITableRun table, int firstTile, int tileCount, int frameCount, int timer, bool isSecondary, TilesetAnimationConstants constants, byte[] currentTiles)
	{
		ModelDelta token = tokenFactory();
		tileCount = tileCount.LimitToRange(1, 255);
		frameCount = frameCount.LimitToRange(1, 64);
		timer = timer.LimitToRange(0, 7);
		string paletteHint = PaletteHintFor(table);
		int index = table.ElementCount;
		table = model.RelocateForExpansion(token, table, table.Length + table.ElementLength);
		table = table.Append(token, 1);
		model.ObserveRunWritten(token, table);
		int entry = table.Start + table.ElementLength * index;
		int frameSize = 32 * tileCount;
		int framesAddress = model.FindFreeSpace(model.FreeSpaceStart, 4 * frameCount);
		if (framesAddress < 0)
		{
			framesAddress = model.Count;
			model.ExpandData(token, model.Count + 4 * frameCount + 16);
		}
		for (int f = 0; f < frameCount; f++)
		{
			model.WritePointer(token, framesAddress + 4 * f, 0);
		}
		model.ObserveRunWritten(token, new NoInfoRun(framesAddress, SortedSpan.One(entry)));
		for (int i = 0; i < frameCount; i++)
		{
			int frameAddress = model.FindFreeSpace(model.FreeSpaceStart, frameSize);
			if (frameAddress < 0)
			{
				frameAddress = model.Count;
				model.ExpandData(token, model.Count + frameSize + 16);
			}
			for (int j = 0; j < frameSize; j++)
			{
				int source = firstTile * 32 + j;
				byte value = (byte)((currentTiles != null && source < currentTiles.Length) ? currentTiles[source] : 0);
				token.ChangeData(model, frameAddress + j, value);
			}
			model.WritePointer(token, framesAddress + 4 * i, frameAddress);
			model.ObserveRunWritten(token, new TilesetRun(new TilesetFormat(4, tileCount, -1, paletteHint), model, frameAddress, SortedSpan.One(framesAddress + 4 * i)));
		}
		model.WriteMultiByteValue(entry + 4, 2, token, frameCount);
		model.WriteMultiByteValue(entry + 6, 1, token, timer);
		model.WriteMultiByteValue(entry + 7, 1, token, tileCount);
		model.WriteMultiByteValue(entry + 8, 4, token, firstTile + (isSecondary ? constants.PrimaryTiles : 0));
		model.ClearFormat(token, framesAddress, 4 * frameCount);
		new ModelArrayElement(model, table.Start, index, tokenFactory, table).SetAddress("animations", framesAddress);
		for (int k = 0; k < frameCount; k++)
		{
			int frameAddress2 = model.ReadPointer(framesAddress + 4 * k);
			if (!(model.GetNextRun(frameAddress2) is TilesetRun))
			{
				model.ObserveRunWritten(token, new TilesetRun(new TilesetFormat(4, tileCount, -1, paletteHint), model, frameAddress2, SortedSpan.One(framesAddress + 4 * k)));
			}
		}
		return ReadEntries((ITableRun)model.GetNextRun(table.Start), isSecondary, constants)[index];
	}

	public void RemoveEntry(ITableRun table, int index)
	{
		ModelDelta token = tokenFactory();
		if (index < 0 || index >= table.ElementCount)
		{
			return;
		}
		int entry = table.Start + table.ElementLength * index;
		int framesAddress = model.ReadPointer(entry);
		int frameCount = model.ReadMultiByteValue(entry + 4, 2);
		byte tileCount = model[entry + 7];
		if (framesAddress >= 0 && framesAddress + 4 * frameCount <= model.Count)
		{
			for (int f = 0; f < frameCount; f++)
			{
				int frameAddress = model.ReadPointer(framesAddress + 4 * f);
				if (frameAddress >= 0 && frameAddress + 32 * tileCount <= model.Count)
				{
					model.ClearPointer(token, framesAddress + 4 * f, frameAddress);
					model.ClearFormatAndData(token, frameAddress, 32 * tileCount);
				}
			}
			model.ClearFormatAndData(token, framesAddress, 4 * frameCount);
		}
		for (int i = index + 1; i < table.ElementCount; i++)
		{
			int from = table.Start + table.ElementLength * i;
			int to = from - table.ElementLength;
			int destination = model.ReadPointer(from);
			model.ClearPointer(token, from, destination);
			for (int b = 4; b < table.ElementLength; b++)
			{
				token.ChangeData(model, to + b, model[from + b]);
			}
			model.WritePointer(token, to, destination);
		}
		ITableRun shorter = table.Append(token, -1);
		model.ObserveRunWritten(token, shorter);
	}

	public void SetTimer(ITableRun table, int index, int timer)
	{
		int entry = table.Start + table.ElementLength * index;
		model.WriteMultiByteValue(entry + 6, 1, tokenFactory(), timer.LimitToRange(0, 7));
	}

	/// <summary>
	/// Change the number of frames: new frames copy the last frame; removed frames are freed.
	/// </summary>
	public void SetFrameCount(ITableRun table, int index, int newCount)
	{
		newCount = newCount.LimitToRange(1, 64);
		ModelDelta token = tokenFactory();
		int entry = table.Start + table.ElementLength * index;
		int oldCount = model.ReadMultiByteValue(entry + 4, 2);
		if (oldCount == newCount)
		{
			return;
		}
		byte tileCount = model[entry + 7];
		int framesAddress = model.ReadPointer(entry);
		if (framesAddress < 0)
		{
			return;
		}
		ITableRun frames = (ITableRun)model.GetNextRun(framesAddress);
		if (newCount < oldCount)
		{
			for (int f = newCount; f < oldCount; f++)
			{
				int frameAddress = model.ReadPointer(framesAddress + 4 * f);
				if (frameAddress >= 0 && frameAddress + 32 * tileCount <= model.Count)
				{
					model.ClearPointer(token, framesAddress + 4 * f, frameAddress);
					model.ClearFormatAndData(token, frameAddress, 32 * tileCount);
				}
			}
			model.WriteMultiByteValue(entry + 4, 2, token, newCount);
			if (frames is IUpdateFromParentRun updatable)
			{
				model.ObserveRunWritten(token, updatable.UpdateFromParent(token, 1, entry));
			}
			return;
		}
		byte[] last = ReadFrameBytes(framesAddress, oldCount - 1, tileCount);
		model.WriteMultiByteValue(entry + 4, 2, token, newCount);
		if (frames is IUpdateFromParentRun updatable2)
		{
			frames = (ITableRun)updatable2.UpdateFromParent(token, 1, entry);
		}
		model.ObserveRunWritten(token, frames);
		framesAddress = frames.Start;
		for (int i = oldCount; i < newCount; i++)
		{
			int frameAddress2 = model.FindFreeSpace(model.FreeSpaceStart, 32 * tileCount);
			if (frameAddress2 < 0)
			{
				frameAddress2 = model.Count;
				model.ExpandData(token, model.Count + 32 * tileCount + 16);
			}
			for (int j = 0; j < 32 * tileCount; j++)
			{
				token.ChangeData(model, frameAddress2 + j, (byte)((last != null && j < last.Length) ? last[j] : 0));
			}
			model.WritePointer(token, framesAddress + 4 * i, frameAddress2);
			model.ObserveRunWritten(token, new TilesetRun(new TilesetFormat(4, tileCount, -1, PaletteHintFor(table)), model, frameAddress2, SortedSpan.One(framesAddress + 4 * i)));
		}
	}

	private byte[] ReadFrameBytes(int framesAddress, int frame, int tileCount)
	{
		int frameAddress = model.ReadPointer(framesAddress + 4 * frame);
		if (frameAddress < 0 || frameAddress + 32 * tileCount > model.Count)
		{
			return null;
		}
		byte[] data = new byte[32 * tileCount];
		Array.Copy(model.RawData, frameAddress, data, 0, data.Length);
		return data;
	}

	/// <summary>How many tiles fit in the tileset's half of video memory.</summary>
	private int VideoTileLimit(bool isSecondary)
	{
		int primaryTiles;
		if (TilesetAnimationConstants.TryRead(model, out TilesetAnimationConstants constants))
		{
			primaryTiles = constants.PrimaryTiles;
		}
		else
		{
			primaryTiles = (model.IsFRLG() ? 640 : 512);
		}
		if (!isSecondary)
		{
			return primaryTiles;
		}
		return Math.Max(1, 1024 - primaryTiles);
	}

	/// <summary>
	/// The run that holds the tileset's compressed tiles. The tileset header is passed along as its pointer source, so that moving the tiles (they usually get a few bytes
	/// longer when they are compressed again) also changes the header, even when nothing registered the data as a tileset yet.
	/// </summary>
	private LzTilesetRun FindTilesetRun(int tilesetStart)
	{
		int start = model.ReadPointer(tilesetStart + 4);
		if (start < 0 || start >= model.Count)
		{
			return null;
		}
		if (model.GetNextRun(start) is LzTilesetRun registered && registered.Start == start)
		{
			return registered;
		}
		new BlocksetModel(model, tilesetStart).ReadTiles();
		if (model.GetNextRun(start) is LzTilesetRun created && created.Start == start)
		{
			return created;
		}
		return new LzTilesetRun(new TilesetFormat(4, null), model, start, SortedSpan.One(tilesetStart + 4));
	}

	/// <summary>The tileset's own graphics as one block of 4bpp tiles (32 bytes each), or null if they can't be read.</summary>
	public byte[] ReadTilesetData(int tilesetStart)
	{
		if (tilesetStart < 0 || tilesetStart + 8 > model.Count)
		{
			return null;
		}
		int start = model.ReadPointer(tilesetStart + 4);
		if (start < 0 || start >= model.Count)
		{
			return null;
		}
		BlocksetModel blockset = new BlocksetModel(model, tilesetStart);
		if (blockset.IsCompressed)
		{
			return FindTilesetRun(tilesetStart)?.GetData();
		}
		int[][,] tiles = blockset.ReadTiles();
		if (tiles == null)
		{
			return null;
		}
		byte[] data = new byte[Math.Min(tiles.Length * 32, model.Count - start)];
		Array.Copy(model.RawData, start, data, 0, data.Length);
		return data;
	}

	/// <summary>Compare the first frame of an animation with the tileset's graphics (see <see cref="M:HavenSoft.HexManiac.Core.Models.Map.TilesetAnimations.ReadTilesetData(System.Int32)" />).</summary>
	public FirstFrameState CompareFirstFrame(byte[] tilesetData, TilesetAnimationEntry entry)
	{
		if (tilesetData == null || entry == null || entry.FirstTile < 0)
		{
			return FirstFrameState.Unknown;
		}
		byte[] frame = ReadFrame(entry, 0);
		if (frame == null)
		{
			return FirstFrameState.Unknown;
		}
		int offset = entry.FirstTile * 32;
		bool same = true;
		bool blank = true;
		for (int i = 0; i < frame.Length; i++)
		{
			int num = ((offset + i < tilesetData.Length) ? tilesetData[offset + i] : 0);
			if (num != frame[i])
			{
				same = false;
			}
			if (num != 0)
			{
				blank = false;
			}
		}
		if (same)
		{
			return FirstFrameState.InSync;
		}
		if (!blank)
		{
			return FirstFrameState.Different;
		}
		return FirstFrameState.TilesetBlank;
	}

	/// <summary>
	/// Store the first frame of the animation in the tileset's own graphics (over the tiles the animation covers), so the tileset picture, the map editor's tile picker
	/// and block editor, and the game before its first animation tick all show it. The animation code still replaces the tiles when it ticks, exactly as before.
	/// The tiles are compressed again (the tileset moves to free space if they got longer) and everything is written to 'token', so undo takes it all back at once.
	/// A tileset with fewer tiles than the animation reaches grows by blank tiles (as far as video memory has room for them).
	/// </summary>
	public TilesetSyncResult ShowFirstFrameInTileset(ModelDelta token, int tilesetStart, TilesetAnimationEntry entry)
	{
		if (entry == null || entry.IsBuiltIn || entry.FirstTile < 0 || tilesetStart < 0 || tilesetStart + 8 > model.Count)
		{
			return new TilesetSyncResult(0, 0, Failed: true);
		}
		byte[] frame = ReadFrame(entry, 0);
		int start = model.ReadPointer(tilesetStart + 4);
		if (frame == null || start < 0 || start >= model.Count)
		{
			return new TilesetSyncResult(0, 0, Failed: true);
		}
		BlocksetModel blockset = new BlocksetModel(model, tilesetStart);
		int firstByte = entry.FirstTile * 32;
		int limitBytes = VideoTileLimit(blockset.IsSecondary) * 32;
		int storable = Math.Max(0, Math.Min(frame.Length, limitBytes - firstByte));
		int skipped = (frame.Length - storable + 31) / 32;
		if (!blockset.IsCompressed)
		{
			int tileCount = blockset.ReadTiles()?.Length ?? 0;
			int writable = Math.Max(0, Math.Min(storable, tileCount * 32 - firstByte));
			skipped += (storable - writable + 31) / 32;
			int changedPlain = 0;
			for (int t = 0; t * 32 < writable; t++)
			{
				bool tileChanged = false;
				for (int i = 0; i < 32; i++)
				{
					if (model[start + firstByte + t * 32 + i] != frame[t * 32 + i])
					{
						token.ChangeData(model, start + firstByte + t * 32 + i, frame[t * 32 + i]);
						tileChanged = true;
					}
				}
				if (tileChanged)
				{
					changedPlain++;
				}
			}
			return new TilesetSyncResult(changedPlain, skipped, Failed: false);
		}
		LzTilesetRun run = FindTilesetRun(tilesetStart);
		byte[] data = run?.GetData();
		if (data == null)
		{
			return new TilesetSyncResult(0, 0, Failed: true);
		}
		byte[] newData = new byte[Math.Max(data.Length, firstByte + storable)];
		Array.Copy(data, newData, data.Length);
		Array.Copy(frame, 0, newData, firstByte, storable);
		int changed = 0;
		for (int j = 0; j * 32 < newData.Length; j++)
		{
			for (int k = 0; k < 32 && j * 32 + k < newData.Length; k++)
			{
				byte before = (byte)((j * 32 + k < data.Length) ? data[j * 32 + k] : 0);
				if (newData[j * 32 + k] != before)
				{
					changed++;
					break;
				}
			}
		}
		if (changed == 0 && newData.Length == data.Length)
		{
			return new TilesetSyncResult(0, skipped, Failed: false);
		}
		IReadOnlyList<byte> compressed = LZRun.Compress(newData, 0, newData.Length);
		LzTilesetRun newRun = model.RelocateForExpansion(token, run, compressed.Count);
		for (int l = 0; l < compressed.Count; l++)
		{
			token.ChangeData(model, newRun.Start + l, compressed[l]);
		}
		for (int m = compressed.Count; m < run.Length; m++)
		{
			token.ChangeData(model, newRun.Start + m, byte.MaxValue);
		}
		model.ObserveRunWritten(token, new LzTilesetRun(run.TilesetFormat, model, newRun.Start, newRun.PointerSources));
		return new TilesetSyncResult(changed, skipped, Failed: false);
	}

	/// <summary>
	/// Animations made before the tileset showed their first frame leave the tileset's tiles blank, so there is nothing to pick in the map editor's block editor.
	/// For every animation that was added with HexManiac to this tileset and has nothing but blank tiles under it in the tileset, store the first frame there.
	/// A tileset that has some other picture there is never overwritten here (<see cref="M:HavenSoft.HexManiac.Core.Models.Map.TilesetAnimations.ShowFirstFrameInTileset(HavenSoft.HexManiac.Core.Models.ModelDelta,System.Int32,HavenSoft.HexManiac.Core.Models.Map.TilesetAnimationEntry)" /> does that when asked).
	/// Returns how many animations got their first frame stored.
	/// </summary>
	public int ShowFirstFramesInBlankTiles(ModelDelta token, int tilesetStart, bool isSecondary, TilesetAnimationConstants constants)
	{
		if (!TryGetTable(tilesetStart, out ITableRun table, out string _))
		{
			return 0;
		}
		int count = 0;
		byte[] tileset = null;
		foreach (TilesetAnimationEntry entry in ReadEntries(table, isSecondary, constants))
		{
			if (tileset == null)
			{
				tileset = ReadTilesetData(tilesetStart);
			}
			if (CompareFirstFrame(tileset, entry) == FirstFrameState.TilesetBlank)
			{
				if (ShowFirstFrameInTileset(token, tilesetStart, entry).ChangedTiles > 0)
				{
					count++;
				}
				tileset = null;
			}
		}
		return count;
	}

	/// <summary>
	/// The game's InitTilesetAnim_* routines are tiny: they store a counter max and a callback pointer that sits in their literal pool.
	/// Find that pointer (a thumb address in the ROM) so the generated code can keep calling it.
	/// </summary>
	private int FindCallbackInInit(int initAddress)
	{
		return FindCallbackInInit(model, initAddress);
	}

	/// <summary>
	/// Decode the init routine (a few thumb instructions up to the first return) and return the thumb pointer it loads from its own literal pool, or NULL.
	/// Only literals that the routine itself loads with 'ldr rN, [pc, #imm]' count: some inits (Petalburg, Fallarbor, Fortree, Lilycove, Mossdeep) install no callback,
	/// and looking at the words after them instead finds the literal pool of the NEXT init routine (Rustboro's windy water animation, which then corrupted the tiles
	/// of every map that used the tileset once an animation was added to it).
	/// </summary>
	public static int FindCallbackInInit(IDataModel model, int initAddress)
	{
		int start = initAddress & -2;
		int result = -134217728;
		for (int offset = 0; offset < 64 && start + offset + 2 <= model.Count; offset += 2)
		{
			int instruction = model.ReadMultiByteValue(start + offset, 2);
			if ((instruction & 0xF800) == 18432)
			{
				int literal = ((start + offset + 4) & -4) + (instruction & 0xFF) * 4;
				if (literal + 4 > model.Count)
				{
					continue;
				}
				int word = model.ReadMultiByteValue(literal, 4);
				if (word >= 134217728 && word < 134217728 + model.Count && (word & 1) != 0)
				{
					int candidate = word - 134217728;
					if (candidate != start + 1)
					{
						result = candidate;
					}
				}
			}
			else if (instruction == 18288 || (instruction & 0xFF00) == 48384 || (instruction & 0xFF87) == 18176)
			{
				break;
			}
		}
		return result;
	}

	private int InsertCallback(string name, int tableAddress, int originalCallback, TilesetAnimationConstants constants)
	{
		ModelDelta token = tokenFactory();
		int start = model.FindFreeSpace(model.FreeSpaceStart, 192);
		if (start < 0)
		{
			start = model.Count;
			model.ExpandData(token, model.Count + 256);
		}
		int chain = ((originalCallback != -134217728) ? ((originalCallback & -2) + 134217728) : 0);
		string code = $"\r\npush {{r4-r7, lr}}\r\nmov  r6, r0                     @ r6 = timer\r\n\r\n@ keep the tileset's own animation running\r\nldr  r7, =0x{chain:X8}\r\ncmp  r7, #0\r\nbeq  <read_table>\r\nmov  r0, r6\r\nbl   <long_branch>\r\n\r\nread_table:\r\nldr  r4, =<{tableAddress:X6}>   @ r4 = current table entry\r\nsub  r4, #12\r\nldr  r5, =0xFEFEFEFE            @ r5 = end token\r\nloop:\r\n  add  r4, #12\r\n  ldr  r0, [r4, #0]\r\n  cmp  r0, r5\r\n  beq  <end>\r\n\r\n  @ only animate when the timer is a multiple of 1 << entry.timer\r\n  mov  r0, #1\r\n  ldrb r1, [r4, #6]\r\n  lsl  r0, r1\r\n  sub  r0, #1\r\n  and  r0, r6\r\n  cmp  r0, #0\r\n  bne  <loop>\r\n\r\n  @ frame = (timer >> entry.timer) % entry.frames\r\n  mov  r0, r6\r\n  lsr  r0, r1\r\n  ldrh r1, [r4, #4]\r\n  cmp  r1, #0\r\n  beq  <loop>\r\nmod_loop:\r\n  cmp  r0, r1\r\n  blo  <mod_done>\r\n  sub  r0, r0, r1\r\n  b    <mod_loop>\r\nmod_done:\r\n  lsl  r0, #2\r\n  ldr  r2, [r4, #0]\r\n  ldr  r0, [r2, r0]             @ r0 = source graphics (this frame)\r\n\r\n  @ r1 = destination in VRAM\r\n  ldr  r1, [r4, #8]\r\n  lsl  r1, #5\r\n  ldr  r2, =0x06000000\r\n  add  r1, r2\r\n\r\n  @ r2 = byte count\r\n  ldrb r2, [r4, #7]\r\n  lsl  r2, #5\r\n\r\n  @ queue the copy: if (bufferSize < 20) buffer[bufferSize++] = (src, dest, size)\r\n  ldr  r3, =0x{constants.BufferSize:X8}\r\n  ldrb r7, [r3, #0]\r\n  cmp  r7, #20\r\n  bhs  <loop>\r\n  lsl  r5, r7, #3\r\n  lsl  r7, r7, #2\r\n  add  r7, r5\r\n  ldr  r5, =0x{constants.Buffer:X8}\r\n  add  r7, r5\r\n  str  r0, [r7, #0]\r\n  str  r1, [r7, #4]\r\n  strh r2, [r7, #8]\r\n  ldrb r7, [r3, #0]\r\n  add  r7, #1\r\n  strb r7, [r3, #0]\r\n  ldr  r5, =0xFEFEFEFE\r\n  b    <loop>\r\n\r\nend:\r\npop  {{r4-r7, pc}}\r\nlong_branch:\r\n  add  r7, #1\r\n  bx   r7\r\n";
		parser.Compile(token, model, start, code.SplitLines());
		PokemonModel.UniquifyName(model, start, ref name);
		model.ObserveAnchorWritten(token, name, new NoInfoRun(start + 1));
		return start;
	}

	private int InsertInit(string name, int tableAddress, int callbackAddress, int originalInit, bool isSecondary, TilesetAnimationConstants constants)
	{
		ModelDelta token = tokenFactory();
		int start = model.FindFreeSpace(model.FreeSpaceStart, 160);
		if (start < 0)
		{
			start = model.Count;
			model.ExpandData(token, model.Count + 256);
		}
		int counter = (isSecondary ? constants.SecondaryCounter : constants.PrimaryCounter);
		int max = (isSecondary ? constants.SecondaryMax : constants.PrimaryMax);
		int callbackVariable = (isSecondary ? constants.SecondaryCallback : constants.PrimaryCallback);
		int chain = ((originalInit != -134217728) ? ((originalInit & -2) + 134217728) : 0);
		string code = $"\r\npush {{r4-r7, lr}}\r\n\r\n@ run the tileset's own init first (it sets its counter max and callback)\r\nldr  r7, =0x{chain:X8}\r\ncmp  r7, #0\r\nbeq  <counter>\r\nbl   <long_branch>\r\n\r\ncounter:\r\nldr  r0, =0x{counter:X8}\r\nmov  r1, #0\r\nstrh r1, [r0, #0]\r\n\r\n@ r1 = 1 << (largest entry.timer)\r\nldr  r2, =<{tableAddress:X6}>\r\nsub  r2, #12\r\nldr  r3, =0xFEFEFEFE\r\nmov  r1, #0\r\nloop1:\r\n  add  r2, #12\r\n  ldr  r0, [r2, #0]\r\n  cmp  r0, r3\r\n  beq  <done1>\r\n  ldrb r0, [r2, #6]\r\n  cmp  r0, r1\r\n  blo  <loop1>\r\n  mov  r1, r0\r\n  b    <loop1>\r\ndone1:\r\nmov  r0, #1\r\nlsl  r0, r1\r\nmov  r1, r0\r\n\r\n@ r1 *= every entry.frames\r\nldr  r2, =<{tableAddress:X6}>\r\nsub  r2, #12\r\nloop2:\r\n  add  r2, #12\r\n  ldr  r0, [r2, #0]\r\n  cmp  r0, r3\r\n  beq  <done2>\r\n  ldrh r0, [r2, #4]\r\n  cmp  r0, #0\r\n  beq  <loop2>\r\n  mul  r1, r0\r\n  b    <loop2>\r\ndone2:\r\n\r\n@ combine with the original counter max (if any) so both animations stay in sync: max = original * ours, unless that overflows\r\nldr  r0, =0x{max:X8}\r\nldrh r2, [r0, #0]\r\ncmp  r2, #0\r\nbeq  <store>\r\nmul  r2, r1\r\nldr  r3, =0x00010000\r\ncmp  r2, r3\r\nbhs  <store>\r\nmov  r1, r2\r\nstore:\r\nstrh r1, [r0, #0]\r\n\r\n@ install the table callback\r\nldr  r0, =0x{callbackVariable:X8}\r\nldr  r1, =<{callbackAddress + 1:X6}>\r\nstr  r1, [r0, #0]\r\n\r\npop  {{r4-r7, pc}}\r\nlong_branch:\r\n  add  r7, #1\r\n  bx   r7\r\n";
		parser.Compile(token, model, start, code.SplitLines());
		PokemonModel.UniquifyName(model, start, ref name);
		model.ObserveAnchorWritten(token, name, new NoInfoRun(start + 1));
		return start;
	}
}
