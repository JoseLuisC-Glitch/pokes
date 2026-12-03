using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class VisualComboOption : ComboOption, IPixelViewModel, INotifyPropertyChanged
{
	public short Transparent => -1;

	public int PixelWidth { get; private set; }

	public int PixelHeight { get; private set; }

	public short[] PixelData { get; private set; }

	public double SpriteScale { get; init; } = 1.0;

	public override bool DisplayAsText => false;

	public bool DisplayIndex { get; private set; }

	private VisualComboOption(string text, int index)
		: base(text, index)
	{
		PixelData = new short[0];
	}

	public static VisualComboOption CreateFromSprite(string text, short[] pixelData, int width, int index, double scale = 1.0, bool displayIndex = false)
	{
		return new VisualComboOption(text, index)
		{
			PixelData = pixelData,
			PixelWidth = width,
			PixelHeight = pixelData.Length / width,
			DisplayIndex = displayIndex,
			SpriteScale = scale
		};
	}
}
