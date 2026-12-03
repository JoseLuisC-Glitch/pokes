using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models;

public class PCSConverter : ITextConverter
{
	private readonly string gameCode;

	private readonly IDataModel model;

	private Lazy<int[]> fontWidth;

	public PCSConverter(string gameCode, IDataModel model)
	{
		this.gameCode = gameCode;
		if (this.gameCode.Length > 4)
		{
			this.gameCode = gameCode.Substring(4);
		}
		this.model = model;
		fontWidth = new Lazy<int[]>(UpdateFontWidthCache);
	}

	public List<byte> Convert(string text, out bool containsBadCharacters)
	{
		return PCSString.Convert(text, gameCode, out containsBadCharacters);
	}

	public string Convert(IReadOnlyList<byte> data, int startIndex, int length, bool includeNewlineCharacters = false)
	{
		return PCSString.Convert(gameCode, data, startIndex, length, includeNewlineCharacters);
	}

	public bool AnyMacroStartsWith(string input)
	{
		if (!PCSString.TextMacros.TryGetValue(gameCode, out IReadOnlyDictionary<string, byte[]> macros))
		{
			return false;
		}
		return macros.Keys.Any((string key) => key.StartsWith(input));
	}

	public IReadOnlyList<TextSegment> GetOverflow(string input, int maxWidth)
	{
		if (!PCSString.TextMacros.TryGetValue(gameCode, out IReadOnlyDictionary<string, byte[]> macros))
		{
			macros = new Dictionary<string, byte[]>();
		}
		if (fontWidth == null)
		{
			UpdateFontWidthCache();
		}
		return PCSString.GetOverflow(macros, fontWidth.Value, input, maxWidth);
	}

	private int[] UpdateFontWidthCache()
	{
		if (model == null)
		{
			return Array.Empty<int>();
		}
		ITableRun table = model.GetTable("graphics.text.font.black.width") ?? model.GetTable("graphics.text.font.default.width");
		if (table == null)
		{
			return Array.Empty<int>();
		}
		int[] result = new int[table.ElementCount];
		for (int i = 0; i < result.Length; i++)
		{
			result[i] = model[table.Start + i];
		}
		return result;
	}
}
