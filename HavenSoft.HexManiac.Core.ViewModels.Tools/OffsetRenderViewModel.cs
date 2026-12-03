using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class OffsetRenderViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged, IPixelViewModel
{
	private readonly IEditableViewPort viewPort;

	private ArrayRunOffsetRenderSegment segment;

	private int itemAddress;

	private bool visible = true;

	private string theme;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public IPixelViewModel PixelViewModel { get; private set; }

	public short Transparent => PixelViewModel?.Transparent ?? (-1);

	public int PixelWidth => PixelViewModel?.PixelWidth ?? 0;

	public int PixelHeight => PixelViewModel?.PixelHeight ?? 0;

	public short[] PixelData => PixelViewModel?.PixelData;

	public double SpriteScale => PixelViewModel?.SpriteScale ?? 0.0;

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public OffsetRenderViewModel(IEditableViewPort viewPort, ArrayRunOffsetRenderSegment segment, int itemAddress)
	{
		this.viewPort = viewPort;
		IDataModel model = viewPort.Model;
		this.segment = segment;
		this.itemAddress = itemAddress;
		if (!(model.GetNextRun(itemAddress) is ITableRun offsetTable))
		{
			return;
		}
		ArrayOffset segmentOffset = offsetTable.ConvertByteOffsetToArrayOffset(itemAddress);
		int xOffset = 0;
		int yOffset = 0;
		if (offsetTable.ElementContent.Select((ArrayRunElementSegment field) => field.Name).Contains(segment.TargetFieldX))
		{
			xOffset = offsetTable.ReadValue(model, segmentOffset.ElementIndex, segment.TargetFieldX);
		}
		yOffset = ParseContent(offsetTable, segment.TargetFieldY, itemAddress);
		PixelViewModel = segment.RenderBackground(model);
		if (PixelViewModel != null)
		{
			ITableRun foregroundTable = model.GetTable(segment.Foreground);
			if (model.GetNextRun((foregroundTable != null) ? foregroundTable.ReadPointer(model, segmentOffset.ElementIndex) : (-134217728)) is ISpriteRun foregroundRun)
			{
				int pointerStart = foregroundTable.Start + segmentOffset.ElementIndex * foregroundTable.ElementLength;
				IPaletteRun paletteRun = foregroundRun.FindRelatedPalettes(model, pointerStart, foregroundRun.SpriteFormat.PaletteHint).FirstOrDefault();
				IPixelViewModel foreground = ReadonlyPixelViewModel.Create(model, foregroundRun, paletteRun, useTransparency: true);
				PixelViewModel = ReadonlyPixelViewModel.Render(PixelViewModel, foreground, segment.X + xOffset, segment.Y + yOffset);
			}
		}
	}

	public int ParseContent(ITableRun defaultTable, string text, int itemAddress)
	{
		string[] parts = text.Split("-");
		if (parts.Length == 2)
		{
			return ParseContent(defaultTable, parts[0], itemAddress) - ParseContent(defaultTable, parts[1], itemAddress);
		}
		ArrayOffset segmentOffset = defaultTable.ConvertByteOffsetToArrayOffset(itemAddress);
		parts = text.Split("/");
		if (parts.Length == 2)
		{
			ITableRun table = viewPort.Model.GetTable(parts[0]);
			if (table != null)
			{
				itemAddress = table.Start + table.ElementLength * segmentOffset.ElementIndex;
				return ParseContent(table, parts[1], itemAddress);
			}
		}
		if (defaultTable.ElementContent.Select((ArrayRunElementSegment field) => field.Name).Contains(text))
		{
			return defaultTable.ReadValue(viewPort.Model, segmentOffset.ElementIndex, text);
		}
		return 0;
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is OffsetRenderViewModel that))
		{
			return false;
		}
		segment = that.segment;
		itemAddress = that.itemAddress;
		Visible = that.Visible;
		List<string> properties = new List<string>();
		if (Transparent != that.Transparent)
		{
			properties.Add("Transparent");
		}
		if (PixelWidth != that.PixelWidth)
		{
			properties.Add("PixelWidth");
		}
		if (PixelHeight != that.PixelHeight)
		{
			properties.Add("PixelHeight");
		}
		if (PixelData != that.PixelData)
		{
			properties.Add("PixelData");
		}
		if (SpriteScale != that.SpriteScale)
		{
			properties.Add("SpriteScale");
		}
		PixelViewModel = that.PixelViewModel;
		NotifyPropertyChanged("PixelViewModel");
		properties.ForEach(NotifyPropertyChanged);
		return true;
	}

	public void ShiftDelta(int x, int y)
	{
		IDataModel model = viewPort.Model;
		if (model.GetNextRun(itemAddress) is ITableRun offsetTable)
		{
			ArrayOffset segmentOffset = offsetTable.ConvertByteOffsetToArrayOffset(itemAddress);
			string editPortionX = segment.TargetFieldX.Split('+', '-')[0];
			if (offsetTable.ElementContent.Select((ArrayRunElementSegment field) => field.Name).Contains(editPortionX))
			{
				int offset = offsetTable.ReadValue(model, segmentOffset.ElementIndex, editPortionX);
				offset = (offset + x).LimitToRange(0, segment.BackgroundWidth);
				offsetTable.WriteValue(offset, model, viewPort.ChangeHistory.CurrentChange, segmentOffset.ElementIndex, editPortionX);
			}
			string editPortionY = segment.TargetFieldY.Split('+', '-')[0];
			if (offsetTable.ElementContent.Select((ArrayRunElementSegment field) => field.Name).Contains(editPortionY))
			{
				int offset2 = offsetTable.ReadValue(model, segmentOffset.ElementIndex, editPortionY);
				offset2 = (offset2 + y).LimitToRange(0, segment.BackgroundWidth);
				offsetTable.WriteValue(offset2, model, viewPort.ChangeHistory.CurrentChange, segmentOffset.ElementIndex, editPortionY);
			}
			DataChanged?.Invoke(this, EventArgs.Empty);
		}
	}
}
