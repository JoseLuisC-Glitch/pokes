using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class EmptyTool : IToolViewModel, INotifyPropertyChanged
{
	public static EmptyTool Instance { get; } = new EmptyTool();

	public string Name => "None";

	public event PropertyChangedEventHandler? PropertyChanged;

	public void DataForCurrentRunChanged()
	{
	}
}
