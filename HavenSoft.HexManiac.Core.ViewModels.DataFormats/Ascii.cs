using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Ascii : IDataFormatStreamInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public string ThisCharacter { get; }

	public Ascii(int source, int position, string value)
	{
		Source = source;
		Position = position;
		ThisCharacter = value;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is Ascii ascii))
		{
			return false;
		}
		if (ascii.Source == Source && ascii.Position == Position)
		{
			return ascii.ThisCharacter == ThisCharacter;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
