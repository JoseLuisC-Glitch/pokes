using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public interface IDataFormatInstance : IDataFormat, IEquatable<IDataFormat>
{
	int Source { get; }

	int Position { get; }

	int Length { get; }
}
