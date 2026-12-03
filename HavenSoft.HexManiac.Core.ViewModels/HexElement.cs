using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class HexElement
{
	public static readonly HexElement Undefined = new HexElement(0, edited: false, HavenSoft.HexManiac.Core.ViewModels.DataFormats.Undefined.Instance);

	public byte Value { get; }

	public bool Edited { get; }

	public IDataFormat Format { get; }

	public HexElement(byte value, bool edited, IDataFormat format)
	{
		byte b = value;
		bool flag = edited;
		Value = b;
		Edited = flag;
		Format = format;
	}

	public HexElement(HexElement source, IDataFormat newFormat)
	{
		byte value = source.Value;
		bool edited = source.Edited;
		Value = value;
		Edited = edited;
		Format = newFormat;
	}
}
