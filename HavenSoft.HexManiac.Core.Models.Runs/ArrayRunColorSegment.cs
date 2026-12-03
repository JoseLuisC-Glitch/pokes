using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunColorSegment : ArrayRunElementSegment
{
	public override string SerializeFormat => base.SerializeFormat + "|c";

	public ArrayRunColorSegment(string name)
		: base(name, ElementContentType.Integer, 2)
	{
	}

	public override string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		return UncompressedPaletteColor.Convert(PaletteRun.FlipColorChannels((short)rawData.ReadMultiByteValue(offset, Length)));
	}
}
