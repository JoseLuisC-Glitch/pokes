using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IEditableViewPort : IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged, IRaiseMessageTab, IRaiseErrorTab
{
	Task InitializationWorkload { get; }

	MapEditorViewModel MapEditor { get; }

	bool AllowSingleTableMode { get; set; }

	bool IsFocused { get; set; }

	Point SelectionStart { get; }

	Point SelectionEnd { get; }

	new string AnchorText { get; set; }

	void Edit(string input);

	Task Edit(string input, double loadingPercentBeforeEdit, double loadingPercentAfterEdit);

	void Edit(ConsoleKey key);

	void RaiseRequestTabChange(ITabContent tab);

	InlineDispatch UpdateProgress(double value);

	void ClearProgress();

	IEditableViewPort CreateDuplicate();

	void OpenImageEditorTab(int address, int spritePage, int palettePage, int preferredTileWidth = -1);

	void GotoScript(int address);
}
