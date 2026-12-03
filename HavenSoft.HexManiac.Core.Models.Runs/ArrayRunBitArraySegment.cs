using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunBitArraySegment : ArrayRunElementSegment, IHasOptions
{
	public string SourceArrayName { get; }

	public override string SerializeFormat => Name + BitArray.SharedFormatString + SourceArrayName;

	public ArrayRunBitArraySegment(string name, int length, string bitSourceName)
		: base(name, ElementContentType.BitArray, length)
	{
		SourceArrayName = bitSourceName;
	}

	public override string ToText(IDataModel rawData, int offset, int depth)
	{
		StringBuilder result = new StringBuilder("-");
		IReadOnlyList<string> options = rawData.GetBitOptions(SourceArrayName);
		int highestByteSet = Length - 1;
		while (rawData[offset + highestByteSet] == 0 && highestByteSet > 0)
		{
			highestByteSet--;
		}
		int highestBitSet = (int)Math.Log((int)rawData[offset + highestByteSet], 2.0);
		bool unknownBitsAreSet = options == null || highestByteSet * 8 + highestBitSet >= options.Count;
		for (int i = 0; i < Length; i++)
		{
			byte bits = rawData[offset + i];
			if (unknownBitsAreSet)
			{
				result.Append(bits.ToString("X2"));
				continue;
			}
			int optionOffset = i << 3;
			for (int j = 0; j < 8; j++)
			{
				if ((bits & (1 << j)) != 0)
				{
					result.Append(" ");
					result.Append(options[optionOffset + j]);
				}
			}
		}
		result.Append(" ");
		if (options != null)
		{
			result.Append("/");
		}
		return result.ToString();
	}

	public override bool Write(IReadOnlyList<ArrayRunElementSegment> parentSegments, IDataModel model, ModelDelta token, int start, ref string data)
	{
		bool anyChanges = false;
		for (int i = 0; i < Length && i * 2 + 1 < data.Length; i++)
		{
			if (!byte.TryParse(data.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var value))
			{
				value = 0;
			}
			anyChanges |= token.ChangeData(model, start + i, value);
		}
		data = string.Empty;
		return anyChanges;
	}

	public IReadOnlyList<string> GetOptions(IDataModel model)
	{
		return ModelCacheScope.GetCache(model).GetBitOptions(SourceArrayName);
	}
}
