using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ColumnHeader : ViewModelCore
{
	private bool isSelected;

	public string ColumnTitle { get; }

	public int ByteWidth { get; }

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

	public ColumnHeader(string title, int byteWidth = 1, bool isSelected = false)
	{
		ColumnTitle = title;
		ByteWidth = byteWidth;
	}
}
