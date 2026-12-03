using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

/// <summary>
/// Used for locations where there is no data.
/// As in the location is out of range of the file.
/// </summary>
public class Undefined : IDataFormat, IEquatable<IDataFormat>
{
	public static Undefined Instance { get; } = new Undefined();

	private Undefined()
	{
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}

	public bool Equals(IDataFormat format)
	{
		return format is Undefined;
	}
}
