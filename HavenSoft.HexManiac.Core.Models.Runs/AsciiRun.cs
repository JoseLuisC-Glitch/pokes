using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class AsciiRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload
{
	public const char StreamDelimeter = '`';

	public static readonly string SharedFormatString = "`asc`";

	private readonly IDataModel model;

	public override int Length { get; }

	public override string FormatString => "`asc`" + Length;

	public IReadOnlyList<IPixelViewModel> Visualizations
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public ITextPreProcessor PreFormatter { get; }

	public AsciiRun(IDataModel model, int start, int length, SortedSpan<int> pointerSources = null)
		: base(start, pointerSources)
	{
		int num = length.LimitToRange(1, 1000);
		this.model = model;
		Length = num;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return new Ascii(Start, index - Start, ((char)data[index]).ToString());
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new AsciiRun(model, Start, Length, newPointerSources);
	}

	public string SerializeRun()
	{
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < Length; i++)
		{
			builder.Append((char)model[Start + i]);
		}
		return builder.ToString();
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		for (int i = 0; i < Length; i++)
		{
			if (i < content.Length)
			{
				token.ChangeData(model, Start + i, (byte)content[i]);
			}
			else
			{
				token.ChangeData(model, Start + i, 0);
			}
		}
		changedOffsets = new List<int>();
		changedRuns = new List<int>();
		return this;
	}

	public bool DependsOn(string anchorName)
	{
		return false;
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		return null;
	}
}
