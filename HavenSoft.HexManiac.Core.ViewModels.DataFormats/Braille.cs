using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Braille : IDataFormatStreamInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public char ThisCharacter { get; }

	public Braille(int source, int position, char value)
	{
		char c = value;
		Source = source;
		Position = position;
		ThisCharacter = c;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is Braille braille))
		{
			return false;
		}
		if (braille.Source == Source && braille.Position == Position)
		{
			return braille.ThisCharacter == ThisCharacter;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
