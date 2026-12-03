using System.Dynamic;
using System.Runtime.CompilerServices;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public record TableGetter(EditorViewModel Editor)
{
	public DynamicObject this[string name]
	{
		get
		{
			ITabContent selectedTab = Editor.SelectedTab;
			IViewPort viewPort = selectedTab as IViewPort;
			if (viewPort != null)
			{
				IDataModel model = viewPort.Model;
				if (model != null)
				{
					int address = model.GetAddressFromAnchor(new ModelDelta(), -1, name);
					if (model.GetNextRun(address) is EggMoveRun eggMoveRun)
					{
						return new EggTable(model, factory, eggMoveRun);
					}
					return new ModelTable(model, address, factory);
				}
			}
			return null;
			ModelDelta factory()
			{
				return viewPort.ChangeHistory.CurrentChange;
			}
		}
	}

	[CompilerGenerated]
	protected virtual bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("Editor = ");
		builder.Append(Editor);
		return true;
	}
}
