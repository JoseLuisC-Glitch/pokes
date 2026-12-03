namespace HavenSoft.HexManiac.Core.ViewModels;

public static class TabSwitch
{
	/// <summary>What the editor does to a tab that was just selected.</summary>
	public static void Refresh(ITabContent tab)
	{
		if (tab is IRefreshOnSelect cheap)
		{
			cheap.RefreshOnSelect();
		}
		else
		{
			tab.Refresh();
		}
	}
}
