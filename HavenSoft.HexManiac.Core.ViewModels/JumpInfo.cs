namespace HavenSoft.HexManiac.Core.ViewModels;

public class JumpInfo
{
	public int ViewStart { get; }

	public int SelectionStart { get; }

	public ITabContent Tab { get; }

	public JumpInfo(int viewStart, int selectionStart, ITabContent tab = null)
	{
		ViewStart = viewStart;
		SelectionStart = selectionStart;
		Tab = tab;
	}
}
