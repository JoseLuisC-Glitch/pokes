using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CalculatedElementViewModelOperand : ViewModelCore
{
	public string Text { get; private set; }

	public ICommand JumpTo { get; private set; }

	public CalculatedElementViewModelOperand(string text, IViewPort viewPort, int sourceAddress)
	{
		Text = text;
		JumpTo = new StubCommand();
		if (!(viewPort.Model.GetNextRun(sourceAddress) is ITableRun table) || table.Start > sourceAddress)
		{
			return;
		}
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(sourceAddress);
		int destination = ArrayRunCalculatedSegment.CalculateSource(viewPort.Model, table, offset.ElementIndex, Text);
		if (destination != -134217728)
		{
			JumpTo = new StubCommand
			{
				Execute = (object arg) =>
				{
					viewPort.Goto.Execute(destination);
				},
				CanExecute = (object arg) => true
			};
		}
	}
}
