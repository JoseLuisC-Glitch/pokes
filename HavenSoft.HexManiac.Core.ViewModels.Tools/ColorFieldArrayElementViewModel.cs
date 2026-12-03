using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ColorFieldArrayElementViewModel : FieldArrayElementViewModel
{
	private short color;

	public short Color
	{
		get
		{
			return color;
		}
		set
		{
			Set(ref color, value, HandleColorChange, "Color");
		}
	}

	public ColorFieldArrayElementViewModel(ViewPort viewPort, string name, int start)
		: base(viewPort, name, start, 2, ColorFieldStrategy.Instance)
	{
		Color = PaletteRun.FlipColorChannels((short)viewPort.Model.ReadMultiByteValue(start, 2));
	}

	protected override bool TryCopy(FieldArrayElementViewModel other)
	{
		if (!(other is ColorFieldArrayElementViewModel field))
		{
			return false;
		}
		Set(ref color, field.color, "Color");
		return true;
	}

	private void HandleColorChange(short oldValue)
	{
		Content = UncompressedPaletteColor.Convert(Color);
	}
}
