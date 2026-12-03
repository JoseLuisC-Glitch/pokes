using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class Shortcuts : ViewModelCore
{
	private StubCommand displayAsEventScript;

	private StubCommand displayAsText;

	private StubCommand displayAsSprite;

	private StubCommand displayAsColorPalette;

	public ViewPort ViewPort { get; }

	public ICommand DisplayAsEventScript => StubCommand(ref displayAsEventScript, ExecuteDisplayAsEventScript, CanExecuteDisplayAs);

	public ICommand DisplayAsText => StubCommand(ref displayAsText, ExecuteDisplayAsText, CanExecuteDisplayAs);

	public ICommand DisplayAsSprite => StubCommand(ref displayAsSprite, ExecuteDisplayAsSprite, CanExecuteDisplayAs);

	public ICommand DisplayAsColorPalette => StubCommand(ref displayAsColorPalette, ExecuteDisplayAsColorPalette, CanExecuteDisplayAs);

	public Shortcuts(ViewPort viewPort)
	{
		ViewPort = viewPort;
	}

	private bool CanExecuteDisplayAs()
	{
		int spot = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
		IFormattedRun nextRun = ViewPort.Model.GetNextRun(spot);
		if (nextRun.Start <= spot)
		{
			return nextRun is NoInfoRun;
		}
		return true;
	}

	private void ExecuteDisplayAsEventScript()
	{
		ViewPort.Tools.CodeTool.IsEventScript.Execute();
		ViewPort.Refresh();
		ViewPort.UpdateToolsFromSelection(ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart));
	}

	private void ExecuteDisplayAsText()
	{
		ViewPort.IsText.Execute();
	}

	private void ExecuteDisplayAsSprite()
	{
		ViewPort.Tools.SpriteTool.IsSprite.Execute();
	}

	private void ExecuteDisplayAsColorPalette()
	{
		ViewPort.Tools.SpriteTool.IsPalette.Execute();
	}
}
