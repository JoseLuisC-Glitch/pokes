using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public class ToolTipContentVisitor : IDataFormatVisitor
{
	private readonly IDataModel model;

	public ObservableCollection<object> Content { get; } = new ObservableCollection<object>();

	public ToolTipContentVisitor(IDataModel model)
	{
		this.model = model;
	}

	public void Visit(Undefined dataFormat, byte data)
	{
	}

	public void Visit(None dataFormat, byte data)
	{
	}

	public void Visit(UnderEdit dataFormat, byte data)
	{
	}

	public void Visit(Pointer pointer, byte data)
	{
		Content.Add(pointer.DestinationAsText);
		IFormattedRun destinationRun = model.GetNextRun(pointer.Destination);
		object runSpecificContent = BuildContentForRun(model, pointer.Source, pointer.Destination, destinationRun);
		if (runSpecificContent == null)
		{
			return;
		}
		if (destinationRun is ITableRun { ElementCount: 1, ElementContent: var elementContent } table && elementContent.Any((ArrayRunElementSegment seg) => seg.Name == "sprites"))
		{
			int source = table.Start + table.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == "sprites").Sum((ArrayRunElementSegment seg) => seg.Length);
			if (model.GetNextRun(model.ReadPointer(source)) is OverworldSpriteListRun osl && model.GetNextRun(osl.ReadPointer(model, 0)) is ISpriteRun spriteRun)
			{
				IReadOnlyList<IPaletteRun> pals = spriteRun.FindRelatedPalettes(model, source);
				IPixelViewModel image = ReadonlyPixelViewModel.Create(model, spriteRun, pals.FirstOrDefault(), useTransparency: true);
				Content.Add(image);
			}
		}
		Content.Add(runSpecificContent);
	}

	public static object BuildContentForRun(IDataModel model, int source, int destination, IFormattedRun destinationRun, int preferredPaletteStart = -1, int preferredSpritePage = 0)
	{
		if (destination != destinationRun.Start)
		{
			return null;
		}
		if (destinationRun is ISpriteRun sprite)
		{
			if (sprite is LzTilemapRun tilemap)
			{
				tilemap.FindMatchingTileset(model);
			}
			IReadOnlyList<IPaletteRun> paletteRuns = sprite.FindRelatedPalettes(model, source);
			IPaletteRun paletteRun = paletteRuns.FirstOrDefault();
			if (preferredPaletteStart >= 0)
			{
				paletteRun = paletteRuns.FirstOrDefault((IPaletteRun pRun) => pRun.Start == preferredPaletteStart) ?? (model.GetNextRun(preferredPaletteStart) as IPaletteRun);
			}
			int tableIndex = -1;
			if (model.GetNextRun(source) is ITableRun tableRun)
			{
				tableIndex = tableRun.ConvertByteOffsetToArrayOffset(source).ElementIndex;
			}
			int[,] pixels = sprite.GetPixels(model, preferredSpritePage, tableIndex);
			if (pixels == null)
			{
				return null;
			}
			IReadOnlyList<short> colors = paletteRun?.AllColors(model) ?? TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, sprite.SpriteFormat.BitsPerPixel));
			short[] imageData = SpriteTool.Render(pixels, colors, paletteRun?.PaletteFormat.InitialBlankPages ?? 0, 0);
			return new ReadonlyPixelViewModel(sprite.SpriteFormat, imageData, colors[0]);
		}
		if (destinationRun is IPaletteRun paletteRun2)
		{
			return new ReadonlyPaletteCollection(paletteRun2.GetPalette(model, 0));
		}
		if (destinationRun is IStreamRun streamRun)
		{
			string[] lines = streamRun.SerializeRun().Split(Environment.NewLine);
			if (lines.Length > 20)
			{
				lines = lines.Take(20).ToArray();
			}
			return EllipsedLines(lines);
		}
		if (destinationRun is ArrayRun arrayRun)
		{
			StringBuilder stream = new StringBuilder();
			arrayRun.AppendTo(model, stream, arrayRun.Start, arrayRun.ElementLength * Math.Min(20, arrayRun.ElementCount), 0);
			return EllipsedLines(stream.ToString().SplitLines());
		}
		if (destinationRun is BlockmapRun blockmapRun)
		{
			IPixelViewModel canvas = model.CurrentCacheScope.GetImage(blockmapRun);
			if (canvas == null)
			{
				return null;
			}
			return new ReadonlyPixelViewModel(canvas.PixelWidth, canvas.PixelHeight, canvas.PixelData, canvas.Transparent);
		}
		return null;
	}

	public void Visit(Anchor anchor, byte data)
	{
		anchor.OriginalFormat.Visit(this, data);
	}

	public void Visit(SpriteDecorator sprite, byte data)
	{
		sprite.OriginalFormat.Visit(this, data);
	}

	public void Visit(StreamEndDecorator decorator, byte data)
	{
		decorator.OriginalFormat.Visit(this, data);
	}

	public void Visit(PCS pcs, byte data)
	{
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
	}

	public void Visit(Ascii ascii, byte data)
	{
	}

	public void Visit(Braille braille, byte data)
	{
	}

	public void Visit(Integer integer, byte data)
	{
		if (model.GetNextRun(integer.Source) is WordRun wordRun)
		{
			string desiredToolTip = wordRun.SourceArrayName;
			if (wordRun.MultOffset != 1)
			{
				desiredToolTip = desiredToolTip + "*" + wordRun.MultOffset;
			}
			if (wordRun.ValueOffset > 0)
			{
				desiredToolTip = desiredToolTip + "+" + wordRun.ValueOffset;
			}
			if (wordRun.ValueOffset < 0)
			{
				desiredToolTip += wordRun.ValueOffset;
			}
			if (!string.IsNullOrEmpty(wordRun.Note))
			{
				desiredToolTip = desiredToolTip + Environment.NewLine + wordRun.Note;
			}
			desiredToolTip = desiredToolTip + Environment.NewLine + "Changing one copy of a constant will automatically update all other copies.";
			Content.Add(desiredToolTip);
		}
	}

	public void Visit(IntegerEnum integer, byte data)
	{
		Content.Add(integer.Value);
		if (!(model.GetNextRun(integer.Source) is ITableRun containingTable))
		{
			return;
		}
		ArrayOffset offset = containingTable.ConvertByteOffsetToArrayOffset(integer.Source);
		int enumValue = model.ReadMultiByteValue(offset.SegmentStart, containingTable.ElementContent[offset.SegmentIndex].Length);
		ArrayRunElementSegment segment = containingTable.ElementContent[offset.SegmentIndex];
		if (segment is ArrayRunRecordSegment recordSegment)
		{
			segment = recordSegment.CreateConcrete(model, integer.Source);
		}
		if (segment is ArrayRunEnumSegment enumSeg)
		{
			int parentAddress = model.GetAddressFromAnchor(new ModelDelta(), -1, enumSeg.EnumName);
			if (model.GetNextRun(parentAddress) is ArrayRun parentArray)
			{
				GetEnumImage(model, Content, enumValue, parentArray);
			}
		}
	}

	public static IPixelViewModel GetEnumImage(IDataModel model, int enumValue, ArrayRun parentArray)
	{
		if (parentArray == null)
		{
			return null;
		}
		foreach (ArrayRun array in model.GetRelatedArrays(parentArray))
		{
			int segOffset = 0;
			foreach (ArrayRunElementSegment seg in array.ElementContent)
			{
				int itemIndex = enumValue + array.ParentOffset.BeginningMargin;
				int source = array.Start + array.ElementLength * itemIndex + segOffset;
				if (source >= 0 && source < model.Count)
				{
					int destination = model.ReadPointer(array.Start + array.ElementLength * itemIndex + segOffset);
					segOffset += seg.Length;
					if (seg.Type == ElementContentType.Pointer && model.GetNextRun(destination) is ISpriteRun spriteRun)
					{
						IReadOnlyList<IPaletteRun> paletteRuns = spriteRun.FindRelatedPalettes(model, array.Start + array.ElementLength * itemIndex);
						return ReadonlyPixelViewModel.Create(model, spriteRun, paletteRuns.FirstOrDefault(), useTransparency: true);
					}
				}
			}
		}
		return null;
	}

	public static void GetEnumImage(IDataModel model, ObservableCollection<object> content, int enumValue, ArrayRun parentArray)
	{
		IPixelViewModel result = GetEnumImage(model, enumValue, parentArray);
		if (result != null)
		{
			content.Add(result);
		}
	}

	public void Visit(IntegerHex integer, byte data)
	{
	}

	public void Visit(EggSection section, byte data)
	{
	}

	public void Visit(EggItem item, byte data)
	{
	}

	public void Visit(PlmItem item, byte data)
	{
		Content.Add(item.ToString());
	}

	public void Visit(BitArray array, byte data)
	{
		using (ModelCacheScope.CreateScope(model))
		{
			ITableRun tableRun = (ITableRun)model.GetNextRun(array.Source);
			ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(array.Source);
			List<string> options = (tableRun.ElementContent[offset.SegmentIndex] as ArrayRunBitArraySegment)?.GetOptions(model)?.ToList();
			if (options == null)
			{
				return;
			}
			for (int i = 0; i < array.Length; i++)
			{
				int group = i * 8;
				for (int j = 0; j < 8 && group + j < options.Count; j++)
				{
					if (((model[array.Source + i] >> j) & 1) != 0)
					{
						Content.Add(options[group + j]);
					}
				}
			}
			if (Content.Count == 0)
			{
				Content.Add("- None -");
			}
		}
	}

	public void Visit(MatchedWord word, byte data)
	{
		Content.Add(word.Name);
	}

	public void Visit(EndStream stream, byte data)
	{
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
		Content.Add("This byte marks the start of an LZ compressed data section.");
		Content.Add("After the identifier byte and the length, compressed data consists of 3 types of tokens:");
		Content.Add("(1) a 1 byte section header, telling you which of the next 8 tokens are compressed.");
		Content.Add("(2) A raw uncompressed byte.");
		Content.Add("(3) A 2-byte token representing anywhere from 3 to 18 compressed bytes.");
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
	}

	public void Visit(LzCompressed lz, byte data)
	{
	}

	public void Visit(LzUncompressed lz, byte data)
	{
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
	}

	public void Visit(HavenSoft.HexManiac.Core.ViewModels.DataFormats.Tuple tuple, byte data)
	{
		Content.Add(tuple.ToString());
	}

	public static string EllipsedLines(string[] lines)
	{
		for (int i = 0; i < lines.Length; i++)
		{
			if (lines[i].Length > 70)
			{
				lines[i] = lines[i].Substring(0, 67) + "...";
			}
		}
		return Environment.NewLine.Join(lines);
	}
}
