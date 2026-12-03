using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class LzPaletteRun : PagedLZRun, IPaletteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	public PaletteFormat PaletteFormat { get; }

	public override string FormatString { get; }

	public override int Pages
	{
		get
		{
			if (Start + 4 > Model.Count)
			{
				return 1;
			}
			int num = LZRun.ReadDecompressedLength(Model, Start);
			int paletteLength = (int)Math.Pow(2.0, PaletteFormat.Bits) * 2;
			return num / paletteLength;
		}
	}

	protected override int UncompressedPageLength => PaletteFormat.ExpectedByteLengthPerPage;

	public LzPaletteRun(PaletteFormat paletteFormat, IDataModel data, int start, SortedSpan<int> sources = null)
		: base(data, start, paletteFormat.AllowLengthErrors, sources)
	{
		PaletteFormat = paletteFormat;
		if (!IsValidDecompressedLength(DecompressedLength))
		{
			InvalidateLength();
		}
		FormatString = $"`lzp{paletteFormat.Bits}`";
		if (paletteFormat.InitialBlankPages != 0)
		{
			FormatString = $"`lzp{paletteFormat.Bits}:";
			for (int i = 0; i < paletteFormat.Pages; i++)
			{
				FormatString += "0123456789ABCDEFabcdef"[paletteFormat.InitialBlankPages + i];
			}
			FormatString += "`";
		}
	}

	protected override bool IsValidDecompressedLength(int decompressedLength)
	{
		return (int)Math.Pow(2.0, PaletteFormat.Bits) * 2 <= decompressedLength;
	}

	public static bool TryParsePaletteFormat(string pointerFormat, out PaletteFormat paletteFormat)
	{
		paletteFormat = default;
		if (!pointerFormat.StartsWith("`lzp") || !pointerFormat.EndsWith("`"))
		{
			return false;
		}
		return TryParseDimensions(pointerFormat, out paletteFormat);
	}

	public static bool TryParseDimensions(string format, out PaletteFormat paletteFormat)
	{
		paletteFormat = default;
		string[] pageSplit = format.Substring(4, format.Length - 5).Split(':');
		bool allowLengthErrors = pageSplit[0].EndsWith("!");
		if (allowLengthErrors)
		{
			pageSplit[0] = pageSplit[0].Substring(0, pageSplit[0].Length - 1);
		}
		if (!int.TryParse(pageSplit[0], out var bits))
		{
			return false;
		}
		if (!bits.IsAny(1, 2, 4, 8))
		{
			return false;
		}
		int pages = 1;
		int pageStart = 0;
		if (pageSplit.Length == 2)
		{
			char lastPageID = pageSplit[1].ToUpper().LastOrDefault();
			int lastPageIndex = "0123456789ABCDEFabcdef".IndexOf(lastPageID);
			if (lastPageIndex > 0)
			{
				pages = lastPageIndex + 1;
			}
			char firstPageID = pageSplit[1].ToUpper().FirstOrDefault();
			int firstPageIndex = "0123456789ABCDEFabcdef".IndexOf(firstPageID);
			if (firstPageIndex > 0)
			{
				pageStart = firstPageIndex;
			}
			pages -= firstPageIndex;
		}
		paletteFormat = new PaletteFormat(bits, pages, pageStart, allowLengthErrors);
		return true;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new LzPaletteRun(PaletteFormat, Model, Start, newPointerSources);
	}

	public IPaletteRun Duplicate(PaletteFormat newFormat)
	{
		return new LzPaletteRun(newFormat, Model, Start, PointerSources);
	}

	public IReadOnlyList<short> GetPalette(IDataModel model, int page)
	{
		byte[] data = LZRun.Decompress(model, Start, AllowLengthErrors);
		int colorCount = (int)Math.Pow(2.0, PaletteFormat.Bits);
		int pageLength = colorCount * 2;
		page %= Pages;
		if (data == null)
		{
			return TileViewModel.CreateDefaultPalette(pageLength);
		}
		return PaletteRun.GetPalette(data, page * pageLength, colorCount);
	}

	public IPaletteRun SetPalette(IDataModel model, ModelDelta token, int page, IReadOnlyList<short> colors)
	{
		byte[] data = LZRun.Decompress(model, Start, allowLengthErrors: true);
		int colorCount = (int)Math.Pow(2.0, PaletteFormat.Bits);
		int pageLength = colorCount * 2;
		page = ((colors.Count <= colorCount) ? (page % Pages) : 0);
		byte[] dataBefore = (byte[])data.Clone();
		int colorsThatFit = (data.Length - page * pageLength) / 2;
		if (colors.Count > colorsThatFit)
		{
			colors = colors.Take(colorsThatFit).ToList();
		}
		PaletteRun.SetPalette(data, page * pageLength, colors);
		if (Enumerable.SequenceEqual(data, dataBefore))
		{
			return this;
		}
		IReadOnlyList<byte> newModelData = LZRun.Compress(data, 0, data.Length);
		IPaletteRun newRun = model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new LzPaletteRun(PaletteFormat, model, newRun.Start, newRun.PointerSources);
		model.ObserveRunWritten(token, newRun);
		return newRun;
	}
}
