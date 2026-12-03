using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public interface IDataFormatStreamInstance : IDataFormat, IEquatable<IDataFormat>
{
	int Source { get; }

	int Position { get; }
}
