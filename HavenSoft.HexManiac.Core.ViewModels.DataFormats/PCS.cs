using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class PCS : IDataFormatStreamInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public string FullString { get; }

	public string ThisCharacter { get; }

	public PCS(int source, int position, string full, string character)
	{
		Source = source;
		Position = position;
		FullString = full;
		ThisCharacter = character;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is PCS pcs))
		{
			return false;
		}
		if (pcs.Source == Source && pcs.Position == Position && pcs.FullString == FullString)
		{
			return pcs.ThisCharacter == ThisCharacter;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
