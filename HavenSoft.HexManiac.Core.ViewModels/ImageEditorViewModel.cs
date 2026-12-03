using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class ImageEditorViewModel : ViewModelCore, ITabContent, INotifyPropertyChanged, IPixelViewModel, IRaiseMessageTab
{
	private interface IImageToolStrategy
	{
		void ToolDown(Point screenPosition, bool altBehavior);

		void ToolHover(Point screenPosition);

		void ToolDrag(Point screenPosition);

		void ToolUp(Point screenPosition);
	}

	private class DrawTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		private Point drawPoint;

		private int drawWidth;

		private int drawHeight;

		public DrawTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point point, bool altBehavior)
		{
			ToolDrag(point);
		}

		public void ToolDrag(Point point)
		{
			SelectableColor element = parent.Palette.Elements.FirstOrDefault((SelectableColor sc) => sc.Selected) ?? parent.Palette.Elements[0];
			point = parent.ToSpriteSpace(point);
			bool validHoverLocation = parent.WithinImage(point);
			bool spriteOnlyExpects16Colors = parent.SpriteOnlyExpects16Colors();
			if (validHoverLocation)
			{
				int initialBlankPages = parent.ReadPalette().initialBlankPages;
				if (parent.CanEditTilePalettes)
				{
					int hoverTilesPalette = parent.TilePalettes[point.Y / 8 * parent.TileWidth + point.X / 8];
					validHoverLocation = initialBlankPages + parent.PalettePage == hoverTilesPalette;
					validHoverLocation &= parent.palettePage >= 0;
				}
			}
			if (validHoverLocation)
			{
				int[,] tile = parent.eyeDropperStrategy.Tile;
				if (tile == null || !parent.BlockPreview.Enabled)
				{
					drawWidth = (drawHeight = parent.CursorSize);
					tile = new int[drawWidth, drawHeight];
					int colorIndex = parent.ColorIndex(element.Index);
					if (spriteOnlyExpects16Colors)
					{
						colorIndex = element.Index;
					}
					for (int x = 0; x < drawWidth; x++)
					{
						for (int y = 0; y < drawHeight; y++)
						{
							tile[x, y] = colorIndex;
						}
					}
				}
				else
				{
					drawWidth = tile.GetLength(0);
					drawHeight = tile.GetLength(1);
				}
				drawPoint = new Point(point.X - point.X % drawWidth, point.Y - point.Y % drawHeight);
				int pageChange = (int)Math.Floor((float)parent.PaletteIndex(tile[0, 0]) / (float)parent.Palette.Elements.Count);
				if (!spriteOnlyExpects16Colors && drawWidth == 8 && drawHeight == 8 && pageChange != 0)
				{
					parent.PalettePage += pageChange;
					pageChange = 0;
				}
				if ((pageChange == 0) | spriteOnlyExpects16Colors)
				{
					for (int x2 = 0; x2 < drawWidth; x2++)
					{
						for (int y2 = 0; y2 < drawHeight; y2++)
						{
							int num = drawPoint.X + x2;
							int num2 = drawPoint.Y + y2;
							int xx = num;
							int yy = num2;
							int paletteIndex = parent.PaletteIndex(tile[x2, y2]);
							if (spriteOnlyExpects16Colors)
							{
								paletteIndex = tile[x2, y2];
							}
							if (xx < parent.PixelWidth && yy < parent.PixelHeight)
							{
								paletteIndex %= parent.Palette.Elements.Count;
								parent.PixelData[parent.PixelIndex(xx, yy)] = parent.Palette.Elements[paletteIndex].Color;
								parent.pixels[xx, yy] = tile[x2, y2];
							}
						}
					}
					parent.NotifyPropertyChanged("PixelData");
				}
			}
			RaiseRefreshSelection();
		}

		public void ToolHover(Point point)
		{
			point = parent.ToSpriteSpace(point);
			bool validHoverLocation = parent.WithinImage(point);
			if (validHoverLocation && parent.CanEditTilePalettes && parent.model.GetNextRun(parent.model.ReadPointer(parent.PalettePointer)) is IPaletteRun palRun)
			{
				int hoverTilesPalette = parent.TilePalettes[point.Y / 8 * parent.TileWidth + point.X / 8];
				validHoverLocation = parent.CursorSize == 8 || palRun.PaletteFormat.InitialBlankPages + parent.PalettePage == hoverTilesPalette;
			}
			if (validHoverLocation)
			{
				int[,] tile = parent.eyeDropperStrategy.Tile;
				if (tile == null || !parent.BlockPreview.Enabled)
				{
					drawWidth = (drawHeight = Math.Max(parent.CursorSize, 1));
				}
				else
				{
					drawWidth = tile.GetLength(0);
					drawHeight = tile.GetLength(1);
				}
				drawPoint = new Point(point.X - point.X % drawWidth, point.Y - point.Y % drawHeight);
			}
			else
			{
				drawPoint = default;
				drawWidth = (drawHeight = 0);
			}
			RaiseRefreshSelection();
		}

		public void ToolUp(Point screenPosition)
		{
			parent.UpdateSpriteModel();
		}

		private void RaiseRefreshSelection()
		{
			Point[] selectionPoints = new Point[drawWidth * drawHeight];
			for (int x = 0; x < drawWidth; x++)
			{
				for (int y = 0; y < drawHeight; y++)
				{
					selectionPoints[y * drawWidth + x] = drawPoint + new Point(x, y);
				}
			}
			parent.RaiseRefreshSelection(selectionPoints);
		}
	}

	private class SelectionTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		private Point selectionStart;

		private int selectionWidth;

		private int selectionHeight;

		private bool[,] underMask;

		private int[,] underPixels;

		public bool HasSelection => underPixels != null;

		public (Point start, int width, int height) Region => (start: selectionStart, width: selectionWidth, height: selectionHeight);

		public SelectionTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point point, bool altBehavior)
		{
			Point hoverPoint = parent.ToSpriteSpace(point);
			if (hoverPoint.X < 0)
			{
				hoverPoint = new Point(0, hoverPoint.Y);
			}
			if (hoverPoint.Y < 0)
			{
				hoverPoint = new Point(hoverPoint.X, 0);
			}
			if (hoverPoint.X >= parent.PixelWidth)
			{
				hoverPoint = new Point(parent.PixelWidth - 1, hoverPoint.Y);
			}
			if (hoverPoint.Y >= parent.PixelHeight)
			{
				hoverPoint = new Point(hoverPoint.X, parent.PixelHeight - 1);
			}
			if (selectionStart.X > hoverPoint.X || selectionStart.Y > hoverPoint.Y || selectionStart.X + selectionWidth <= hoverPoint.X || selectionStart.Y + selectionHeight <= hoverPoint.Y)
			{
				underPixels = null;
				selectionStart = hoverPoint;
				selectionWidth = (selectionHeight = 0);
			}
			else
			{
				if (!altBehavior)
				{
					return;
				}
				for (int x = 0; x < selectionWidth; x++)
				{
					for (int y = 0; y < selectionHeight; y++)
					{
						int num = selectionStart.X + x;
						int num2 = selectionStart.Y + y;
						int xx = num;
						int yy = num2;
						underPixels[x, y] = parent.pixels[xx, yy];
					}
				}
			}
		}

		public void ToolDrag(Point point)
		{
			if (underPixels != null)
			{
				Point previousPoint = parent.ToSpriteSpace(parent.interactionStart);
				Point currentPoint = parent.ToSpriteSpace(point);
				if (previousPoint == currentPoint)
				{
					return;
				}
				(IReadOnlyList<short>, int, int) palRun = parent.ReadPalette();
				int maxReasonablePage = palRun.Item2 + palRun.Item3;
				Point delta = currentPoint - previousPoint;
				int num = -selectionStart.X;
				int num2 = -selectionStart.Y;
				int minX = num;
				int minY = num2;
				num = parent.PixelWidth - selectionWidth - selectionStart.X;
				int num3 = parent.PixelHeight - selectionHeight - selectionStart.Y;
				int maxX = num;
				int maxY = num3;
				if (minX > maxX)
				{
					int num4 = maxX;
					num = minX;
					minX = num4;
					maxX = num;
				}
				if (minY > maxY)
				{
					int num5 = maxY;
					num = minY;
					minY = num5;
					maxY = num;
				}
				delta = new Point(delta.X.LimitToRange(minX, maxX), delta.Y.LimitToRange(minY, maxY));
				if (parent.CanEditTilePalettes)
				{
					for (int x = 0; x < selectionWidth; x += 8)
					{
						int tileX = (selectionStart.X + delta.X + x) / 8;
						for (int y = 0; y < selectionHeight; y += 8)
						{
							int tileY = (selectionStart.Y + delta.Y + y) / 8;
							if (parent.TilePalettes[tileY * parent.TileWidth + tileX] >= maxReasonablePage)
							{
								return;
							}
						}
					}
				}
				SwapUnderPixelsWithCurrentPixels();
				selectionStart += delta;
				SwapUnderPixelsWithCurrentPixels();
				parent.NotifyPropertyChanged("PixelData");
				parent.interactionStart = point;
			}
			else
			{
				point = parent.ToSpriteSpace(point);
				if (parent.WithinImage(point))
				{
					selectionWidth = point.X - selectionStart.X;
					selectionHeight = point.Y - selectionStart.Y;
				}
			}
			RaiseRefreshSelection();
		}

		public void ToolHover(Point screenPosition)
		{
		}

		public void ToolUp(Point point)
		{
			PaletteCache cache = new PaletteCache(parent);
			if (underPixels != null)
			{
				parent.UpdateSpriteModel();
			}
			else
			{
				(selectionStart, selectionWidth, selectionHeight) = BuildRect(selectionStart, selectionWidth, selectionHeight, 1);
				if (selectionWidth > 1 || selectionHeight > 1)
				{
					underPixels = new int[selectionWidth, selectionHeight];
					underMask = new bool[selectionWidth, selectionHeight];
					for (int x = 0; x < selectionWidth; x++)
					{
						for (int y = 0; y < selectionHeight; y++)
						{
							int num = selectionStart.X + x;
							int num2 = selectionStart.Y + y;
							int xx = num;
							int yy = num2;
							underMask[x, y] = parent.pixels[xx, yy] != cache.InitialBlankPages * 16;
						}
					}
				}
				else
				{
					selectionWidth = (selectionHeight = 0);
				}
				parent.flipHorizontalCommand.RaiseCanExecuteChanged();
				parent.flipVerticalCommand.RaiseCanExecuteChanged();
			}
			RaiseRefreshSelection(parent, selectionStart, selectionWidth, selectionHeight);
		}

		public static (Point point, int width, int height) BuildRect(Point start, int dragX, int dragY, int gridSize)
		{
			if (dragX < 0)
			{
				start += new Point(dragX, 0);
				dragX = -dragX;
			}
			if (dragY < 0)
			{
				start += new Point(0, dragY);
				dragY = -dragY;
			}
			dragX++;
			dragY++;
			dragX += start.X % gridSize;
			dragY += start.Y % gridSize;
			start -= new Point(start.X % gridSize, start.Y % gridSize);
			if (dragX % gridSize != 0)
			{
				dragX += gridSize - dragX % gridSize;
			}
			if (dragY % gridSize != 0)
			{
				dragY += gridSize - dragY % gridSize;
			}
			return (point: start, width: dragX, height: dragY);
		}

		public static void RaiseRefreshSelection(ImageEditorViewModel parent, Point start, int width, int height)
		{
			Point[] selectionPoints = new Point[width * height];
			for (int x = 0; x < width; x++)
			{
				for (int y = 0; y < height; y++)
				{
					selectionPoints[y * width + x] = start + new Point(x, y);
				}
			}
			parent.RaiseRefreshSelection(selectionPoints);
			parent.SelectionSize = new Point(width, height);
		}

		public void ClearSelection()
		{
			underPixels = null;
			underMask = null;
			selectionWidth = (selectionHeight = 0);
		}

		public void Copy(IFileSystem fs)
		{
			if (underPixels == null)
			{
				return;
			}
			short[] result = new short[selectionWidth * selectionHeight];
			for (int x = 0; x < selectionWidth; x++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					int index = parent.PixelIndex(selectionStart + new Point(x, y));
					result[y * selectionWidth + x] = parent.PixelData[index];
				}
			}
			try
			{
				fs.CopyImage = (image: result, width: selectionWidth);
				parent.RememberCopy(result, selectionWidth, selectionStart, selectionHeight);
			}
			catch
			{
				parent.RaiseError("Failed to copy image.");
			}
		}

		private void RaiseRefreshSelection()
		{
			Point point = selectionStart;
			int num = selectionWidth;
			int num2 = selectionHeight;
			Point start = point;
			int width = num;
			int height = num2;
			if (parent.withinInteraction && underPixels == null)
			{
				(start, width, height) = BuildRect(selectionStart, selectionWidth, selectionHeight, 1);
			}
			RaiseRefreshSelection(parent, start, width, height);
		}

		public void SwapUnderPixelsWithCurrentPixels()
		{
			PaletteCache cache = new PaletteCache(parent);
			IReadOnlyList<short> colors = cache.Colors;
			int initialBlankPages = cache.InitialBlankPages;
			IReadOnlyList<short> fullPalette = colors;
			int pageOffset = initialBlankPages;
			bool spriteOnlyExpects16Colors = parent.SpriteOnlyExpects16Colors();
			for (int x = 0; x < selectionWidth; x++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					if (!underMask[x, y])
					{
						continue;
					}
					int num = selectionStart.X + x;
					int num2 = selectionStart.Y + y;
					int xx = num;
					int yy = num2;
					int page = 0;
					if (parent.CanEditTilePalettes)
					{
						num = xx / 8;
						int num3 = yy / 8;
						int pX = num;
						int pY = num3;
						page = parent.TilePalettes[pY * parent.TileWidth + pX] - pageOffset;
					}
					int newUnder = parent.PaletteIndex(parent.pixels[xx, yy], page, cache);
					int newOver = parent.ColorIndex(underPixels[x, y], page, cache);
					int index = Math.Max(0, newOver - pageOffset * 16);
					if (spriteOnlyExpects16Colors)
					{
						newUnder = parent.pixels[xx, yy];
						newOver = underPixels[x, y];
						index = newOver;
					}
					underPixels[x, y] = newUnder;
					parent.pixels[xx, yy] = newOver;
					if (index < fullPalette.Count)
					{
						short color = fullPalette[index];
						if (spriteOnlyExpects16Colors && (parent.palettePage * 16 + index).InRange(0, fullPalette.Count))
						{
							color = fullPalette[index + parent.palettePage * 16];
						}
						parent.PixelData[parent.PixelIndex(xx, yy)] = color;
					}
				}
			}
		}

		public void FlipVertical()
		{
			int[,] cache = CachePixels();
			int pageOffset = ReadPalette()?.PaletteFormat.InitialBlankPages ?? 0;
			int inputPage = 0;
			int outputPage = 0;
			for (int x = 0; x < selectionWidth; x++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					if (parent.CanEditTilePalettes)
					{
						int num = (selectionStart.X + x) / 8;
						int num2 = (selectionStart.Y + selectionHeight - y - 1) / 8;
						int pX = num;
						int pY = num2;
						inputPage = parent.TilePalettes[pY * parent.TileWidth + pX] - pageOffset;
						num = (selectionStart.X + x) / 8;
						int num3 = (selectionStart.Y + y) / 8;
						pX = num;
						pY = num3;
						outputPage = parent.TilePalettes[pY * parent.TileWidth + pX] - pageOffset;
					}
					int index = parent.PaletteIndex(cache[x, selectionHeight - y - 1], inputPage);
					parent.pixels[selectionStart.X + x, selectionStart.Y + y] = parent.ColorIndex(index, outputPage);
					if (underPixels != null && y <= selectionHeight / 2 - 1)
					{
						ref int reference = ref underPixels[x, y];
						ref int reference2 = ref underPixels[x, selectionHeight - y - 1];
						int num = underPixels[x, selectionHeight - y - 1];
						int num4 = underPixels[x, y];
						reference = num;
						reference2 = num4;
						ref bool reference3 = ref underMask[x, y];
						ref bool reference4 = ref underMask[x, selectionHeight - y - 1];
						bool flag = underMask[x, selectionHeight - y - 1];
						bool flag2 = underMask[x, y];
						reference3 = flag;
						reference4 = flag2;
					}
				}
			}
		}

		public void FlipHorizontal()
		{
			int[,] cache = CachePixels();
			int pageOffset = ReadPalette()?.PaletteFormat.InitialBlankPages ?? 0;
			int inputPage = 0;
			int outputPage = 0;
			for (int x = 0; x < selectionWidth; x++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					if (parent.CanEditTilePalettes)
					{
						int num = (selectionStart.X + selectionWidth - x - 1) / 8;
						int num2 = (selectionStart.Y + y) / 8;
						int pX = num;
						int pY = num2;
						inputPage = parent.TilePalettes[pY * parent.TileWidth + pX] - pageOffset;
						num = (selectionStart.X + x) / 8;
						int num3 = (selectionStart.Y + y) / 8;
						pX = num;
						pY = num3;
						outputPage = parent.TilePalettes[pY * parent.TileWidth + pX] - pageOffset;
					}
					int index = parent.PaletteIndex(cache[selectionWidth - x - 1, y], inputPage);
					parent.pixels[selectionStart.X + x, selectionStart.Y + y] = parent.ColorIndex(index, outputPage);
					if (underPixels != null && x <= selectionWidth / 2 - 1)
					{
						ref int reference = ref underPixels[x, y];
						ref int reference2 = ref underPixels[selectionWidth - x - 1, y];
						int num = underPixels[selectionWidth - x - 1, y];
						int num4 = underPixels[x, y];
						reference = num;
						reference2 = num4;
						ref bool reference3 = ref underMask[x, y];
						ref bool reference4 = ref underMask[selectionWidth - x - 1, y];
						bool flag = underMask[selectionWidth - x - 1, y];
						bool flag2 = underMask[x, y];
						reference3 = flag;
						reference4 = flag2;
					}
				}
			}
		}

		private IPaletteRun ReadPalette()
		{
			if (parent.PalettePointer == -134217728)
			{
				return null;
			}
			int destination = parent.model.ReadPointer(parent.PalettePointer);
			return parent.model.GetNextRun(destination) as IPaletteRun;
		}

		public void SetUnderPixels(int[,] values)
		{
			int length = underPixels.GetLength(0);
			int length2 = underPixels.GetLength(1);
			int width = length;
			int height = length2;
			underPixels = values;
			PaletteCache cache = new PaletteCache(parent);
			for (int x = 0; x < width; x++)
			{
				for (int y = 0; y < height; y++)
				{
					underMask[x, y] = underPixels[x, y] != cache.InitialBlankPages * 16;
				}
			}
		}

		private int[,] CachePixels()
		{
			int[,] cache = new int[selectionWidth, selectionHeight];
			for (int x = 0; x < selectionWidth; x++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					cache[x, y] = parent.pixels[selectionStart.X + x, selectionStart.Y + y];
				}
			}
			return cache;
		}
	}

	private class PanTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		public PanTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point screenPosition, bool altBehavior)
		{
		}

		public void ToolDrag(Point point)
		{
			int xRange = (int)((double)parent.PixelWidth * parent.SpriteScale / 2.0);
			int yRange = (int)((double)parent.PixelHeight * parent.SpriteScale / 2.0);
			int xOffset = parent.xOffset;
			int yOffset = parent.yOffset;
			int originalX = xOffset;
			int originalY = yOffset;
			parent.XOffset = (parent.XOffset + point.X - parent.interactionStart.X).LimitToRange(-xRange, xRange);
			parent.YOffset = (parent.YOffset + point.Y - parent.interactionStart.Y).LimitToRange(-yRange, yRange);
			parent.interactionStart = new Point(parent.interactionStart.X + parent.XOffset - originalX, parent.interactionStart.Y + parent.YOffset - originalY);
		}

		public void ToolHover(Point screenPosition)
		{
		}

		public void ToolUp(Point screenPosition)
		{
		}

		public bool ShowSelectionRect(Point subPixelPosition)
		{
			return false;
		}
	}

	private class FillTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		public FillTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point screenPosition, bool altBehavior)
		{
		}

		public void ToolDrag(Point point)
		{
			point = parent.ToSpriteSpace(point);
			if (parent.WithinImage(point))
			{
				parent.RaiseRefreshSelection(point);
			}
			else
			{
				parent.RaiseRefreshSelection();
			}
		}

		public void ToolHover(Point point)
		{
			point = parent.ToSpriteSpace(point);
			if (parent.WithinImage(point))
			{
				parent.RaiseRefreshSelection(point);
			}
			else
			{
				parent.RaiseRefreshSelection();
			}
		}

		public void ToolUp(Point point)
		{
			FillSpace(parent.interactionStart, point);
		}

		private void FillSpace(Point a, Point b)
		{
			a = parent.ToSpriteSpace(a);
			b = parent.ToSpriteSpace(b);
			if (!parent.WithinImage(a) || !parent.WithinImage(b))
			{
				return;
			}
			(IReadOnlyList<short>, int, int) paletteInfo = parent.ReadPalette();
			_ = paletteInfo.Item3 * 16;
			_ = parent.PalettePage;
			int originalColorIndex = parent.pixels[a.X, a.Y];
			parent.PaletteIndex(originalColorIndex);
			if (parent.SpriteOnlyExpects16Colors())
			{
				_ = parent.PalettePages;
				_ = 1;
			}
			if (parent.CanEditTilePalettes && originalColorIndex / 16 != paletteInfo.Item3 + parent.PalettePage)
			{
				return;
			}
			int direction = Math.Sign(parent.Palette.SelectionEnd - parent.Palette.SelectionStart);
			List<int> targetColors = new List<int> { parent.Palette.SelectionStart };
			for (int i = parent.Palette.SelectionStart + direction; i != parent.Palette.SelectionEnd; i += direction)
			{
				targetColors.Add(i);
			}
			if (parent.Palette.SelectionEnd != parent.Palette.SelectionStart)
			{
				targetColors.Add(parent.Palette.SelectionEnd);
			}
			List<int> targetColorsWithinPalettePage = targetColors.Select((int tc) => parent.ColorIndex(tc)).ToList();
			Queue<Point> toProcess = new Queue<Point>(new Point[1] { a });
			HashSet<Point> processed = new HashSet<Point>();
			bool spriteOnly16Colors = parent.SpriteOnlyExpects16Colors();
			while (toProcess.Count > 0)
			{
				Point current = toProcess.Dequeue();
				if (processed.Contains(current))
				{
					continue;
				}
				processed.Add(current);
				if (parent.pixels[current.X, current.Y] != originalColorIndex)
				{
					continue;
				}
				int targetColorIndex = PickColorIndex(a, b, current, targetColors);
				int targetColorWithinPalettePageIndex = PickColorIndex(a, b, current, targetColorsWithinPalettePage);
				if (spriteOnly16Colors)
				{
					targetColorWithinPalettePageIndex = targetColorIndex;
				}
				parent.pixels[current.X, current.Y] = targetColorWithinPalettePageIndex;
				parent.PixelData[parent.PixelIndex(current)] = parent.Palette.Elements[targetColorIndex].Color;
				Point[] array = new Point[4]
				{
					new Point(current.X - 1, current.Y),
					new Point(current.X + 1, current.Y),
					new Point(current.X, current.Y - 1),
					new Point(current.X, current.Y + 1)
				};
				foreach (Point next in array)
				{
					if (parent.WithinImage(next) && !processed.Contains(next))
					{
						toProcess.Enqueue(next);
					}
				}
			}
			parent.UpdateSpriteModel();
			parent.NotifyPropertyChanged("PixelData");
		}

		private int PickColorIndex(Point a, Point b, Point current, List<int> options)
		{
			if (a == b)
			{
				return options[0];
			}
			Point d = b - a;
			double gradientRadius = Math.Sqrt(d.X * d.X + d.Y * d.Y);
			d = current - a;
			double index = Math.Round(Math.Sqrt(d.X * d.X + d.Y * d.Y) / gradientRadius * (double)options.Count);
			return options[(int)Math.Min(index, options.Count - 1)];
		}
	}

	private class EyeDropperTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		private Point selectionStart;

		private int selectionWidth;

		private int selectionHeight;

		private int[,] underPixels;

		public int[,] Tile => underPixels;

		public EyeDropperTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point point, bool altBehavior)
		{
			underPixels = null;
			selectionStart = parent.ToSpriteSpace(point);
			selectionWidth = (selectionHeight = 0);
		}

		public void ToolDrag(Point point)
		{
			point = parent.ToSpriteSpace(point);
			if (parent.WithinImage(point) && !parent.CanEditTilePalettes)
			{
				selectionWidth = point.X - selectionStart.X;
				selectionHeight = point.Y - selectionStart.Y;
				var (start, width, height) = SelectionTool.BuildRect(selectionStart, selectionWidth, selectionHeight, parent.CursorSize);
				SelectionTool.RaiseRefreshSelection(parent, start, width, height);
			}
		}

		public void ToolHover(Point point)
		{
			selectionStart = parent.ToSpriteSpace(point);
			RaiseRefreshSelection();
		}

		public void ToolUp(Point point)
		{
			var (start, width, height) = SelectionTool.BuildRect(selectionStart, selectionWidth, selectionHeight, parent.CursorSize);
			if (parent.selectedTool == ImageEditorTools.TilePalette)
			{
				point = parent.ToSpriteSpace(point);
				int num = point.Y / 8;
				int lineTileWidth = parent.PixelWidth / 8;
				int rowNumber = point.X / 8;
				int tileIndex = num * lineTileWidth + rowNumber;
				int desiredPalettePage = parent.TilePalettes[tileIndex];
				int paletteAddress = parent.model.ReadPointer(parent.PalettePointer);
				if (parent.model.GetNextRun(paletteAddress) is IPaletteRun palRun)
				{
					desiredPalettePage -= palRun.PaletteFormat.InitialBlankPages;
				}
				parent.PalettePage = desiredPalettePage;
				return;
			}
			int num2 = selectionWidth;
			int num3 = selectionHeight;
			int initWidth = num2;
			int initHeight = num3;
			Point point2 = start;
			num2 = width;
			int x = height;
			selectionStart = point2;
			selectionWidth = num2;
			selectionHeight = x;
			if (selectionStart.X < 0 || selectionStart.Y < 0 || selectionStart.X + selectionWidth > parent.PixelWidth || selectionStart.Y + selectionHeight > parent.PixelHeight)
			{
				return;
			}
			if (initWidth == 0 && initHeight == 0 && parent.SelectedTool != ImageEditorTools.Fill)
			{
				point2 = selectionStart;
				point2.Deconstruct(out x, out num2);
				int xx = x;
				int yy = num2;
				xx -= xx % parent.cursorSize;
				yy -= yy % parent.cursorSize;
				selectionStart = new Point(xx, yy);
				selectionWidth = (selectionHeight = parent.cursorSize);
				initWidth = (initHeight = parent.cursorSize - 1);
			}
			if (initWidth == 0 && initHeight == 0)
			{
				point = parent.ToSpriteSpace(point);
				if (!parent.WithinImage(point))
				{
					return;
				}
				int index = parent.pixels[point.X, point.Y];
				(IReadOnlyList<short>, int, int) palette = parent.ReadPalette();
				if ((parent.Palette.CanEditColors || palette.Item2 > 1) && palette.Item1.Count < 256 && !parent.SpriteOnlyExpects16Colors())
				{
					for (index -= palette.Item3 << 4; index < 0; index += 16)
					{
					}
					if (parent.SpritePages == 1)
					{
						parent.PalettePage = index / 16;
					}
					index %= 16;
				}
				parent.Palette.SelectionStart = index;
				underPixels = null;
				return;
			}
			underPixels = new int[selectionWidth, selectionHeight];
			for (int i = 0; i < selectionWidth; i++)
			{
				for (int y = 0; y < selectionHeight; y++)
				{
					underPixels[i, y] = parent.pixels[selectionStart.X + i, selectionStart.Y + y];
				}
			}
			parent.BlockPreview.Set(parent.PixelData, parent.PixelWidth, selectionStart, selectionWidth, selectionHeight);
		}

		private void MakeSquare(ref int width, ref int height)
		{
			width = Math.Min(width, height);
			int log = (int)Math.Log(width, 2.0);
			width = (int)Math.Pow(2.0, log);
			height = width;
		}

		private void RaiseRefreshSelection()
		{
			int size = parent.cursorSize;
			var (xx, yy) = selectionStart;
			Point drawPoint = new Point(xx - xx % size, yy - yy % size);
			Point[] selectionPoints = new Point[size * size];
			for (int x = 0; x < size; x++)
			{
				for (int y = 0; y < size; y++)
				{
					selectionPoints[y * size + x] = drawPoint + new Point(x, y);
				}
			}
			parent.RaiseRefreshSelection(selectionPoints);
		}
	}

	private class TilePaletteTool : IImageToolStrategy
	{
		private readonly ImageEditorViewModel parent;

		public TilePaletteTool(ImageEditorViewModel parent)
		{
			this.parent = parent;
		}

		public void ToolDown(Point screenPosition, bool altBehavior)
		{
			if (parent.TilePaletteMode == TilePaletteMode.Fill)
			{
				Paint(screenPosition);
			}
			else if (parent.TilePaletteMode == TilePaletteMode.EyeDropper)
			{
				parent.eyeDropperStrategy.ToolDown(screenPosition, altBehavior);
			}
			else
			{
				ToolDrag(screenPosition);
			}
		}

		public void ToolDrag(Point screenPosition)
		{
			if (parent.TilePaletteMode == TilePaletteMode.EyeDropper)
			{
				parent.eyeDropperStrategy.ToolDrag(screenPosition);
				return;
			}
			Point point = parent.ToSpriteSpace(screenPosition);
			int rowNumber = point.Y / 8;
			int colNumber = point.X / 8;
			if (parent.WithinImage(point))
			{
				int lineTileWidth = parent.PixelWidth / 8;
				int tileIndex = rowNumber * lineTileWidth + colNumber;
				int paletteAddress = parent.model.ReadPointer(parent.PalettePointer);
				int currentSelectedPage = parent.PalettePage;
				if (parent.model.GetNextRun(paletteAddress) is IPaletteRun paletteRun)
				{
					currentSelectedPage += paletteRun.PaletteFormat.InitialBlankPages;
				}
				int spriteAddress = parent.model.ReadPointer(parent.SpritePointer);
				if (parent.TilePalettes[tileIndex] != currentSelectedPage && parent.model.GetNextRun(spriteAddress) is ITilemapRun)
				{
					parent.TilePalettes[tileIndex] = currentSelectedPage;
					Refresh();
				}
			}
			RaiseRefreshSelection(rowNumber, colNumber);
		}

		public void ToolHover(Point screenPosition)
		{
			Point point = parent.ToSpriteSpace(screenPosition);
			int rowNumber = point.Y / 8;
			int colNumber = point.X / 8;
			RaiseRefreshSelection(rowNumber, colNumber);
		}

		public void ToolUp(Point screenPosition)
		{
			if (parent.TilePaletteMode == TilePaletteMode.EyeDropper)
			{
				parent.eyeDropperStrategy.ToolUp(screenPosition);
			}
		}

		private void Paint(Point screenPosition)
		{
			Point point = parent.ToSpriteSpace(screenPosition);
			int rowNumber = point.Y / 8;
			int colNumber = point.X / 8;
			if (!parent.WithinImage(point))
			{
				return;
			}
			int lineTileWidth = parent.PixelWidth / 8;
			int lineTileHeight = parent.PixelHeight / 8;
			int originalTileIndex = rowNumber * lineTileWidth + colNumber;
			int paletteAddress = parent.model.ReadPointer(parent.PalettePointer);
			int currentSelectedPage = parent.PalettePage;
			if (parent.model.GetNextRun(paletteAddress) is IPaletteRun paletteRun)
			{
				currentSelectedPage += paletteRun.PaletteFormat.InitialBlankPages;
			}
			int originalPalette = parent.TilePalettes[originalTileIndex];
			if (originalPalette == currentSelectedPage)
			{
				return;
			}
			Queue<Point> queue = new Queue<Point>(new Point[1]
			{
				new Point(colNumber, rowNumber)
			});
			while (queue.Count > 0)
			{
				Point p = queue.Dequeue();
				if (p.X >= 0 && p.X < lineTileWidth && p.Y >= 0 && p.Y < lineTileHeight)
				{
					int index = p.Y * lineTileWidth + p.X;
					if (parent.TilePalettes[index] == originalPalette)
					{
						List<Point> list = new List<Point>();
						list.Add(p + new Point(1, 0));
						list.Add(p + new Point(-1, 0));
						list.Add(p + new Point(0, -1));
						list.Add(p + new Point(0, 1));
						list.ForEach(queue.Enqueue);
						parent.TilePalettes[index] = currentSelectedPage;
					}
				}
			}
			Refresh();
		}

		private void Refresh()
		{
			int spriteAddress = parent.model.ReadPointer(parent.SpritePointer);
			ITilemapRun tilemapRun = (ITilemapRun)parent.model.GetNextRun(spriteAddress);
			tilemapRun.FindMatchingTileset(parent.model);
			parent.pixels = tilemapRun.GetPixels(parent.model, parent.SpritePage, -1);
			parent.Render();
		}

		private void RaiseRefreshSelection(int rowNumber, int colNumber)
		{
			Point drawPoint = new Point(colNumber * 8, rowNumber * 8);
			Point[] selectionPoints = new Point[64];
			for (int x = 0; x < 8; x++)
			{
				for (int y = 0; y < 8; y++)
				{
					selectionPoints[y * 8 + x] = drawPoint + new Point(x, y);
				}
			}
			parent.RaiseRefreshSelection(selectionPoints);
		}
	}

	public class PaletteCache
	{
		public IReadOnlyList<short> Colors { get; }

		public int Pages { get; }

		public int InitialBlankPages { get; }

		public PaletteCache(ImageEditorViewModel parent)
		{
			(Colors, Pages, InitialBlankPages) = parent.ReadPalette();
		}
	}

	public const int MaxZoom = 24;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly IDataModel model;

	private int[,] pixels;

	private bool withinInteraction;

	private bool withinDropperInteraction;

	private bool withinPanInteraction;

	private Point interactionStart;

	private bool[,] selectedPixels;

	private StubCommand close;

	private StubCommand undoWrapper;

	private StubCommand redoWrapper;

	private StubCommand pasteCommand;

	private StubCommand copyCommand;

	private StubCommand selectAllCommand;

	private int spritePage;

	private int palettePage;

	private IImageFrameSource frameSource;

	private int frame;

	private bool frameEditPending;

	private int selectedEditOption;

	private StubCommand flipVerticalCommand;

	private StubCommand flipHorizontalCommand;

	private TilePaletteMode tilePaletteMode;

	private bool tilePaletteRefreshing;

	private IImageToolStrategy toolStrategy;

	private EyeDropperTool eyeDropperStrategy;

	private readonly PanTool panStrategy;

	private ImageEditorTools selectedTool;

	private StubCommand selectTool;

	private StubCommand selectColor;

	private StubCommand zoomInCommand;

	private StubCommand zoomOutCommand;

	private StubCommand deleteCommand;

	private StubCommand selectTilePaletteMode;

	private int xOffset;

	private int yOffset;

	private int width;

	private int height;

	private double spriteScale = 4.0;

	private string quickInfo = string.Empty;

	private StubCommand setCursorSize;

	private int cursorSize = 1;

	private int currentTilesetWidth;

	public string Name => frameSource?.Title ?? "Image Editor";

	public string FullFileName { get; }

	public bool SpartanMode { get; set; }

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; }

	public ICommand SaveAs => null;

	public ICommand ExportBackup => null;

	public ICommand Undo => StubCommand(ref undoWrapper, ExecuteUndo, () => history.Undo.CanExecute(null));

	public ICommand Redo => StubCommand(ref redoWrapper, ExecuteRedo, () => history.Redo.CanExecute(null));

	public ICommand Copy => StubCommand(ref copyCommand, ExecuteCopy, (IFileSystem fs) => true);

	public ICommand Paste => StubCommand(ref pasteCommand, ExecutePaste, (IFileSystem fs) => fs.CopyImage.width != 0);

	public ICommand SelectAll => StubCommand(ref selectAllCommand, ExecuteSelectAll, () => true);

	public ICommand DeepCopy => null;

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear => null;

	public ICommand Goto => null;

	public ICommand ResetAlignment => null;

	public ICommand Back => null;

	public ICommand Forward => null;

	public ICommand Close => StubCommand(ref close, () =>
	{
		Closed?.Invoke(this, EventArgs.Empty);
	});

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public int SpritePage
	{
		get
		{
			return spritePage;
		}
		set
		{
			Set(ref spritePage, value, (int _) =>
			{
				Refresh();
			}, "SpritePage");
		}
	}

	public int PalettePage
	{
		get
		{
			return palettePage;
		}
		set
		{
			Set(ref palettePage, value, (int _) =>
			{
				NotifyPropertyChanged("PaletteCaption");
				Refresh();
			}, "PalettePage");
		}
	}

	public int SpritePages => SpritePageOptions.Count;

	public int PalettePages => PalettePageOptions.Count;

	public bool HasMultipleSpritePages => SpritePages > 1;

	public bool HasMultiplePalettePages => PalettePages > 1;

	public ObservableCollection<SelectionViewModel> SpritePageOptions { get; } = new ObservableCollection<SelectionViewModel>();

	public ObservableCollection<SelectionViewModel> PalettePageOptions { get; } = new ObservableCollection<SelectionViewModel>();

	public bool HasFrames => frameSource != null;

	public int FrameCount => frameSource?.FrameCount ?? 0;

	public ObservableCollection<FrameOptionViewModel> FrameOptions { get; } = new ObservableCollection<FrameOptionViewModel>();

	/// <summary>The frame being edited (0 based).</summary>
	public int Frame
	{
		get
		{
			return frame;
		}
		set
		{
			if (frameSource != null)
			{
				Set(ref frame, value.LimitToRange(0, Math.Max(0, frameSource.FrameCount - 1)), FrameChanged, "Frame");
			}
		}
	}

	/// <summary>"Frame 2 of 4", for the label above the frame dots.</summary>
	public string FrameCaption
	{
		get
		{
			if (frameSource == null)
			{
				return string.Empty;
			}
			string note = frameSource.FrameNote(frame);
			return $"Frame {frame + 1} of {frameSource.FrameCount}" + (string.IsNullOrEmpty(note) ? string.Empty : (" (" + note + ")"));
		}
	}

	/// <summary>"Palette 6", for the label above the palette dots (the dots only say which palette when the mouse is over them).</summary>
	public string PaletteCaption => $"Palette {PalettePage}";

	public bool ShowPaletteCaption
	{
		get
		{
			if (HasFrames)
			{
				return HasMultiplePalettePages;
			}
			return false;
		}
	}

	public bool HasMultipleEditOptions => EditOptions.Count > 1;

	public ObservableCollection<EditOption> EditOptions { get; } = new ObservableCollection<EditOption>();

	public int SelectedEditOption
	{
		get
		{
			return selectedEditOption;
		}
		set
		{
			Set(ref selectedEditOption, value, SelectedEditOptionChanged, "SelectedEditOption");
		}
	}

	public ICommand FlipVertical => StubCommand(ref flipVerticalCommand, ExecuteFlipVertical, CanExecuteOrientSelectedPixels);

	public ICommand FlipHorizontal => StubCommand(ref flipHorizontalCommand, ExecuteFlipHorizontal, CanExecuteOrientSelectedPixels);

	public bool CanEditTilePalettes
	{
		get
		{
			int spriteAddress = model.ReadPointer(SpritePointer);
			if (HasMultiplePalettePages && model.GetNextRun(spriteAddress) is ITilemapRun tilemap && tilemap.Start == spriteAddress && model.GetNextRun(tilemap.FindMatchingTileset(model)) is ITilesetRun { TilesetFormat: { BitsPerPixel: 4 } })
			{
				return tilemap.BytesPerTile == 2;
			}
			return false;
		}
	}

	public int TileWidth => PixelWidth / 8;

	public int TileHeight => PixelHeight / 8;

	public double FontSize => SpriteScale * 8.0;

	public ObservableCollection<int> TilePalettes { get; } = new ObservableCollection<int>();

	public TilePaletteMode TilePaletteMode
	{
		get
		{
			return tilePaletteMode;
		}
		set
		{
			SetEnum(ref tilePaletteMode, value, "TilePaletteMode");
		}
	}

	public ImageEditorTools SelectedTool
	{
		get
		{
			return selectedTool;
		}
		set
		{
			if (!TryUpdateEnum(ref selectedTool, value, "SelectedTool"))
			{
				return;
			}
			object obj;
			if (selectedTool != ImageEditorTools.Draw)
			{
				if (selectedTool != ImageEditorTools.Select)
				{
					if (selectedTool != ImageEditorTools.Pan)
					{
						if (selectedTool != ImageEditorTools.Fill)
						{
							if (selectedTool != ImageEditorTools.EyeDropper)
							{
								if (SelectedTool != ImageEditorTools.TilePalette)
								{
									obj = null;
								}
								else
								{
									IImageToolStrategy imageToolStrategy = new TilePaletteTool(this);
									obj = imageToolStrategy;
								}
							}
							else
							{
								IImageToolStrategy imageToolStrategy = eyeDropperStrategy;
								obj = imageToolStrategy;
							}
						}
						else
						{
							IImageToolStrategy imageToolStrategy = new FillTool(this);
							obj = imageToolStrategy;
						}
					}
					else
					{
						IImageToolStrategy imageToolStrategy = panStrategy;
						obj = imageToolStrategy;
					}
				}
				else
				{
					IImageToolStrategy imageToolStrategy = new SelectionTool(this);
					obj = imageToolStrategy;
				}
			}
			else
			{
				IImageToolStrategy imageToolStrategy = new DrawTool(this);
				obj = imageToolStrategy;
			}
			toolStrategy = (IImageToolStrategy)obj;
			RaiseRefreshSelection();
		}
	}

	public ICommand SelectTool => StubCommand(ref selectTool, (ImageEditorTools arg) =>
	{
		if (arg == ImageEditorTools.TilePalette)
		{
			int dataIndex = model.ReadPointer(SpritePointer);
			if (!(model.GetNextRun(dataIndex) is ITilemapRun))
			{
				return;
			}
		}
		SelectedTool = arg;
	});

	public ICommand SelectColor => StubCommand(ref selectColor, (string arg) =>
	{
		Palette.SelectionStart = int.Parse(arg);
	});

	public ICommand SelectTilePaletteMode => StubCommand(ref selectTilePaletteMode, (TilePaletteMode arg) =>
	{
		TilePaletteMode = arg;
	});

	public ICommand ZoomInCommand => StubCommand(ref zoomInCommand, () =>
	{
		ZoomIn(0, 0);
	});

	public ICommand ZoomOutCommand => StubCommand(ref zoomOutCommand, () =>
	{
		ZoomOut(0, 0);
	});

	public ICommand DeleteCommand => StubCommand(ref deleteCommand, () =>
	{
		DeleteSelection();
	}, () => toolStrategy is SelectionTool selectionTool && selectionTool.HasSelection);

	public BlockPreview BlockPreview { get; }

	public int XOffset
	{
		get
		{
			return xOffset;
		}
		private set
		{
			Set(ref xOffset, value, "XOffset");
		}
	}

	public int YOffset
	{
		get
		{
			return yOffset;
		}
		private set
		{
			Set(ref yOffset, value, "YOffset");
		}
	}

	public short Transparent => -1;

	public int PixelWidth
	{
		get
		{
			return width;
		}
		private set
		{
			Set(ref width, value, (int old) =>
			{
				RaiseRefreshSelection();
			}, "PixelWidth");
		}
	}

	public int PixelHeight
	{
		get
		{
			return height;
		}
		private set
		{
			Set(ref height, value, (int old) =>
			{
				RaiseRefreshSelection();
			}, "PixelHeight");
		}
	}

	public short[] PixelData { get; private set; }

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value, (double arg) =>
			{
				NotifyPropertyChanged("FontSize");
			}, "SpriteScale");
		}
	}

	public string QuickInfo
	{
		get
		{
			return quickInfo;
		}
		set
		{
			Set(ref quickInfo, value, "QuickInfo");
		}
	}

	public Point SelectionSize { get; private set; }

	public PaletteCollection Palette { get; }

	public int SpritePointer { get; private set; }

	public int PalettePointer { get; private set; }

	public ICommand SetCursorSize => StubCommand(ref setCursorSize, (string arg) =>
	{
		CursorSize = int.Parse(arg);
	});

	public int CursorSize
	{
		get
		{
			return cursorSize;
		}
		set
		{
			Set(ref cursorSize, value, (int arg) =>
			{
				BlockPreview.Clear();
			}, "CursorSize");
		}
	}

	public bool CanEditTilesetWidth { get; private set; }

	public int MinimumTilesetWidth { get; private set; }

	public int MaximumTilesetWidth { get; private set; }

	public int CurrentTilesetWidth
	{
		get
		{
			return currentTilesetWidth;
		}
		set
		{
			Set(ref currentTilesetWidth, value, (int old) =>
			{
				Refresh();
			}, "CurrentTilesetWidth");
		}
	}

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler ClearMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler RequestMenuClose;

	public event EventHandler<Direction> RequestDiff;

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	public event EventHandler<CanDiffEventArgs> RequestCanDiff;

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	public event EventHandler RefreshSelection;

	public void Duplicate()
	{
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	public void RaiseMessage(string message)
	{
		OnMessage?.Invoke(this, message);
	}

	public void RaiseError(string message)
	{
		OnError?.Invoke(this, message);
	}

	private void ExecuteUndo()
	{
		int selectionStart = Palette.SelectionStart;
		int selectionEnd = Palette.SelectionEnd;
		int[][,] framesBefore = SnapshotFrames();
		history.Undo.Execute();
		undoWrapper.RaiseCanExecuteChanged();
		redoWrapper.RaiseCanExecuteChanged();
		ShowChangedFrame(framesBefore);
		Refresh();
		if (HasMultipleEditOptions)
		{
			EditOptions[SelectedEditOption].Refresh();
		}
		Palette.SelectionStart = selectionStart;
		Palette.SelectionEnd = selectionEnd;
	}

	private void ExecuteRedo()
	{
		int[][,] framesBefore = SnapshotFrames();
		history.Redo.Execute();
		undoWrapper.RaiseCanExecuteChanged();
		redoWrapper.RaiseCanExecuteChanged();
		ShowChangedFrame(framesBefore);
		Refresh();
		if (HasMultipleEditOptions)
		{
			EditOptions[SelectedEditOption].Refresh();
		}
	}

	private void ExecuteCopy(IFileSystem fs)
	{
		if (fs != null)
		{
			if (toolStrategy is SelectionTool { HasSelection: not false } tool)
			{
				tool.Copy(fs);
			}
			else
			{
				RaiseMessage("Nothing to copy: use the Select tool to drag a rectangle over the pixels (or tiles) to copy, then press Ctrl+C.");
			}
		}
	}

	private void ExecutePaste(IFileSystem fs)
	{
		(short[], int) sprite = fs.CopyImage;
		if (sprite.Item2 != 0)
		{
			if (sprite.Item1 == null || sprite.Item1.Length < sprite.Item2)
			{
				RaiseError("Could not read an image from the clipboard.");
			}
			else
			{
				PasteImage(sprite.Item1, sprite.Item2, ImageClipboardMemory.Find(sprite.Item1, sprite.Item2));
			}
		}
	}

	/// <summary>
	/// The palette (page) that the pixel at x, y of the editor is drawn with.
	/// Tilemaps pick a page per tile, 16-color tilesets use the page that is showing, everything else uses the first page.
	/// </summary>
	private IReadOnlyList<short> PaletteAt(int x, int y, PaletteCache cache, bool only16, Dictionary<int, IReadOnlyList<short>> pageCache)
	{
		int pageSize = Math.Max(1, Palette.Elements.Count);
		int start = 0;
		if (CanEditTilePalettes)
		{
			int tile = y / 8 * TileWidth + x / 8;
			if (tile.InRange(0, TilePalettes.Count))
			{
				start = Math.Max(0, TilePalettes[tile] - cache.InitialBlankPages) * 16;
			}
		}
		else if (only16 && palettePage >= 0)
		{
			start = palettePage * 16;
		}
		if (start >= cache.Colors.Count)
		{
			start = 0;
		}
		if (!pageCache.TryGetValue(start, out IReadOnlyList<short> palette))
		{
			palette = (pageCache[start] = cache.Colors.Skip(start).Take(pageSize).ToList());
		}
		return palette;
	}

	private void PasteImage(short[] image, int imageWidth, ImageClip source)
	{
		int height = image.Length / imageWidth;
		if (height > PixelHeight || imageWidth > PixelWidth)
		{
			RaiseMessage($"Image is too large to paste! It is {imageWidth}x{height} px, but this image is only {PixelWidth}x{PixelHeight} px.");
			return;
		}
		SelectedTool = ImageEditorTools.Select;
		SelectionTool tool = (SelectionTool)toolStrategy;
		(Point, int, int) selection = (tool.HasSelection ? tool.Region : default((Point, int, int)));
		bool pasteOnSource = source != null && source.Owner == this && selection.Item1.X == source.OriginX && selection.Item1.Y == source.OriginY;
		bool wholeTiles = imageWidth % 8 == 0 && height % 8 == 0 && PixelWidth % 8 == 0 && PixelHeight % 8 == 0;
		int x2;
		int y2;
		int x;
		if (tool.HasSelection && !pasteOnSource)
		{
			x = selection.Item1.X;
			int y = selection.Item1.Y;
			x2 = x;
			y2 = y;
			if (wholeTiles)
			{
				x = x2 / 8 * 8;
				int num = y2 / 8 * 8;
				x2 = x;
				y2 = num;
			}
		}
		else
		{
			Point hoverPoint = ToSpriteSpace(interactionStart);
			x = hoverPoint.X - imageWidth / 2;
			int num2 = hoverPoint.Y - height / 2;
			x2 = x;
			y2 = num2;
			if (wholeTiles)
			{
				x2 = (int)Math.Floor((double)(x2 + 4) / 8.0) * 8;
				y2 = (int)Math.Floor((double)(y2 + 4) / 8.0) * 8;
			}
		}
		tool.ClearSelection();
		x2 = x2.LimitToRange(0, PixelWidth - imageWidth);
		y2 = y2.LimitToRange(0, PixelHeight - height);
		ToolDown(FromSpriteSpace(new Point(x2, y2)));
		Hover(FromSpriteSpace(new Point(x2 + imageWidth - 1, y2 + height - 1)));
		ToolUp(FromSpriteSpace(new Point(x2 + imageWidth - 1, y2 + height - 1)));
		PaletteCache cache = new PaletteCache(this);
		bool only16 = SpriteOnlyExpects16Colors();
		Dictionary<int, IReadOnlyList<short>> pageCache = new Dictionary<int, IReadOnlyList<short>>();
		x = x2;
		int num3 = y2;
		int left = x;
		int top = num3;
		ImagePasteResult result = ImagePasteMapper.Map(image, imageWidth, source, (int xx, int yy) => PaletteAt(left + xx, top + yy, cache, only16, pageCache));
		tool.SetUnderPixels(result.Indexes);
		tool.SwapUnderPixelsWithCurrentPixels();
		UpdateSpriteModel();
		NotifyPropertyChanged("PixelData");
		RaiseMessage(result.Describe());
	}

	/// <summary>Keep the palette indexes of what was just copied, so a paste into another tab doesn't need to guess them from the colors.</summary>
	private void RememberCopy(short[] colors, int copyWidth, Point start, int copyHeight)
	{
		PaletteCache cache = new PaletteCache(this);
		bool only16 = SpriteOnlyExpects16Colors();
		Dictionary<int, IReadOnlyList<short>> pageCache = new Dictionary<int, IReadOnlyList<short>>();
		int[] indexes = new int[colors.Length];
		IReadOnlyList<short>[] palettes = new IReadOnlyList<short>[colors.Length];
		for (int y = 0; y < copyHeight; y++)
		{
			for (int x = 0; x < copyWidth; x++)
			{
				int num = start.X + x;
				int num2 = start.Y + y;
				int xx = num;
				int yy = num2;
				int page = 0;
				if (CanEditTilePalettes)
				{
					page = TilePalettes[yy / 8 * TileWidth + xx / 8] - cache.InitialBlankPages;
				}
				indexes[y * copyWidth + x] = (only16 ? pixels[xx, yy] : PaletteIndex(pixels[xx, yy], page, cache));
				palettes[y * copyWidth + x] = PaletteAt(xx, yy, cache, only16, pageCache);
			}
		}
		ImageClipboardMemory.Last = new ImageClip(colors, copyWidth, indexes, palettes, this, start.X, start.Y);
	}

	private void ExecuteSelectAll()
	{
		SelectedTool = ImageEditorTools.Select;
		ToolDown(FromSpriteSpace(default));
		Hover(FromSpriteSpace(new Point(PixelWidth - 1, PixelHeight - 1)));
		ToolUp(FromSpriteSpace(new Point(PixelWidth - 1, PixelHeight - 1)));
	}

	private void SetupPageOptions()
	{
		int spritePages = ((ISpriteRun)model.GetNextRun(model.ReadPointer(SpritePointer))).Pages;
		SpritePageOptions.Clear();
		for (int i = 0; i < spritePages; i++)
		{
			SelectionViewModel option = new SelectionViewModel
			{
				Selected = (i == spritePage),
				Name = i.ToString(),
				Index = i
			};
			option.Bind("Selected", (SelectionViewModel sender, PropertyChangedEventArgs e) =>
			{
				if (sender.Selected)
				{
					SpritePage = sender.Index;
				}
			});
			SpritePageOptions.Add(option);
		}
		NotifyPropertyChanged("SpritePages");
		NotifyPropertyChanged("HasMultipleSpritePages");
		(IReadOnlyList<short> colors, int pages, int initialBlankPages) tuple = ReadPalette();
		int palPages = tuple.pages;
		int initialBlankPalettePages = tuple.initialBlankPages;
		PalettePageOptions.Clear();
		for (int i2 = 0; i2 < palPages; i2++)
		{
			SelectionViewModel option2 = new SelectionViewModel
			{
				Selected = (i2 == palettePage),
				Name = i2.ToString(),
				Index = i2
			};
			option2.Bind("Selected", (SelectionViewModel sender, PropertyChangedEventArgs e) =>
			{
				if (sender.Selected)
				{
					PalettePage = sender.Index;
				}
			});
			PalettePageOptions.Add(option2);
		}
		if (initialBlankPalettePages != 0)
		{
			SelectionViewModel option3 = new SelectionViewModel
			{
				Selected = (-initialBlankPalettePages == palettePage),
				Name = "default" + Environment.NewLine + "Colors from this page are not recommended, but may be needed for transparency.",
				Index = -initialBlankPalettePages
			};
			option3.Bind("Selected", (SelectionViewModel sender, PropertyChangedEventArgs e) =>
			{
				if (sender.Selected)
				{
					PalettePage = sender.Index;
				}
			});
			PalettePageOptions.Insert(0, option3);
		}
		NotifyPropertyChanged("PalettePages");
		NotifyPropertyChanged("HasMultiplePalettePages");
		NotifyPropertyChanged("ShowPaletteCaption");
	}

	/// <summary>
	/// Turn this editor into a frame editor: it keeps working on the sprite it was created for (which tells it the palette), but what it draws on
	/// and where the changes are stored now come from the source, and the dots on the left choose the frame.
	/// Call this right after creating the editor, before showing it.
	/// </summary>
	public void SetFrameSource(IImageFrameSource source, int initialFrame = 0)
	{
		frameSource = source;
		frame = initialFrame.LimitToRange(0, Math.Max(0, source.FrameCount - 1));
		currentTilesetWidth = 0;
		EditOptions.Clear();
		NotifyPropertyChanged("HasMultipleEditOptions");
		NotifyPropertyChanged("Name");
		NotifyPropertyChanged("HasFrames");
		Refresh();
		NotifyPropertyChanged("FrameCaption");
	}

	/// <summary>Move to the next (or, for a negative step, the previous) frame, wrapping around.</summary>
	public void StepFrame(int step)
	{
		if (frameSource != null && frameSource.FrameCount >= 1)
		{
			int count = frameSource.FrameCount;
			Frame = ((frame + step) % count + count) % count;
		}
	}

	/// <summary>The source is told once an edit of a frame is over, not for every pixel of a stroke (see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.IImageFrameSource.EditCompleted(HavenSoft.HexManiac.Core.Models.ModelDelta,System.Int32)" />).</summary>
	private void CompleteFrameEdit(int editedFrame)
	{
		if (frameEditPending)
		{
			frameEditPending = false;
			frameSource?.EditCompleted(history.CurrentChange, editedFrame);
		}
	}

	private void FrameChanged(int oldValue)
	{
		CompleteFrameEdit(oldValue);
		history.ChangeCompleted();
		if (toolStrategy is SelectionTool selection)
		{
			selection.ClearSelection();
		}
		Refresh();
		NotifyPropertyChanged("FrameCaption");
	}

	/// <summary>Keep the frame number and the sprite pointer in step with the source (frames can be added or removed while the editor is open).</summary>
	private void SyncFrame()
	{
		frame = frame.LimitToRange(0, Math.Max(0, frameSource.FrameCount - 1));
		int pointer = frameSource.SpritePointer(frame);
		if (pointer != SpritePointer)
		{
			SpritePointer = pointer;
			NotifyPropertyChanged("SpritePointer");
		}
	}

	private void SetupFrameOptions()
	{
		if (frameSource == null && FrameOptions.Count == 0)
		{
			return;
		}
		FrameOptions.Clear();
		if (frameSource != null)
		{
			for (int i = 0; i < frameSource.FrameCount; i++)
			{
				string note = frameSource.FrameNote(i);
				FrameOptionViewModel option = new FrameOptionViewModel
				{
					Selected = (i == frame),
					Name = (i + 1).ToString(),
					Index = i,
					Description = (string.IsNullOrEmpty(note) ? $"Frame {i + 1}" : $"Frame {i + 1} ({note})")
				};
				option.Bind("Selected", (FrameOptionViewModel sender, PropertyChangedEventArgs e) =>
				{
					if (sender.Selected)
					{
						Frame = sender.Index;
					}
				});
				FrameOptions.Add(option);
			}
		}
		NotifyPropertyChanged("FrameCount");
		NotifyPropertyChanged("FrameCaption");
		NotifyPropertyChanged("ShowPaletteCaption");
	}

	private void SetupFrameWidthControl()
	{
		CanEditTilesetWidth = frameSource.CanChooseWidth;
		MinimumTilesetWidth = 1;
		MaximumTilesetWidth = Math.Max(1, frameSource.MaxWidthTiles);
		if (currentTilesetWidth < MinimumTilesetWidth || currentTilesetWidth > MaximumTilesetWidth)
		{
			Set(ref currentTilesetWidth, frameSource.DefaultWidthTiles, "CurrentTilesetWidth");
		}
	}

	private int[,] ReadFramePixels(int index)
	{
		return frameSource.ReadFrame(index, currentTilesetWidth);
	}

	private int[][,] SnapshotFrames()
	{
		if (frameSource == null || !frameSource.IsValid)
		{
			return null;
		}
		int[][,] result = new int[frameSource.FrameCount][,];
		for (int i = 0; i < result.Length; i++)
		{
			result[i] = ReadFramePixels(i);
		}
		return result;
	}

	private static bool SamePixels(int[,] a, int[,] b)
	{
		if (a == null || b == null || a.GetLength(0) != b.GetLength(0) || a.GetLength(1) != b.GetLength(1))
		{
			return false;
		}
		for (int x = 0; x < a.GetLength(0); x++)
		{
			for (int y = 0; y < a.GetLength(1); y++)
			{
				if (a[x, y] != b[x, y])
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>
	/// Undo and redo work on everything that was changed, in any frame. If the change was to another frame than the one being shown,
	/// show that frame, so that undoing is not invisible.
	/// </summary>
	private void ShowChangedFrame(int[][,] before)
	{
		if (before == null || frameSource == null || !frameSource.IsValid)
		{
			return;
		}
		int count = Math.Min(before.Length, frameSource.FrameCount);
		if (frame < count && !SamePixels(before[frame], ReadFramePixels(frame)))
		{
			return;
		}
		for (int i = 0; i < count; i++)
		{
			if (!SamePixels(before[i], ReadFramePixels(i)))
			{
				Frame = i;
				break;
			}
		}
	}

	private void SelectedEditOptionChanged(int oldValue)
	{
		if (SelectedEditOption == -1)
		{
			Set(ref selectedEditOption, oldValue, "SelectedEditOption");
		}
		EditOption option = EditOptions[SelectedEditOption.LimitToRange(0, EditOptions.Count - 1)];
		SpritePointer = option.SpritePointer;
		PalettePointer = option.PalettePointer;
		PixelWidth = option.PixelWidth;
		PixelHeight = option.PixelHeight;
		NotifyPropertyChanged("SpritePointer");
		NotifyPropertyChanged("PalettePointer");
		NotifyPropertyChanged("PixelWidth");
		NotifyPropertyChanged("PixelHeight");
		Refresh();
		SetupPageOptions();
	}

	private void InitializeEditOptions()
	{
		EditOptions.Clear();
		if (!(model.GetNextRun(SpritePointer) is ArrayRun currentTable))
		{
			EditOptions.Add(new EditOption(model, SpritePointer, PalettePointer));
			NotifyPropertyChanged("HasMultipleEditOptions");
			SelectedEditOption = 0;
			return;
		}
		ArrayOffset offset = currentTable.ConvertByteOffsetToArrayOffset(SpritePointer);
		foreach (ArrayRun table in model.GetRelatedArrays(currentTable))
		{
			for (int i = 0; i < table.ElementContent.Count; i++)
			{
				int segmentStart = table.ElementContent.Take(i).Sum((ArrayRunElementSegment seg) => seg.Length);
				if (!(table.ElementContent[i] is ArrayRunPointerSegment pSegment))
				{
					continue;
				}
				int spritePointer = table.Start + table.ElementLength * offset.ElementIndex + segmentStart;
				int spriteAddress = model.ReadPointer(spritePointer);
				if (!(model.GetNextRun(spriteAddress) is ISpriteRun spriteRun) || spriteRun.Start != spriteAddress || spriteRun.FormatString != pSegment.InnerFormat)
				{
					continue;
				}
				foreach (IPaletteRun palette in spriteRun.FindRelatedPalettes(model, spritePointer, null, includeAllTableIndex: true))
				{
					EditOptions.Add(new EditOption(model, spritePointer, palette.PointerSources[0]));
				}
				if (spriteRun.SpriteFormat.BitsPerPixel < 4)
				{
					EditOptions.Add(new EditOption(model, spritePointer, -134217728));
				}
			}
		}
		NotifyPropertyChanged("HasMultipleEditOptions");
		SelectedEditOption = 0;
	}

	private bool CanExecuteOrientSelectedPixels()
	{
		if (!(toolStrategy is SelectionTool tool))
		{
			return false;
		}
		return tool.HasSelection;
	}

	private void ExecuteFlipVertical()
	{
		if (toolStrategy is SelectionTool tool)
		{
			tool.FlipVertical();
			UpdateSpriteModel();
			Render();
		}
	}

	private void ExecuteFlipHorizontal()
	{
		if (toolStrategy is SelectionTool tool)
		{
			tool.FlipHorizontal();
			UpdateSpriteModel();
			Render();
		}
	}

	private void RefreshTilePalettes()
	{
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (!(model.GetNextRun(spriteAddress) is ITilemapRun tilemapRun))
		{
			return;
		}
		using (ViewModelCore.Scope(ref tilePaletteRefreshing, value: true, (bool value) =>
		{
			tilePaletteRefreshing = value;
		}))
		{
			TilePalettes.Clear();
			byte[] runData = tilemapRun.GetTilemapData();
			(IReadOnlyList<short>, int, int) pal = ReadPalette();
			for (int i = 0; i < runData.Length / tilemapRun.BytesPerTile; i++)
			{
				int paletteIndex = LzTilemapRun.ReadTileData(runData, i, tilemapRun.BytesPerTile).paletteIndex;
				if (tilemapRun.BytesPerTile == 1)
				{
					paletteIndex = pal.Item3;
				}
				TilePalettes.Add(paletteIndex);
			}
		}
	}

	private void PushTilePalettesToModel(object sender, EventArgs e)
	{
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (model.GetNextRun(spriteAddress) is ITilemapRun tilemapRun && !tilePaletteRefreshing)
		{
			byte[] runData = tilemapRun.GetTilemapData();
			for (int i = 0; i < runData.Length / tilemapRun.BytesPerTile; i++)
			{
				(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = LzTilemapRun.ReadTileData(runData, i, tilemapRun.BytesPerTile);
				int paletteIndex = tuple.paletteIndex;
				bool hFlip = tuple.hFlip;
				bool vFlip = tuple.vFlip;
				int tileIndex = tuple.tileIndex;
				paletteIndex = TilePalettes[i];
				LzTilemapRun.WriteTileData(runData, i, paletteIndex, hFlip, vFlip, tileIndex);
			}
			tilemapRun.ReplaceData(runData, history.CurrentChange);
		}
	}

	/// <param name="toSelect">Points range from (0,0) to (PixelWidth, PixelHeight) </param>
	private void RaiseRefreshSelection(params Point[] toSelect)
	{
		SelectionSize = Point.Zero;
		selectedPixels = new bool[PixelWidth, PixelHeight];
		for (int i = 0; i < toSelect.Length; i++)
		{
			Point s = toSelect[i];
			if (WithinImage(s))
			{
				selectedPixels[s.X, s.Y] = true;
			}
		}
		RefreshSelection?.Invoke(this, EventArgs.Empty);
	}

	private void SetupTilesetWidthControl()
	{
		if (!(model.GetNextRun(model.ReadPointer(SpritePointer)) is LzTilesetRun tileset))
		{
			CanEditTilesetWidth = false;
			return;
		}
		CanEditTilesetWidth = true;
		int defaultTileWidth = tileset.Width;
		if (defaultTileWidth > 1)
		{
			MinimumTilesetWidth = 2;
			MaximumTilesetWidth = defaultTileWidth * tileset.Height / 2;
			if (CurrentTilesetWidth == 0)
			{
				Set(ref currentTilesetWidth, defaultTileWidth, "CurrentTilesetWidth");
			}
		}
	}

	public ImageEditorViewModel(ChangeHistory<ModelDelta> history, IDataModel model, int address, ICommand save = null, int toolPaletteAddress = -1)
	{
		this.history = history;
		this.model = model;
		FullFileName = ViewPort.BuildElementName(model, address);
		if (string.IsNullOrWhiteSpace(FullFileName))
		{
			FullFileName = model.GetAnchorFromAddress(-1, address);
		}
		if (string.IsNullOrWhiteSpace(FullFileName))
		{
			FullFileName = "Image " + address.ToAddress();
		}
		Save = save;
		toolStrategy = (panStrategy = new PanTool(this));
		eyeDropperStrategy = new EyeDropperTool(this);
		IFormattedRun nextRun = model.GetNextRun(address);
		ISpriteRun spriteRun = nextRun as ISpriteRun;
		IPaletteRun palRun = nextRun as IPaletteRun;
		if (spriteRun == null && palRun == null)
		{
			throw new ImageEditorViewModelCreationException($"Input {address:X6} was not a sprite or palette.");
		}
		if (spriteRun == null)
		{
			spriteRun = palRun.FindDependentSprites(model).FirstOrDefault();
		}
		if (spriteRun == null)
		{
			throw new ImageEditorViewModelCreationException($"Could not find sprite for palette {palRun.Start:X6}");
		}
		if (spriteRun.PointerSources.Count == 0)
		{
			throw new ImageEditorViewModelCreationException($"Could not find pointer to sprite at {spriteRun.Start:X6}");
		}
		if (palRun == null && spriteRun.SpriteFormat.BitsPerPixel > 2)
		{
			palRun = spriteRun.FindRelatedPalettes(model).FirstOrDefault();
		}
		if (palRun == null && spriteRun.SpriteFormat.BitsPerPixel > 2)
		{
			palRun = model.GetNextRun(toolPaletteAddress) as IPaletteRun;
		}
		if (palRun != null && palRun.PointerSources.Count == 0)
		{
			throw new ImageEditorViewModelCreationException($"Could not find pointer to palette at {palRun.Start:X6}");
		}
		SpritePointer = spriteRun.PointerSources[0];
		PalettePointer = palRun?.PointerSources[0] ?? (-134217728);
		Palette = new PaletteCollection(this, model, history)
		{
			SpriteBitsPerPixel = spriteRun.SpriteFormat.BitsPerPixel,
			SourcePalettePointer = PalettePointer
		};
		Palette.Bind("HoverIndex", UpdateSelectionFromPaletteHover);
		InitializeEditOptions();
		Refresh();
		selectedPixels = new bool[PixelWidth, PixelHeight];
		BlockPreview = new BlockPreview();
		SetupPageOptions();
		Palette.SelectionSet += (object? sender, EventArgs e) =>
		{
			BlockPreview.Clear();
		};
		Palette.PaletteRepointed += (object? sender, int newAddress) =>
		{
			RaiseMessage($"Palette moved to {newAddress:X6}. Pointers were updated.");
		};
		RefreshTilePalettes();
		TilePalettes.CollectionChanged += PushTilePalettesToModel;
		history.Undo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			undoWrapper?.CanExecuteChanged.Invoke(undoWrapper, e);
		};
		history.Redo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			redoWrapper?.CanExecuteChanged.Invoke(undoWrapper, e);
		};
	}

	public static (IReadOnlyList<short> colors, int pages, int initialBlankPages) ReadPalette(IDataModel model, int palettePointer, int spriteBits)
	{
		if (palettePointer == -134217728)
		{
			return (colors: TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, spriteBits)), pages: 1, initialBlankPages: 0);
		}
		int paletteAddress = model.ReadPointer(palettePointer);
		if (!(model.GetNextRun(paletteAddress) is IPaletteRun palette))
		{
			return (colors: TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, spriteBits)), pages: 1, initialBlankPages: 0);
		}
		return (colors: palette.AllColors(model), pages: palette.Pages, initialBlankPages: palette.PaletteFormat.InitialBlankPages);
	}

	public (IReadOnlyList<short> colors, int pages, int initialBlankPages) ReadPalette()
	{
		ISpriteRun sprite = (ISpriteRun)model.GetNextRun(model.ReadPointer(SpritePointer));
		return ReadPalette(model, PalettePointer, sprite.SpriteFormat.BitsPerPixel);
	}

	public int ReadRawPixel(int x, int y)
	{
		return pixels[x, y];
	}

	public void ZoomIn(int x, int y)
	{
		ZoomIn(new Point(x, y));
	}

	public void ZoomOut(int x, int y)
	{
		ZoomOut(new Point(x, y));
	}

	public void ToolDown(int x, int y)
	{
		ToolDown(new Point(x, y));
	}

	public void Hover(int x, int y)
	{
		Hover(new Point(x, y));
	}

	public void ToolUp(int x, int y)
	{
		ToolUp(new Point(x, y));
	}

	public void EyeDropperDown(int x, int y)
	{
		EyeDropperDown(new Point(x, y));
	}

	public void EyeDropperUp(int x, int y)
	{
		EyeDropperUp(new Point(x, y));
	}

	public void PanDown(int x, int y)
	{
		PanDown(new Point(x, y));
	}

	public void PanUp(int x, int y)
	{
		PanUp(new Point(x, y));
	}

	public bool ShowSelectionRect(int x, int y)
	{
		return ShowSelectionRect(new Point(x, y));
	}

	public void ZoomIn(Point point)
	{
		if (!(SpriteScale > 23.0))
		{
			int x = point.X;
			int y = point.Y;
			int x2 = x;
			int y2 = y;
			xOffset -= x2;
			yOffset -= y2;
			double xPartial = (double)xOffset / SpriteScale;
			double yPartial = (double)yOffset / SpriteScale;
			SpriteScale++;
			int xRange = (int)((double)PixelWidth * SpriteScale / 2.0);
			int yRange = (int)((double)PixelHeight * SpriteScale / 2.0);
			xOffset = (int)(xPartial * SpriteScale) + x2;
			yOffset = (int)(yPartial * SpriteScale) + y2;
			xOffset = xOffset.LimitToRange(-xRange, xRange);
			yOffset = yOffset.LimitToRange(-yRange, yRange);
			NotifyPropertyChanged("XOffset");
			NotifyPropertyChanged("YOffset");
		}
	}

	public void ZoomOut(Point point)
	{
		if (!(SpriteScale < 2.0))
		{
			int x = point.X;
			int y = point.Y;
			int x2 = x;
			int y2 = y;
			xOffset -= x2;
			yOffset -= y2;
			double xPartial = (double)xOffset / SpriteScale;
			double yPartial = (double)yOffset / SpriteScale;
			SpriteScale--;
			int xRange = (int)((double)PixelWidth * SpriteScale / 2.0);
			int yRange = (int)((double)PixelHeight * SpriteScale / 2.0);
			XOffset = ((int)(xPartial * SpriteScale) + x2).LimitToRange(-xRange, xRange);
			YOffset = ((int)(yPartial * SpriteScale) + y2).LimitToRange(-yRange, yRange);
		}
	}

	public void DeleteSelection()
	{
		if (toolStrategy is SelectionTool { HasSelection: not false } selector)
		{
			selector.SwapUnderPixelsWithCurrentPixels();
			selector.ClearSelection();
			SelectionTool.RaiseRefreshSelection(this, default, 0, 0);
			UpdateSpriteModel();
			NotifyPropertyChanged("PixelData");
		}
	}

	public void ToolDown(Point point, bool altBehavior = false)
	{
		history.ChangeCompleted();
		withinInteraction = true;
		interactionStart = point;
		toolStrategy.ToolDown(point, altBehavior);
	}

	public void Hover(Point point)
	{
		if (!withinInteraction)
		{
			interactionStart = point;
			toolStrategy.ToolHover(point);
		}
		else if (withinDropperInteraction)
		{
			eyeDropperStrategy.ToolDrag(point);
		}
		else if (withinPanInteraction)
		{
			panStrategy.ToolDrag(point);
		}
		else
		{
			toolStrategy.ToolDrag(point);
		}
		QuickInfo = string.Empty;
		point = ToSpriteSpace(point);
		if (point.X.InRange(0, PixelWidth) && point.Y.InRange(0, PixelHeight))
		{
			string text = point.ToString();
			if (SelectionSize.X > 1 || SelectionSize.Y > 1)
			{
				text = $"[{SelectionSize}]";
			}
			QuickInfo = text;
		}
	}

	public void ToolUp(Point point)
	{
		toolStrategy.ToolUp(point);
		withinInteraction = false;
		CompleteFrameEdit(frame);
		history.ChangeCompleted();
		undoWrapper.RaiseCanExecuteChanged();
		if (HasMultipleEditOptions)
		{
			EditOptions[SelectedEditOption].Refresh();
		}
	}

	public void EyeDropperDown(Point point)
	{
		withinInteraction = (withinDropperInteraction = true);
		interactionStart = point;
		eyeDropperStrategy.ToolDown(point, altBehavior: false);
	}

	public void EyeDropperUp(Point point)
	{
		eyeDropperStrategy.ToolUp(point);
		withinInteraction = (withinDropperInteraction = false);
	}

	public void PanDown(Point point)
	{
		withinInteraction = (withinPanInteraction = true);
		interactionStart = point;
		panStrategy.ToolDown(point, altBehavior: false);
	}

	public void PanUp(Point point)
	{
		panStrategy.ToolUp(point);
		withinInteraction = (withinPanInteraction = false);
	}

	public bool ShowSelectionRect(Point spriteSpace)
	{
		if (spriteSpace.X < 0 || spriteSpace.X >= PixelWidth || spriteSpace.Y < 0 || spriteSpace.Y >= PixelHeight)
		{
			return false;
		}
		if (spriteSpace.X >= selectedPixels.GetLength(0) || spriteSpace.Y >= selectedPixels.GetLength(1))
		{
			return false;
		}
		return selectedPixels[spriteSpace.X, spriteSpace.Y];
	}

	public void Refresh()
	{
		if (frameSource != null)
		{
			if (!frameSource.IsValid || frameSource.FrameCount < 1)
			{
				Close.Execute();
				return;
			}
			SyncFrame();
		}
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (!(model.GetNextRun(spriteAddress) is ISpriteRun spriteRun))
		{
			Close.Execute();
			return;
		}
		if (SpritePage >= spriteRun.Pages)
		{
			SpritePage = spriteRun.Pages - 1;
		}
		if (frameSource == null)
		{
			SetupTilesetWidthControl();
		}
		else
		{
			SetupFrameWidthControl();
		}
		if (spriteRun is ITilemapRun tilemapRun)
		{
			tilemapRun.FindMatchingTileset(model);
		}
		if (frameSource != null)
		{
			pixels = ReadFramePixels(frame);
		}
		else
		{
			pixels = ((spriteRun is LzTilesetRun tsRun) ? tsRun.GetPixels(model, SpritePage, CurrentTilesetWidth) : spriteRun.GetPixels(model, SpritePage, -1));
		}
		Render();
		RefreshPaletteColors(spriteRun.SpriteFormat);
		SetupPageOptions();
		SetupFrameOptions();
		RefreshTilePalettes();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		if (!file.Name.ToLower().EndsWith(".png"))
		{
			return false;
		}
		(short[], int) image = fileSystem.LoadImage(file.Name);
		if (image.Item1 == null || image.Item2 == 0)
		{
			return true;
		}
		PasteImage(image.Item1, image.Item2, null);
		return true;
	}

	public int PixelIndex(int x, int y)
	{
		return PixelIndex(new Point(x, y));
	}

	public int PixelIndex(Point spriteSpace)
	{
		return spriteSpace.Y * PixelWidth + spriteSpace.X;
	}

	private Point ToSpriteSpace(Point point)
	{
		int x = point.X;
		int y = point.Y;
		int x2 = (int)Math.Floor((double)(x - xOffset) / SpriteScale) + PixelWidth / 2;
		y = (int)Math.Floor((double)(y - yOffset) / SpriteScale) + PixelHeight / 2;
		return new Point(x2, y);
	}

	public Point FromSpriteSpace(Point spriteSpace)
	{
		int x = spriteSpace.X;
		int y = spriteSpace.Y;
		int x2 = (x - PixelWidth / 2) * (int)SpriteScale + xOffset;
		y = (y - PixelHeight / 2) * (int)SpriteScale + yOffset;
		return new Point(x2, y);
	}

	private void RefreshPaletteColors(SpriteFormat spriteFormat)
	{
		(IReadOnlyList<short>, int, int) palRun = ReadPalette();
		Palette.SourcePalettePointer = PalettePointer;
		Palette.Page = PalettePage;
		TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, Palette.SpriteBitsPerPixel));
		if (spriteFormat.BitsPerPixel == 4 || (palRun.Item1.Count > 16 && palRun.Item1.Count < 256))
		{
			palRun.Item1 = palRun.Item1.Skip(Math.Max(0, palettePage) * 16).Take(16).ToArray();
		}
		Palette.SetContents(palRun.Item1);
		Palette.HasMultiplePages = palRun.Item2 > 1;
		foreach (SelectableColor element in Palette.Elements)
		{
			element.PropertyChanged += (object? sender, PropertyChangedEventArgs args) =>
			{
				SelectableColor selectableColor = (SelectableColor)sender;
				string propertyName = args.PropertyName;
				if (!(propertyName == "Selected"))
				{
					if (propertyName == "Color")
					{
						Palette.Page = palettePage;
						Palette.PushColorsToModel();
					}
				}
				else
				{
					if (selectableColor.Selected && SelectedTool != ImageEditorTools.Fill)
					{
						SelectedTool = ImageEditorTools.Draw;
					}
					BlockPreview.Clear();
					if (CursorSize == 0)
					{
						CursorSize = 1;
					}
				}
			};
		}
	}

	private bool WithinImage(Point p)
	{
		if (p.X >= 0 && p.X < PixelWidth && p.Y >= 0)
		{
			return p.Y < PixelHeight;
		}
		return false;
	}

	private void Render()
	{
		int spriteAddress = model.ReadPointer(SpritePointer);
		ISpriteRun spriteRun = (ISpriteRun)model.GetNextRun(spriteAddress);
		int[,] readPixels;
		if (frameSource != null)
		{
			readPixels = pixels;
		}
		else
		{
			readPixels = ((spriteRun is LzTilesetRun tsRun) ? tsRun.GetPixels(model, SpritePage, CurrentTilesetWidth) : spriteRun.GetPixels(model, SpritePage, -1));
		}
		(IReadOnlyList<short>, int, int) palRun = ReadPalette();
		PixelWidth = readPixels.GetLength(0);
		PixelHeight = readPixels.GetLength(1);
		if (palettePage >= palRun.Item2)
		{
			PalettePage = palRun.Item2 - 1;
		}
		int renderPage = palettePage;
		if (spriteRun.SpriteFormat.BitsPerPixel == 8 || spriteRun is ITilemapRun)
		{
			renderPage = 0;
		}
		PixelData = SpriteTool.Render(pixels, palRun.Item1, palRun.Item3, renderPage);
		NotifyPropertyChanged("PixelData");
		if (HasMultipleEditOptions)
		{
			EditOptions[SelectedEditOption].Refresh();
		}
	}

	private void UpdateSpriteModel()
	{
		if (frameSource != null)
		{
			frameSource.WriteFrame(history.CurrentChange, frame, currentTilesetWidth, pixels);
			frameEditPending = true;
			if (!withinInteraction)
			{
				CompleteFrameEdit(frame);
			}
			return;
		}
		int spriteAddress = model.ReadPointer(SpritePointer);
		ISpriteRun spriteRun = (ISpriteRun)model.GetNextRun(spriteAddress);
		if (spriteRun is ITilemapRun tilemapRun)
		{
			tilemapRun.FindMatchingTileset(model);
		}
		ISpriteRun newRun = spriteRun.SetPixels(model, history.CurrentChange, SpritePage, pixels);
		if (newRun.Start != spriteRun.Start)
		{
			RaiseMessage("Sprite was moved to " + newRun.Start.ToAddress());
		}
		if (!(newRun is ITilemapRun map))
		{
			return;
		}
		int[,] stored = map.GetPixels(model, SpritePage, -1);
		int different = 0;
		if (stored != null && stored.GetLength(0) == pixels.GetLength(0) && stored.GetLength(1) == pixels.GetLength(1))
		{
			for (int y = 0; y < pixels.GetLength(1); y++)
			{
				for (int x = 0; x < pixels.GetLength(0); x++)
				{
					if (stored[x, y] != pixels[x, y])
					{
						different++;
					}
				}
			}
		}
		if (different > 0)
		{
			RaiseMessage($"{different} pixels of this picture do not fit in the tilemap and were stored differently: a tilemap like this one can only use {LzTilemapRun.TileLimit(map.BytesPerTile == 2)} different tiles (fewer if its tileset is shared), and each tile only one palette page. Simplify the picture.");
		}
	}

	/// <summary>
	/// Given an index of a color within a palette page, get the pixel value that contains both the page and index information.
	/// If no page is given, the current selected page is used.
	/// Tilesets don't tie pixels to specific palettes, so just nop.
	/// </summary>
	private int ColorIndex(int paletteIndex, int page = int.MinValue, PaletteCache palette = null)
	{
		if (palette == null)
		{
			palette = new PaletteCache(this);
		}
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (((ISpriteRun)model.GetNextRun(spriteAddress)) is ITilesetRun)
		{
			return paletteIndex;
		}
		if (page == int.MinValue)
		{
			page = PalettePage;
		}
		int pageOffset = palette.InitialBlankPages + page << 4;
		return paletteIndex + pageOffset;
	}

	/// <summary>
	/// Given a pixel including a palette page and color index, return just the index within that palette page (assuming the selected page).
	/// Tilesets don't tie pixels to specific palettes, so just nop.
	/// </summary>
	private int PaletteIndex(int colorIndex, int page = int.MinValue, PaletteCache palette = null)
	{
		if (palette == null)
		{
			palette = new PaletteCache(this);
		}
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (((ISpriteRun)model.GetNextRun(spriteAddress)) is ITilesetRun)
		{
			return colorIndex;
		}
		if (page == int.MinValue)
		{
			page = PalettePage;
		}
		int pageOffset = palette.InitialBlankPages + page << 4;
		return colorIndex - pageOffset;
	}

	private void UpdateSelectionFromPaletteHover(PaletteCollection sender, PropertyChangedEventArgs e)
	{
		if (SpartanMode)
		{
			return;
		}
		int paletteStart = ReadPalette().initialBlankPages * 16;
		paletteStart += PalettePage * 16;
		List<Point> matches = new List<Point>();
		if (Palette.HoverIndex >= 0)
		{
			for (int x = 0; x < PixelWidth; x++)
			{
				for (int y = 0; y < PixelHeight; y++)
				{
					if (pixels[x, y] == Palette.HoverIndex + paletteStart)
					{
						matches.Add(new Point(x, y));
					}
				}
			}
		}
		RaiseRefreshSelection(matches.ToArray());
	}

	private bool SpriteOnlyExpects16Colors()
	{
		int spriteAddress = model.ReadPointer(SpritePointer);
		if (!(model.GetNextRun(spriteAddress) is ISpriteRun spriteRun))
		{
			return false;
		}
		if (spriteRun is ITilesetRun { TilesetFormat: { BitsPerPixel: 4 } })
		{
			return true;
		}
		if (spriteRun is ITilemapRun)
		{
			return false;
		}
		if (spriteRun.SpriteFormat.BitsPerPixel < 8 && spriteRun.Pages == 1)
		{
			return true;
		}
		return false;
	}
}
