namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunSignedSegment : ArrayRunElementSegment
{
	public override string SerializeFormat => base.SerializeFormat + "|z";

	public ArrayRunSignedSegment(string name, int length)
		: base(name, ElementContentType.Integer, length)
	{
	}

	public override string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		return ReadValue(rawData, offset).ToString();
	}

	public int ReadValue(IDataModel model, int offset)
	{
		int value = model.ReadMultiByteValue(offset, Length);
		if (Length == 1)
		{
			return (sbyte)value;
		}
		if (Length == 2)
		{
			return (short)value;
		}
		return value;
	}
}
