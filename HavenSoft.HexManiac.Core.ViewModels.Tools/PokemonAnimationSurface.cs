using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// The picture of the preview. The player only swaps which pictures' pixels it points at, so a tick costs no allocation:
/// <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.PokemonAnimationSurface.Show(HavenSoft.HexManiac.Core.ViewModels.Images.IPixelViewModel)" /> changes <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.PokemonAnimationSurface.PixelData" /> and raises one cached notification.
/// </summary>
public class PokemonAnimationSurface : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private static readonly PropertyChangedEventArgs PixelDataChanged = new PropertyChangedEventArgs("PixelData");

	private IPixelViewModel current;

	public short Transparent => -1;

	public int PixelWidth { get; private set; } = 96;

	public int PixelHeight { get; private set; } = 96;

	public short[] PixelData { get; private set; } = new short[9216];

	public double SpriteScale => 1.0;

	public IPixelViewModel Current => current;

	public void Show(IPixelViewModel frame)
	{
		if (frame == current)
		{
			return;
		}
		current = frame;
		if (frame != null)
		{
			bool num = frame.PixelWidth != PixelWidth || frame.PixelHeight != PixelHeight;
			PixelWidth = frame.PixelWidth;
			PixelHeight = frame.PixelHeight;
			PixelData = frame.PixelData;
			if (num)
			{
				NotifyPropertyChanged("PixelWidth");
				NotifyPropertyChanged("PixelHeight");
			}
			NotifyPropertyChanged(PixelDataChanged);
		}
	}
}
