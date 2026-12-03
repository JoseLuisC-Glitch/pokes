using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class FilteringComboOptions : ViewModelCore
{
	private enum InteractionType
	{
		None,
		Text,
		DropDown,
		Update
	}

	private InteractionType interactionType;

	private string displayText;

	private int selectedIndex;

	private bool dropDownIsOpen;

	public ObservableCollection<ComboOption> AllOptions { get; private set; }

	public ObservableCollection<ComboOption> FilteredOptions { get; private set; } = new ObservableCollection<ComboOption>();

	public bool CanFilter => AllOptions?.All((ComboOption option) => option.DisplayAsText) ?? false;

	public string DisplayText
	{
		get
		{
			return displayText;
		}
		set
		{
			if (interactionType == InteractionType.None)
			{
				interactionType = InteractionType.Text;
				dropDownIsOpen = true;
				displayText = value;
				FilteredOptions = new ObservableCollection<ComboOption>(from option in AllOptions
					where option.Text.MatchesPartial(displayText)
					orderby option.Text.SkipCount(displayText)
					select option);
				selectedIndex = 0;
				NotifyPropertiesChanged("FilteredOptions", "SelectedIndex", "DisplayText", "DropDownIsOpen", "ModelValue");
				interactionType = InteractionType.None;
			}
		}
	}

	public int SelectedIndex
	{
		get
		{
			return selectedIndex;
		}
		set
		{
			if (interactionType == InteractionType.None && selectedIndex >= 0 && selectedIndex < FilteredOptions.Count && value >= 0 && value < FilteredOptions.Count)
			{
				interactionType = InteractionType.DropDown;
				selectedIndex = value;
				dropDownIsOpen = false;
				if (!ClearFilter())
				{
					displayText = AllOptions[selectedIndex].Text;
					NotifyPropertiesChanged("SelectedIndex", "DisplayText", "DropDownIsOpen", "ModelValue");
				}
				interactionType = InteractionType.None;
			}
		}
	}

	public int ModelValue
	{
		get
		{
			if (FilteredOptions.Count <= selectedIndex)
			{
				return 0;
			}
			return FilteredOptions[selectedIndex].Index;
		}
	}

	public bool DropDownIsOpen
	{
		get
		{
			return dropDownIsOpen;
		}
		set
		{
			if (interactionType == InteractionType.None)
			{
				interactionType = InteractionType.DropDown;
				dropDownIsOpen = value;
				if (!value)
				{
					ClearFilter();
				}
				else
				{
					NotifyPropertyChanged("DropDownIsOpen");
				}
				interactionType = InteractionType.None;
			}
		}
	}

	public void Update(IEnumerable<ComboOption> options, int selection)
	{
		if (interactionType == InteractionType.None)
		{
			interactionType = InteractionType.Update;
			bool notifyOptions = false;
			bool notifyDropOpen = false;
			if (!(options is IReadOnlyCollection<ComboOption>))
			{
				options = options.ToList();
			}
			if (AllOptions == null || !AllOptions.Select((ComboOption option) => option.Text).SequenceEqual(options.Select((ComboOption option) => option.Text)))
			{
				AllOptions = new ObservableCollection<ComboOption>(options);
				FilteredOptions = new ObservableCollection<ComboOption>(options);
				notifyOptions = true;
			}
			else if (selectedIndex == selection && !dropDownIsOpen)
			{
				interactionType = InteractionType.None;
				return;
			}
			selectedIndex = selection;
			if (!selectedIndex.InRange(0, AllOptions.Count))
			{
				selectedIndex = -1;
			}
			notifyDropOpen = !dropDownIsOpen;
			dropDownIsOpen = false;
			displayText = ((selectedIndex >= 0) ? AllOptions[selectedIndex].Text : selection.ToString());
			if (notifyOptions)
			{
				NotifyPropertiesChanged("CanFilter", "AllOptions", "FilteredOptions");
			}
			NotifyPropertiesChanged("SelectedIndex", "DisplayText", "ModelValue");
			if (notifyDropOpen)
			{
				NotifyPropertyChanged("DropDownIsOpen");
			}
			interactionType = InteractionType.None;
		}
	}

	public void SelectUp()
	{
		SelectMove(-1);
	}

	public void SelectDown()
	{
		SelectMove(1);
	}

	public void SelectConfirm()
	{
		interactionType = InteractionType.DropDown;
		dropDownIsOpen = false;
		ClearFilter();
		interactionType = InteractionType.None;
	}

	private void SelectMove(int direction)
	{
		if (interactionType == InteractionType.None && FilteredOptions.Count != 0)
		{
			interactionType = InteractionType.DropDown;
			selectedIndex = (selectedIndex + direction).LimitToRange(0, FilteredOptions.Count - 1);
			NotifyPropertyChanged("SelectedIndex");
			if (!dropDownIsOpen)
			{
				displayText = FilteredOptions[selectedIndex].Text;
				NotifyPropertyChanged("DisplayText");
			}
			NotifyPropertyChanged("ModelValue");
			interactionType = InteractionType.None;
		}
	}

	private bool ClearFilter()
	{
		if (FilteredOptions.SequenceEqual(AllOptions))
		{
			return false;
		}
		int selectedOption = ((FilteredOptions.Count != 0) ? FilteredOptions[selectedIndex.LimitToRange(0, FilteredOptions.Count - 1)].Index : 0);
		FilteredOptions = new ObservableCollection<ComboOption>(AllOptions);
		selectedIndex = AllOptions.IndexOf(AllOptions.Single((ComboOption option) => option.Index == selectedOption));
		displayText = AllOptions[selectedIndex].Text;
		NotifyPropertiesChanged("FilteredOptions", "SelectedIndex", "DisplayText", "DropDownIsOpen", "ModelValue");
		return true;
	}
}
