using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class ErrorPCS : IDataFormatStreamInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public string FullString { get; }

	public byte ThisValue { get; }

	public ErrorPCS(int source, int position, string full, byte value)
	{
		byte b = value;
		Source = source;
		Position = position;
		FullString = full;
		ThisValue = b;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is EscapedPCS pcs))
		{
			return false;
		}
		if (pcs.Source == Source && pcs.Position == Position && pcs.FullString == FullString)
		{
			return pcs.ThisValue == ThisValue;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
