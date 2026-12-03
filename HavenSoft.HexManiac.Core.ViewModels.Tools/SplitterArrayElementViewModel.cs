using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SplitterArrayElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly IViewPort viewPort;

	private string sectionName;

	private int sectionLink;

	private bool showSection;

	private string lastFilter = string.Empty;

	private string theme;

	private StubCommand followLink;

	private StubCommand collapseAll;

	private StubCommand expandAll;

	private StubCommand toggleVisibility;

	private bool visible = true;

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

	public bool ShowSection
	{
		get
		{
			return showSection;
		}
		private set
		{
			Set(ref showSection, value, "ShowSection");
		}
	}

	public string SectionName
	{
		get
		{
			return sectionName;
		}
		set
		{
			Set(ref sectionName, value, "SectionName");
		}
	}

	public int SectionLink
	{
		get
		{
			return sectionLink;
		}
		set
		{
			Set(ref sectionLink, value, "SectionLink");
		}
	}

	public ICommand FollowLink => StubCommand(ref followLink, () =>
	{
		viewPort.Goto.Execute(SectionLink);
	});

	public ICommand CollapseAll => StubCommand(ref collapseAll, () =>
	{
		UpdateAllVisibility(newValue: false);
	});

	public ICommand ExpandAll => StubCommand(ref expandAll, () =>
	{
		UpdateAllVisibility(newValue: true);
	});

	public ICommand ToggleVisibility => StubCommand(ref toggleVisibility, () =>
	{
		Visible = !Visible;
	});

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, (bool arg) =>
			{
				UpdateCollapsed(lastFilter);
			}, "Visible");
		}
	}

	event EventHandler IArrayElementViewModel.DataChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler IArrayElementViewModel.DataSelected
	{
		add
		{
		}
		remove
		{
		}
	}

	public void UpdateCollapsed(string filter)
	{
		bool start = false;
		bool end = false;
		bool filterMatchesGroup = filter.Length == 0 || sectionName.MatchesPartial(filter);
		bool lastFieldVisible = filterMatchesGroup;
		bool anyChildrenVisible = false;
		foreach (IArrayElementViewModel child in viewPort.Tools.TableTool.Children)
		{
			if (child == this)
			{
				start = true;
			}
			if (!start)
			{
				continue;
			}
			end |= child is SplitterArrayElementViewModel && child != this;
			if (child is SplitterArrayElementViewModel || child is ButtonArrayElementViewModel)
			{
				continue;
			}
			if (child is IStreamArrayElementViewModel streamElement)
			{
				if (streamElement.Parent != null && streamElement.Parent.SectionName != SectionName)
				{
					continue;
				}
			}
			else if (end)
			{
				continue;
			}
			bool childVisible = filterMatchesGroup;
			if (child is FieldArrayElementViewModel faevm)
			{
				childVisible = filterMatchesGroup || faevm.Name.MatchesPartial(filter);
			}
			if (child is ComboBoxArrayElementViewModel cbaevm)
			{
				childVisible = filterMatchesGroup || cbaevm.Name.MatchesPartial(filter);
			}
			if (child is MultiFieldArrayElementViewModel multi)
			{
				childVisible = filterMatchesGroup || multi.Filter(filter);
			}
			if (child is CalculatedElementViewModel cevm)
			{
				childVisible = filterMatchesGroup || cevm.Name.MatchesPartial(filter);
			}
			if (child is IStreamArrayElementViewModel saevm)
			{
				childVisible = lastFieldVisible || (saevm is TextStreamElementViewModel tStream && tStream.Content.MatchesPartial(filter));
			}
			if (child is PokemonAnimationPreviewViewModel)
			{
				childVisible = lastFieldVisible;
			}
			if (child is BitListArrayElementViewModel blaevm)
			{
				bool filterMatchesBitList = blaevm.Name.MatchesPartial(filter);
				if (!filterMatchesGroup && !filterMatchesBitList)
				{
					List<BitElement> filteredChildren = blaevm.Where((BitElement bitChild) => bitChild.BitLabel.MatchesPartial(filter)).ToList();
					if (filteredChildren.Count > 0)
					{
						foreach (BitElement bit in blaevm)
						{
							bit.Visible = filteredChildren.Contains(bit);
						}
						childVisible = true;
					}
					else
					{
						foreach (BitElement item in blaevm)
						{
							item.Visible = true;
						}
						childVisible = false;
					}
				}
				else
				{
					foreach (BitElement item2 in blaevm)
					{
						item2.Visible = true;
					}
					childVisible = true;
				}
			}
			else if (child is TupleArrayElementViewModel taevm)
			{
				childVisible = filterMatchesGroup || taevm.Name.MatchesPartial(filter) || taevm.Children.Any((ITupleElementViewModel tupleChild) => tupleChild.Name.MatchesPartial(filter));
			}
			child.Visible = childVisible && visible;
			lastFieldVisible = childVisible;
			anyChildrenVisible |= childVisible;
		}
		ShowSection = anyChildrenVisible | filterMatchesGroup;
		lastFilter = filter;
	}

	private void UpdateAllVisibility(bool newValue)
	{
		foreach (IArrayElementViewModel child in viewPort.Tools.TableTool.Children)
		{
			if (child is SplitterArrayElementViewModel)
			{
				child.Visible = newValue;
			}
		}
	}

	public SplitterArrayElementViewModel(IViewPort viewPort, string sectionName, int sectionLink)
	{
		this.viewPort = viewPort;
		string text = (SectionName = sectionName);
		int num = (SectionLink = sectionLink);
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is SplitterArrayElementViewModel splitter))
		{
			return false;
		}
		SectionName = splitter.SectionName;
		SectionLink = splitter.SectionLink;
		Theme = splitter.Theme;
		return true;
	}
}
