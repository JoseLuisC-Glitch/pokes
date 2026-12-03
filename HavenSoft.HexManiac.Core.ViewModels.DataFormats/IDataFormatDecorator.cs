using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public interface IDataFormatDecorator : IDataFormat, IEquatable<IDataFormat>
{
	IDataFormat OriginalFormat { get; }
}
