using System;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public abstract class TableCellViewModel : ViewModelCore
{
	protected readonly ViewPort viewPort;

	protected readonly Action raiseDataChanged;

	public string Name { get; }

	public int Start { get; protected set; }

	public int Length { get; }

	protected TableCellViewModel(ViewPort viewPort, string name, int start, int length, Action raiseDataChanged)
	{
		this.viewPort = viewPort;
		Name = name;
		int num = (Start = start);
		Length = length;
		this.raiseDataChanged = raiseDataChanged;
	}

	/// <summary>
	/// Copies the data of another cell for the same field: the boxes themselves stay, the callbacks stay.
	/// </summary>
	public abstract bool TryCopy(TableCellViewModel other);

	/// <summary>
	/// The same follow-up every table tool field does after a write: tell the table about the change.
	/// </summary>
	protected void NotifyTable()
	{
		if (viewPort.Model.GetNextRun(Start) is ITableRun table && table.Start <= Start)
		{
			ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(Start);
			ErrorInfo info = table.NotifyChildren(viewPort.Model, viewPort.CurrentChange, offsets.ElementIndex, offsets.SegmentIndex);
			if (info.HasError && info.IsWarning)
			{
				viewPort.RaiseMessage(info.ErrorMessage);
			}
			else if (info.HasError)
			{
				viewPort.RaiseError(info.ErrorMessage);
			}
		}
	}
}
