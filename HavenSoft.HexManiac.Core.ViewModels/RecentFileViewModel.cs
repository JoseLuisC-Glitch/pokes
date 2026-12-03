using System.IO;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class RecentFileViewModel : ViewModelCore
{
	public string ShortName { get; }

	public string LongName { get; }

	public ICommand Open { get; }

	public RecentFileViewModel(string filename, ICommand open)
	{
		LongName = filename;
		ShortName = Path.GetFileNameWithoutExtension(filename);
		Open = open;
	}
}
