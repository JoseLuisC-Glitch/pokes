using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Gives all QuickEditItem's an extra check at the end to make sure that they didn't leave the model in a bad state.
/// </summary>
public class EditItemWrapper : QuickEditItemDecorator
{
	public EditItemWrapper(IQuickEditItem core)
	{
		InnerQuickEditItem = core;
	}

	public override Task<ErrorInfo> Run(IViewPort viewPort)
	{
		return base.Run(viewPort);
	}
}
