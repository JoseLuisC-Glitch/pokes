using System;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public interface IEventViewModel : IEquatable<IEventViewModel>, INotifyPropertyChanged
{
	ICommand CycleEventCommand { get; }

	ModelArrayElement Element { get; }

	string EventType { get; }

	string EventIndex { get; }

	int TopOffset { get; }

	int LeftOffset { get; }

	int X { get; set; }

	int Y { get; set; }

	IPixelViewModel EventRender { get; }

	event EventHandler EventVisualUpdated;

	event EventHandler<EventCycleDirection> CycleEvent;

	void Render(IDataModel model, LayoutModel layout);

	bool Delete();
}
