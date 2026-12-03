using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class TilesetAnimationFrame : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private readonly IPixelViewModel image;

	private double spriteScale = 2.0;

	public TilesetAnimationItem Owner { get; }

	public DoorItem Door { get; init; }

	public int Index { get; }

	public string Label => $"Frame {Index + 1}";

	public short Transparent => image.Transparent;

	public int PixelWidth => image.PixelWidth;

	public int PixelHeight => image.PixelHeight;

	public short[] PixelData => image.PixelData;

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value, "SpriteScale");
		}
	}

	public TilesetAnimationFrame(TilesetAnimationItem owner, int index, IPixelViewModel image)
	{
		Owner = owner;
		Index = index;
		this.image = image;
	}
}
