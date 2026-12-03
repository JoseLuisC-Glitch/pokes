using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class ApplyCFRUPatch : IQuickEditItem
{
	private const string PatchFileName = "resources/hubol_dpe_cfru.ups";

	private const int VanillaFireRedLength = 16777216;

	private const string VanillaFireRedGameCode = "BPRE0";

	private const uint VanillaFireRedCrc32 = 3716707868u;

	public EditorViewModel Editor { get; init; }

	public string Name => "Apply HUBOL DPE CFRU";

	public string Description => "Haven's Unofficial Build Of Leon's DPE/CFRU Rombase.\r\n\r\nRunning this will apply Leon's base, Dynamic Pokemon Expansion, and the Complete FireRed Upgrade to the current file.\r\n\r\nWARNING! This will save your file and make this ROM no longer vanilla!\r\n\r\nCredits to Leon for putting together the rombase with additional recommended features over the DPE/CFRU.\r\n\r\nCredits to Skeli / Ghoulslash for DPE / CFRU.\r\n\r\nPlease read the Wiki for information about how to use the included features.";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Haven's-Unofficial-Build-Of-Leon's-Dynamic-Pokemon-Expansion---Complete-FireRed-Upgrade-Rombase";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPort)
	{
		if (!(viewPort is ViewPort))
		{
			return false;
		}
		IDataModel model = viewPort.Model;
		if (model.RawData.Length != 16777216)
		{
			return false;
		}
		if (model.GetGameCode() != "BPRE0")
		{
			return false;
		}
		return Patcher.CalcCRC32(model.RawData) == -578259428;
	}

	public async Task<ErrorInfo> Run(IViewPort viewPort1)
	{
		ViewPort viewPort2 = viewPort1 as ViewPort;
		if (viewPort2 == null)
		{
			return new ErrorInfo("Selected tab is expected to be a FireRed data tab.");
		}
		IDataModel model = viewPort2.Model;
		byte[] patch = File.ReadAllBytes("resources/hubol_dpe_cfru.ups");
		Patcher.ApplyUPSPatch(model, patch, () => viewPort2.CurrentChange, ignoreChecksums: true, out var _);
		string fullFileName = viewPort2.FullFileName;
		_ = viewPort2.FileName;
		viewPort2.Save.Execute(Editor.FileSystem);
		viewPort2.Close.Execute();
		foreach (ITabContent tab in Editor.ToList())
		{
			if (tab is IViewPort vp && vp.Model == viewPort2.Model)
			{
				tab.Save.Execute();
				tab.Close.Execute();
			}
			if (tab is MapEditorViewModel me && me.ViewPort.Model == viewPort2.Model)
			{
				tab.Save.Execute();
				tab.Close.Execute();
			}
			if (tab is DexReorderTab dr && dr.Model == viewPort2.Model)
			{
				tab.Close.Execute();
			}
		}
		File.Delete(Path.ChangeExtension(fullFileName, "toml"));
		Editor.Open.Execute(Editor.FileSystem.LoadFile(fullFileName));
		return ErrorInfo.NoError;
	}

	public void TabChanged()
	{
		CanRunChanged.Raise(this);
	}
}
