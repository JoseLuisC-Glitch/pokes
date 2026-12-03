using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

/// <summary>
/// Used for locations where the format is unknown, or the data is unused.
/// Basically everything is 'None' unless we have special information about it.
/// </summary>
public class None : IDataFormat, IEquatable<IDataFormat>
{
	public static None Instance { get; } = new None
	{
		IsSearchResult = false
	};

	public static None ResultInstance { get; } = new None
	{
		IsSearchResult = true
	};

	public bool IsSearchResult { get; private set; }

	private None()
	{
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}

	public bool Equals(IDataFormat format)
	{
		return format is None;
	}
}
