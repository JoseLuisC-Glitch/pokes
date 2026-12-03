using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class EndCodeStreamStrategy : IStreamEndStrategy
{
	private readonly IDataModel model;

	public IReadOnlyList<byte> EndCode { get; }

	public int ExtraLength => EndCode.Count;

	public EndCodeStreamStrategy(IDataModel model, string endToken)
	{
		this.model = model;
		string hex = "0123456789ABCDEFabcdef";
		List<byte> endCode = new List<byte>();
		while (endToken.Length > 0)
		{
			endCode.Add((byte)(hex.IndexOf(endToken[0]) * 16 + hex.IndexOf(endToken[1])));
			endToken = endToken.Substring(2);
		}
		EndCode = endCode;
	}

	public int GetCount(TableStreamRun table, int start, int elementLength, IReadOnlyList<int> pointerSources)
	{
		if (start < 0)
		{
			return 0;
		}
		int length = 0;
		while (true)
		{
			bool match = true;
			for (int j = 0; (j < EndCode.Count) & match; j++)
			{
				if (model.Count <= start + j)
				{
					return 0;
				}
				if (model[start + j] != EndCode[j])
				{
					match = false;
				}
			}
			if (match)
			{
				break;
			}
			length++;
			start += elementLength;
		}
		return length;
	}

	public TableStreamRun Append(TableStreamRun run, ModelDelta token, int length)
	{
		int naturalLength = run.Length - EndCode.Count;
		TableStreamRun newRun = model.RelocateForExpansion(token, run, naturalLength + length * run.ElementLength + EndCode.Count);
		if (naturalLength == 0)
		{
			for (int i = 0; i < run.ElementLength * length; i++)
			{
				token.ChangeData(model, newRun.Start + naturalLength + i, 0);
			}
		}
		else
		{
			for (int j = 0; j < run.ElementLength * length; j++)
			{
				token.ChangeData(model, newRun.Start + naturalLength + j, model[newRun.Start + naturalLength + j - run.ElementLength]);
			}
		}
		for (int k = naturalLength + length * run.ElementLength; k < naturalLength; k++)
		{
			if (model[newRun.Start + k] != byte.MaxValue)
			{
				token.ChangeData(model, newRun.Start + k, byte.MaxValue);
			}
		}
		for (int l = 0; l < EndCode.Count; l++)
		{
			if (length >= 0)
			{
				break;
			}
			token.ChangeData(model, newRun.Start + naturalLength + l, byte.MaxValue);
		}
		for (int m = 0; m < EndCode.Count; m++)
		{
			token.ChangeData(model, newRun.Start + naturalLength + length * run.ElementLength + m, EndCode[m]);
		}
		return new TableStreamRun(model, newRun.Start, run.PointerSources, run.FormatString, run.ElementContent, this, run.ElementCount + length);
	}
}
