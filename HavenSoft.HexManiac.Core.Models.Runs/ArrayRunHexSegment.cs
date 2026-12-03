using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunHexSegment : ArrayRunElementSegment
{
	public override string SerializeFormat => base.SerializeFormat + "|h";

	public ArrayRunHexSegment(string name, int length)
		: base(name, ElementContentType.Integer, length)
	{
	}

	public override string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		string hexLength = "X" + Length * 2;
		return rawData.ReadMultiByteValue(offset, Length).ToString(hexLength);
	}

	public override bool Write(IReadOnlyList<ArrayRunElementSegment> parentSegments, IDataModel model, ModelDelta token, int start, ref string data)
	{
		if (data.StartsWith("(") && data.EndsWith(")"))
		{
			data = data.Substring(1, data.Length - 2);
		}
		string remainder = string.Empty;
		if (Type != ElementContentType.PCS)
		{
			List<string> tokens = TableStreamRun.Tokenize(data);
			remainder = ", ".Join(tokens.Skip(1));
			data = ((tokens.Count > 0) ? tokens[0] : string.Empty);
		}
		data = data.Trim();
		if (data.StartsWith("0x"))
		{
			data = data.Substring(2);
		}
		if (!int.TryParse(data, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var intValue))
		{
			intValue = 0;
		}
		data = remainder;
		return model.WriteMultiByteValue(start, Length, token, intValue);
	}
}
