using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class EggItem : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public string ItemName { get; }

	public int Length => 2;

	public EggItem(int source, int position, string name)
	{
		Source = source;
		Position = position;
		ItemName = name;
	}

	public bool Equals(IDataFormat other)
	{
		if (other is EggItem that)
		{
			if (that.ItemName == ItemName)
			{
				return that.Source == Source;
			}
			return false;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
