using System;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class BorderEditor : ViewModelCore
{
	private readonly ChangeHistory<ModelDelta> changeHistory;

	private readonly IDataModel model;

	private readonly BlockMapViewModel blockmap;

	private readonly MapTutorialsViewModel tutorials;

	private bool showBorder;

	private CanvasPixelViewModel borderRender;

	private int width = -1;

	private int height = -1;

	public bool ShowBorderPanel
	{
		get
		{
			return showBorder;
		}
		set
		{
			Set(ref showBorder, value, "ShowBorderPanel");
		}
	}

	public IPixelViewModel BorderRender
	{
		get
		{
			if (borderRender != null)
			{
				return borderRender;
			}
			ModelArrayElement layout = blockmap.GetLayout();
			RenderBorder(layout);
			return borderRender;
		}
	}

	public bool HasBorderDimensions { get; private set; }

	public int Width
	{
		get
		{
			if (width != -1)
			{
				return width;
			}
			width = (HasBorderDimensions ? blockmap.GetLayout().GetValue("borderwidth") : 2);
			return width;
		}
		set
		{
			if (HasBorderDimensions)
			{
				int oldWidth = Width;
				if (oldWidth != value)
				{
					width = value;
					ModelArrayElement layout = blockmap.GetLayout();
					layout.SetValue("borderwidth", value);
					Resize(layout, oldWidth, Height, width, Height);
				}
			}
		}
	}

	public int Height
	{
		get
		{
			if (height != -1)
			{
				return height;
			}
			height = (HasBorderDimensions ? blockmap.GetLayout().GetValue("borderheight") : 2);
			return height;
		}
		set
		{
			if (HasBorderDimensions)
			{
				int oldHeight = Height;
				if (oldHeight != value)
				{
					height = value;
					ModelArrayElement layout = blockmap.GetLayout();
					layout.SetValue("borderheight", value);
					Resize(layout, Width, oldHeight, width, Height);
				}
			}
		}
	}

	public event EventHandler BorderChanged;

	public void ToggleBorderEditor()
	{
		ShowBorderPanel = !ShowBorderPanel;
		tutorials.Complete(Tutorial.ToolbarButton_EditBorderBlock);
	}

	private void Resize(ModelArrayElement layout, int oldWidth, int oldHeight, int newWidth, int newHeight)
	{
		int[,] existingData = new int[oldWidth, oldHeight];
		int oldStart = layout.GetAddress("borderblock");
		bool considerRepoint = oldWidth * oldHeight < newWidth * newHeight;
		ModelDelta token = changeHistory.CurrentChange;
		for (int y = 0; y < oldHeight; y++)
		{
			for (int x = 0; x < oldWidth; x++)
			{
				existingData[x, y] = model.ReadMultiByteValue(oldStart + (y * oldWidth + x) * 2, 2);
				if (considerRepoint)
				{
					model.WriteMultiByteValue(oldStart + (y * oldWidth + x) * 2, 2, token, 65535);
				}
			}
		}
		int newStart = oldStart;
		if (considerRepoint)
		{
			IFormattedRun run = model.GetNextRun(oldStart);
			run = model.RelocateForExpansion(token, run, newWidth * newHeight * 2);
			newStart = run.Start;
		}
		for (int i = 0; i < newHeight; i++)
		{
			for (int j = 0; j < newWidth; j++)
			{
				model.WriteMultiByteValue(newStart + (i * newWidth + j) * 2, 2, token, (j < existingData.GetLength(0) && i < existingData.GetLength(1)) ? existingData[j, i] : 0);
			}
		}
		RenderBorder(layout);
		NotifyPropertyChanged("BorderRender");
		BorderChanged.Raise(this);
	}

	public BorderEditor(BlockMapViewModel blockmap, MapTutorialsViewModel tutorials)
	{
		this.blockmap = blockmap;
		this.tutorials = tutorials;
		model = blockmap.ViewPort.Model;
		changeHistory = blockmap.ViewPort.ChangeHistory;
		ModelArrayElement layout = blockmap.GetLayout();
		if (layout != null)
		{
			HasBorderDimensions = layout.HasField("borderwidth") && layout.HasField("borderheight");
		}
	}

	public void Draw(int blockIndex, double x, double y)
	{
		if (blockIndex >= 0 && blockIndex < blockmap.BlockRenders.Count)
		{
			int xx = (int)(x / 16.0);
			int yy = (int)(y / 16.0);
			ModelArrayElement layout = blockmap.GetLayout();
			int width = Width;
			int address = layout.GetAddress("borderblock");
			address += (yy * width + xx) * 2;
			int existingValue = model.ReadMultiByteValue(address, 2);
			if (blockIndex != existingValue)
			{
				model.WriteMultiByteValue(address, 2, changeHistory.CurrentChange, blockIndex);
				RenderBorder(layout);
				NotifyPropertyChanged("BorderRender");
				BorderChanged.Raise(this);
			}
		}
	}

	public void Draw(int[,] tiles, double x, double y)
	{
		int xx = (int)(x / 16.0);
		int yy = (int)(y / 16.0);
		ModelArrayElement layout = blockmap.GetLayout();
		int num = Width;
		int num2 = Height;
		int width = num;
		int height = num2;
		int startAddress = layout.GetAddress("borderblock");
		bool redraw = false;
		for (int dx = 0; dx < tiles.GetLength(0); dx++)
		{
			for (int dy = 0; dy < tiles.GetLength(1); dy++)
			{
				if (yy + dy < height && xx + dx < width)
				{
					int address = startAddress + ((yy + dy) * width + xx + dx) * 2;
					int existingValue = model.ReadMultiByteValue(address, 2);
					if (tiles[dx, dy] != existingValue)
					{
						model.WriteMultiByteValue(address, 2, changeHistory.CurrentChange, tiles[dx, dy]);
						redraw = true;
					}
				}
			}
		}
		if (redraw)
		{
			RenderBorder(layout);
			NotifyPropertyChanged("BorderRender");
			BorderChanged.Raise(this);
		}
	}

	public int GetBlock(double x, double y)
	{
		int xx = (int)(x / 16.0);
		int yy = (int)(y / 16.0);
		ModelArrayElement layout = blockmap.GetLayout();
		int width = Width;
		int address = layout.GetAddress("borderblock");
		address += (yy * width + xx) * 2;
		return model.ReadMultiByteValue(address, 2) & 0x3FF;
	}

	private void RenderBorder(ModelArrayElement layout)
	{
		if (layout == null)
		{
			return;
		}
		int width = Width;
		int height = Height;
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width * 16, height * 16)
		{
			SpriteScale = 3.0
		};
		int borderStart = layout.GetAddress("borderblock");
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int index = model.ReadMultiByteValue(borderStart + (y * width + x) * 2, 2) & 0x3FF;
				if (index < blockmap.BlockRenders.Count)
				{
					canvas.Draw(blockmap.BlockRenders[index], x * 16, y * 16);
				}
			}
		}
		if (borderRender == null || borderRender.PixelWidth != canvas.PixelWidth || borderRender.PixelHeight != canvas.PixelHeight)
		{
			borderRender = canvas;
		}
		else
		{
			borderRender.Draw(canvas, 0, 0);
		}
	}
}
