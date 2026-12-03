using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Anchor : IDataFormatDecorator, IDataFormat, IEquatable<IDataFormat>
{
	public IDataFormat OriginalFormat { get; }

	public string Name { get; }

	public string Format { get; }

	public IReadOnlyList<int> Sources { get; }

	public Anchor(IDataFormat original, string name, string format, IReadOnlyList<int> sources)
	{
		OriginalFormat = original;
		Name = name;
		Format = format;
		Sources = sources;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is Anchor anchor))
		{
			return false;
		}
		if (anchor.Name == Name && anchor.Format == Format && anchor.Sources.SequenceEqual(Sources))
		{
			return anchor.OriginalFormat.Equals(OriginalFormat);
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
