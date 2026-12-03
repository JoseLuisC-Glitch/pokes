using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class PCSRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun, IEquatable<IFormattedRun>
{
	public const char StringDelimeter = '"';

	public static readonly string SharedFormatString = "\"" + string.Empty + "\"";

	private readonly IDataModel model;

	private int cachedIndex = int.MaxValue;

	private string cachedFullString;

	public override int Length { get; }

	public override string FormatString => SharedFormatString;

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	public PCSRun(IDataModel model, int start, int length, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.model = model;
		Length = length;
	}

	public bool Equals(IFormattedRun run)
	{
		if (!(run is PCSRun other))
		{
			return false;
		}
		if (Start == other.Start && Length == other.Length)
		{
			return model == other.model;
		}
		return false;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		if (index < cachedIndex)
		{
			cachedFullString = data.TextConverter.Convert(data, Start, Length);
		}
		cachedIndex = index;
		return CreatePCSFormat(data, Start, index, cachedFullString);
	}

	public static IDataFormat CreatePCSFormat(IDataModel model, int start, int index, string fullString)
	{
		if (PCSString.IsEscaped(model, index))
		{
			return new EscapedPCS(start, index - start, fullString, model[index]);
		}
		string pcsCharacters = PCSString.Convert(model, index, 1);
		if (pcsCharacters == null)
		{
			return new ErrorPCS(start, index - start, fullString, model[index]);
		}
		string character = pcsCharacters.Substring(1);
		if (index == start)
		{
			character = "\"" + character;
		}
		return new PCS(start, index - start, fullString, character);
	}

	public string SerializeRun()
	{
		string newContent = model.TextConverter.Convert(model, Start, Length) ?? "\"\"";
		return newContent.Substring(1, newContent.Length - 2);
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		changedRuns = new List<int>();
		List<byte> bytes = model.TextConverter.Convert(content, out var _);
		List<int> changedAddresses = new List<int>();
		PCSRun newRun = model.RelocateForExpansion(token, this, bytes.Count);
		if (Start == newRun.Start)
		{
			for (int i = bytes.Count; i < Length; i++)
			{
				token.ChangeData(model, Start + i, byte.MaxValue);
			}
		}
		if (token.ChangeData(model, newRun.Start, bytes))
		{
			changedAddresses.Add(newRun.Start);
		}
		changedOffsets = changedAddresses;
		return new PCSRun(model, newRun.Start, bytes.Count, newRun.PointerSources);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		return new List<AutocompleteItem>();
	}

	public bool DependsOn(string anchorName)
	{
		return false;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new PCSRun(model, Start, Length, newPointerSources);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		builder.Append(model.TextConverter.Convert(model, Start, Length, includeNewlineCharacters: true));
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, byte.MaxValue);
		}
	}
}
