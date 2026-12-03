using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public interface IDataFormat : IEquatable<IDataFormat>
{
	void Visit(IDataFormatVisitor visitor, byte data);
}
