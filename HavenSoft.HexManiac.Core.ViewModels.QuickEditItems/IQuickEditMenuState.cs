namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>A quick-edit whose menu item is hidden for some ROMs, and that explains in a tooltip why it is grayed out.</summary>
public interface IQuickEditMenuState
{
	bool IsVisible(IViewPort viewPort);

	string ToolTip(IViewPort viewPort);
}
