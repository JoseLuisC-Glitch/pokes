using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class EggSection : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Length => 2;

	public string SectionName { get; }

	public EggSection(int source, int position, string name)
	{
		Source = source;
		Position = position;
		SectionName = name;
	}

	public bool Equals(IDataFormat other)
	{
		if (other is EggSection that)
		{
			if (that.SectionName == SectionName && that.Source == Source)
			{
				return that.Length == Length;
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
