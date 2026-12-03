using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class IndexComboBoxViewModel : ViewModelCore
{
	private List<string> allOptions = new List<string>();

	private int selectedIndex;

	private int selectedVisibleIndex;

	private string text;

	private bool resetting;

	public IReadOnlyList<string> Options { get; private set; }

	public string Text
	{
		get
		{
			return text;
		}
		set
		{
			if (!resetting)
			{
				Set(ref text, value, TextChanged, "Text");
			}
		}
	}

	public int SelectedIndex
	{
		get
		{
			return selectedVisibleIndex;
		}
		set
		{
			if (value != -1 && selectedVisibleIndex != value && !resetting)
			{
				selectedIndex = allOptions.IndexOf(Options[value]);
				ResetFilter();
				UpdateSelection?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public IDataModel Model { get; }

	public event EventHandler UpdateSelection;

	public IndexComboBoxViewModel(IDataModel model)
	{
		Model = model;
	}

	public void SetupFromModel(int address)
	{
		if (!(Model.GetNextRun(address) is ITableRun tableRun))
		{
			return;
		}
		ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(address);
		allOptions = tableRun.ElementNames?.ToList();
		if (allOptions == null)
		{
			allOptions = (from i in tableRun.ElementCount.Range()
				select i.ToString()).ToList();
		}
		while (allOptions.Count < tableRun.ElementCount)
		{
			allOptions.Add(allOptions.Count.ToString());
		}
		selectedIndex = offset.ElementIndex;
		ResetFilter();
	}

	public void CompleteFilterInteraction()
	{
		if (Options.Count == 0)
		{
			selectedIndex = 0;
		}
		else
		{
			selectedIndex = allOptions.IndexOf(Options[0]);
		}
		ResetFilter();
		UpdateSelection?.Invoke(this, EventArgs.Empty);
	}

	private void TextChanged(string old)
	{
		Options = allOptions.Where((string option) => option.MatchesPartial(text)).ToList();
		selectedVisibleIndex = Options.IndexOf(allOptions[selectedIndex]);
		NotifyProperties("Options", "SelectedIndex");
	}

	private void ResetFilter()
	{
		resetting = true;
		Options = allOptions;
		selectedVisibleIndex = selectedIndex;
		text = allOptions[selectedIndex];
		NotifyProperties("Options", "SelectedIndex", "Text");
		resetting = false;
	}

	private void NotifyProperties(params string[] props)
	{
		foreach (string prop in props)
		{
			NotifyPropertyChanged(prop);
		}
	}
}
