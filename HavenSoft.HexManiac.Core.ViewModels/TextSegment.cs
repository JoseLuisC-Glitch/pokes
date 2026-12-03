using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

public record TextSegment(int Line, int Start, int Length, SegmentType Type) : INotifyPropertyChanged
{
	public event PropertyChangedEventHandler? PropertyChanged;
}
