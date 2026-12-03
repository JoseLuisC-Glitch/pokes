using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class GotoToken : ViewModelCore
{
	private bool isSelected;

	private bool isSelectable = true;

	private string content;

	private bool isGoto;

	private ObservableCollection<object> hoverTip;

	public bool IsSelected
	{
		get
		{
			return isSelected;
		}
		set
		{
			Set(ref isSelected, value, "IsSelected");
		}
	}

	public bool IsSelectable
	{
		get
		{
			return isSelectable;
		}
		set
		{
			Set(ref isSelectable, value, "IsSelectable");
		}
	}

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			Set(ref content, value, "Content");
		}
	}

	public bool IsGoto
	{
		get
		{
			return isGoto;
		}
		set
		{
			Set(ref isGoto, value, "IsGoto");
		}
	}

	public ObservableCollection<object> HoverTip
	{
		get
		{
			return hoverTip;
		}
		set
		{
			hoverTip = value;
			NotifyPropertyChanged("HoverTip");
		}
	}

	public static ObservableCollection<GotoToken> Generate(IEnumerable<string> content)
	{
		ObservableCollection<GotoToken> collection = new ObservableCollection<GotoToken>();
		foreach (string c in content)
		{
			collection.Add(new GotoToken
			{
				Content = c
			});
		}
		return collection;
	}

	public void UpdateHoverTip(IEditableViewPort viewPort, IReadOnlyList<DocLabel> docs, string fullName)
	{
		IDataModel model = viewPort.Model;
		List<MapInfo> matchingMaps = new List<MapInfo>();
		if (fullName.StartsWith("maps.bank") && fullName.Contains("-"))
		{
			matchingMaps = model.GetMatchingMaps(fullName);
		}
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, fullName);
		if (address == -134217728)
		{
			address = GotoAliases.FindAddress(model, fullName);
		}
		DocLabel matchingDoc = docs.FirstOrDefault((DocLabel doc) => doc.Label == fullName);
		if (address != -134217728)
		{
			IsGoto = true;
			IFormattedRun run = model.GetNextRun(address);
			if (run != null && address == run.Start)
			{
				object hoverContent = ToolTipContentVisitor.BuildContentForRun(model, -1, address, run);
				if (hoverContent != null)
				{
					HoverTip = new ObservableCollection<object> { hoverContent };
					return;
				}
			}
		}
		else if (matchingMaps.Count == 1 && viewPort.MapEditor != null)
		{
			IsGoto = true;
			MapInfo info = matchingMaps[0];
			ReadonlyPixelViewModel hoverContent2 = viewPort.MapEditor.GetMapPreview(info.Group, info.Map, null);
			if (hoverContent2 != null)
			{
				double scale = 1.0;
				if (hoverContent2.PixelWidth >= 960 || hoverContent2.PixelHeight >= 640)
				{
					scale = 0.25;
				}
				else if (hoverContent2.PixelWidth >= 480 || hoverContent2.PixelHeight >= 320)
				{
					scale = 0.5;
				}
				if (scale < 1.0)
				{
					hoverContent2 = new ReadonlyPixelViewModel(hoverContent2.PixelWidth, hoverContent2.PixelHeight, hoverContent2.PixelData, hoverContent2.Transparent)
					{
						SpriteScale = scale
					};
				}
				HoverTip = new ObservableCollection<object> { hoverContent2 };
				return;
			}
		}
		else if (matchingDoc != null)
		{
			IsGoto = true;
			HoverTip = new ObservableCollection<object> { "Web Link" };
		}
		else if (model.GetMatchedWords(fullName).Count > 0)
		{
			IsGoto = true;
		}
		else
		{
			IsGoto = false;
		}
		HoverTip = null;
	}
}
