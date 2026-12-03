using System.Linq;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class GotoMapButton : ViewModelCore
{
	private readonly MapEditorViewModel mapEditor;

	private readonly MapOptionsArrayElementViewModel owner;

	private readonly int bank;

	private readonly int map;

	private IEventModel eventModel;

	private IPixelViewModel image;

	private bool imageLoaded;

	public IPixelViewModel Image
	{
		get
		{
			if (!imageLoaded)
			{
				imageLoaded = true;
				image = ((eventModel == null) ? mapEditor.GetMapPreview(bank, map, 7) : mapEditor.GetMapPreview(bank, map, eventModel.X, eventModel.Y));
			}
			return image;
		}
		init
		{
			image = value;
			imageLoaded = true;
		}
	}

	public GotoMapButton(MapEditorViewModel mapEditor, MapOptionsArrayElementViewModel owner, int bank, int map, IEventModel eventViewModel)
	{
		this.mapEditor = mapEditor;
		this.owner = owner;
		this.bank = bank;
		this.map = map;
		eventModel = eventViewModel;
	}

	public void Goto()
	{
		owner.ShowPreviews = false;
		mapEditor.ViewPort.Tools.TableTool.UsageOptionsOpen = false;
		BlockMapViewModel blockmap = new BlockMapViewModel(mapEditor.FileSystem, mapEditor.Tutorials, mapEditor.ViewPort, mapEditor.Format, mapEditor.Templates, bank, map)
		{
			AllOverworldSprites = mapEditor.PrimaryMap.AllOverworldSprites,
			IncludeBorders = false
		};
		int x;
		int y;
		if (eventModel == null)
		{
			int num = blockmap.PixelWidth / 32;
			int num2 = blockmap.PixelHeight / 32;
			x = num;
			y = num2;
		}
		else
		{
			int x2 = eventModel.X;
			int num2 = eventModel.Y;
			x = x2;
			y = num2;
		}
		mapEditor.NavigateTo(bank, map, x, y);
		if (eventModel != null)
		{
			mapEditor.SelectedEvent = mapEditor.PrimaryMap.EventGroup.All.FirstOrDefault((IEventViewModel ev) => ev.Element.Start == eventModel.Element.Start);
		}
		mapEditor.ViewPort.RaiseRequestTabChange(mapEditor);
	}
}
