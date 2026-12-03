namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TableColumnViewModel
{
	public string Header { get; }

	public double Width { get; }

	public TableColumnViewModel(string header, double width)
	{
		Header = header;
		Width = width;
	}
}
