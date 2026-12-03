using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class TilemapTableRun : BaseRun, ITableRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private readonly IDataModel model;

	private int lastFormatCreated = int.MaxValue;

	public ArrayRunElementSegment Segment { get; }

	public string TilemapAnchor { get; }

	public TilemapMargins Margins { get; }

	public int ElementCount { get; }

	public int ElementLength { get; }

	public IReadOnlyList<string> ElementNames { get; } = new string[0];

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public bool CanAppend => false;

	public override int Length { get; }

	public override string FormatString { get; }

	public TilemapTableRun(IDataModel model, string anchorName, ArrayRunElementSegment segment, TilemapMargins margins, int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.model = model;
		TilemapAnchor = anchorName;
		Segment = segment;
		Margins = margins;
		int tilemapAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchorName);
		if (model.GetNextRun(tilemapAddress) is ITilemapRun { SpriteFormat: var spriteFormat } tilemap)
		{
			int height = spriteFormat.TileHeight + margins.Top + margins.Bottom;
			int width = tilemap.SpriteFormat.TileWidth + margins.Left + margins.Right;
			ElementCount = height * margins.LengthMultiplier;
			ElementLength = width * Segment.Length;
			ElementContent = (from i in width.Range()
				select segment).ToArray();
		}
		Length = ElementCount * ElementLength;
		FormatString = $"[{segment.SerializeFormat}]{anchorName}{Margins}";
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		throw new NotImplementedException();
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		ITableRunExtensions.Clear(this, model, changeToken, start, length);
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		IDataFormat inner = this.CreateSegmentDataFormat(data, index);
		if (index > lastFormatCreated)
		{
			lastFormatCreated = index;
			return inner;
		}
		if ((index - Start) % ElementLength != 0)
		{
			return inner;
		}
		int address = data.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, TilemapAnchor);
		ITilemapRun run = data.GetNextRun(address) as ITilemapRun;
		IPixelViewModel pixels = data.CurrentCacheScope.GetImage(run);
		if (pixels == null)
		{
			return inner;
		}
		int missingTopRows = (index - Start) / ElementLength;
		pixels = Crop(pixels, -Margins.Left * 8, -Margins.Top * 8, -Margins.Right * 8, -Margins.Bottom * 8);
		pixels = DuplicateDown(pixels, Margins.LengthMultiplier);
		pixels = Crop(pixels, 0, missingTopRows * 8, 0, 0);
		lastFormatCreated = index;
		return new SpriteDecorator(inner, pixels, pixels.PixelWidth / 8, pixels.PixelHeight / 8);
	}

	public static ReadonlyPixelViewModel Crop(IPixelViewModel pixels, int left, int top, int right, int bottom)
	{
		int num = pixels.PixelWidth - left - right;
		int num2 = pixels.PixelHeight - top - bottom;
		int width = num;
		int height = num2;
		short[] pixelData = new short[width * height];
		for (int y = 0; y < height; y++)
		{
			int originalDataStart = pixels.PixelWidth * (y + top) + left;
			if (originalDataStart >= 0)
			{
				int croppedDataStart = width * y;
				Array.Copy(pixels.PixelData, originalDataStart, pixelData, croppedDataStart, width);
			}
		}
		return new ReadonlyPixelViewModel(new SpriteFormat(4, width / 8, height / 8, string.Empty), pixelData, pixels.Transparent);
	}

	public static IPixelViewModel DuplicateDown(IPixelViewModel pixels, int count)
	{
		if (count == 1)
		{
			return pixels;
		}
		short[] pixelData = new short[pixels.PixelWidth * pixels.PixelHeight * count];
		for (int y = 0; y < pixels.PixelHeight; y++)
		{
			int originalDataStart = pixels.PixelWidth * y;
			for (int i = 0; i < count; i++)
			{
				int newDataStart = pixels.PixelWidth * y + pixels.PixelData.Length * i;
				Array.Copy(pixels.PixelData, originalDataStart, pixelData, newDataStart, pixels.PixelWidth);
			}
		}
		return new ReadonlyPixelViewModel(new SpriteFormat(4, pixels.PixelWidth / 8, pixels.PixelHeight / 8 * count, string.Empty), pixelData, -1);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		return new TilemapTableRun(model, TilemapAnchor, Segment, Margins, start, pointerSources);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new TilemapTableRun(model, TilemapAnchor, Segment, Margins, Start, newPointerSources);
	}
}
