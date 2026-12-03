using System;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class WordRun : BaseRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	public string SourceArrayName { get; }

	public override int Length { get; }

	public int ValueOffset { get; }

	public int MultOffset { get; }

	public string Note { get; }

	public override string FormatString => Length switch
	{
		4 => "::", 
		2 => ":", 
		_ => ".", 
	};

	public WordRun(int start, string name, int length, int valueOffset, int multOffset, string note = null, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		SourceArrayName = name;
		Length = length;
		ValueOffset = valueOffset;
		MultOffset = multOffset;
		Note = note;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		if (IsMatchedWord(data))
		{
			return new MatchedWord(Start, index - Start, "::" + SourceArrayName);
		}
		if (Length != 4 && Length != 2)
		{
			return new Integer(Start, 0, data[index], 1);
		}
		return new Integer(Start, index - Start, data.ReadMultiByteValue(Start, Length), Length);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new WordRun(Start, SourceArrayName, Length, ValueOffset, MultOffset, Note, newPointerSources);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		if (IsMatchedWord(model))
		{
			builder.Append(FormatString + SourceArrayName);
			return;
		}
		if (Length == 4 || Length == 2 || Length == 1)
		{
			string offset = string.Empty;
			if (MultOffset != 1)
			{
				offset = offset + "*" + MultOffset;
			}
			if (ValueOffset > 0)
			{
				offset = offset + "+" + ValueOffset;
			}
			if (ValueOffset < 0)
			{
				offset = offset + "-" + ValueOffset;
			}
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 4, builder);
			handler.AppendFormatted(FormatString);
			handler.AppendFormatted(SourceArrayName);
			handler.AppendFormatted(offset);
			handler.AppendLiteral("=");
			handler.AppendFormatted(model[start]);
			handler.AppendLiteral(" ");
			builder.Append(ref handler);
			return;
		}
		throw new NotImplementedException();
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
	}

	public int Read(IDataModel model)
	{
		return (model.ReadMultiByteValue(Start, Length) - ValueOffset) / MultOffset;
	}

	private bool IsMatchedWord(IDataModel model)
	{
		if (Length == 4)
		{
			return model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, SourceArrayName) != -134217728;
		}
		return false;
	}
}
