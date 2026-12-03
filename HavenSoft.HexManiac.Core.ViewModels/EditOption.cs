using System.Collections.Generic;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class EditOption : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private readonly IDataModel model;

	public short Transparent => -1;

	public int PixelWidth { get; }

	public int PixelHeight { get; }

	public int SpritePointer { get; }

	public int PalettePointer { get; }

	public short[] PixelData { get; private set; }

	public double SpriteScale
	{
		get
		{
			if (PixelWidth <= 240 && PixelHeight <= 160)
			{
				return 1.0;
			}
			return 0.5;
		}
	}

	public EditOption(IDataModel model, int spritePointer, int palettePointer)
	{
		this.model = model;
		SpritePointer = spritePointer;
		PalettePointer = palettePointer;
		int spriteAddress = model.ReadPointer(spritePointer);
		if (model.GetNextRun(spriteAddress) is ISpriteRun sprite)
		{
			PixelWidth = sprite.SpriteFormat.TileWidth * 8;
			PixelHeight = sprite.SpriteFormat.TileHeight * 8;
		}
		else
		{
			PixelData = new short[0];
		}
		Refresh();
	}

	public void Refresh()
	{
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (model.GetNextRun(spriteAddress) is ISpriteRun sprite)
		{
			(IReadOnlyList<short> colors, int pages, int initialBlankPages) tuple = ImageEditorViewModel.ReadPalette(model, PalettePointer, sprite.SpriteFormat.BitsPerPixel);
			IReadOnlyList<short> colors = tuple.colors;
			int initialBlankPages = tuple.initialBlankPages;
			int[,] pixels = sprite.GetPixels(model, 0, -1);
			PixelData = SpriteTool.Render(pixels, colors, initialBlankPages, 0);
			NotifyPropertyChanged("PixelData");
		}
	}
}
