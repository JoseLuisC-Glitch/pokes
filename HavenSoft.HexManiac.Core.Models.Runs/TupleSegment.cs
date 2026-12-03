using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class TupleSegment
{
	public string Name { get; }

	public string SourceName { get; }

	public string Format
	{
		get
		{
			StringBuilder format = new StringBuilder("|");
			format.Append(Name);
			for (int remainingWidth = BitWidth; remainingWidth >= 2; remainingWidth -= 2)
			{
				format.Append(":");
			}
			if (BitWidth % 2 == 1)
			{
				format.Append('.');
			}
			if (!string.IsNullOrEmpty(SourceName))
			{
				format.Append(SourceName);
			}
			return format.ToString();
		}
	}

	public int BitWidth { get; }

	public TupleSegment(string name, int width, string sourceName = null)
	{
		Name = name;
		BitWidth = width;
		SourceName = sourceName;
	}

	public int Read(IDataModel model, int start, int bitOffset)
	{
		int requiredByteLength;
		for (requiredByteLength = (bitOffset + BitWidth + 7) / 8; requiredByteLength > 4; requiredByteLength -= 4)
		{
			start += 4;
			bitOffset -= 32;
		}
		return (model.ReadMultiByteValue(start, requiredByteLength) >> bitOffset) & ((1 << BitWidth) - 1);
	}

	public bool Write(IDataModel model, ModelDelta token, int start, int bitOffset, int value)
	{
		int requiredByteLength;
		for (requiredByteLength = (bitOffset + BitWidth + 7) / 8; requiredByteLength > 4; requiredByteLength -= 4)
		{
			start += 4;
			bitOffset -= 32;
		}
		int bitArray = model.ReadMultiByteValue(start, requiredByteLength);
		int mask = (1 << BitWidth) - 1;
		value &= mask;
		bitArray &= ~(mask << bitOffset);
		bitArray |= value << bitOffset;
		return model.WriteMultiByteValue(start, requiredByteLength, token, bitArray);
	}
}
