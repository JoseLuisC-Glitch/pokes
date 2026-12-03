using System;
using System.IO;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>
/// Utilities &gt; Misc &gt; "Apply CUBE".
/// Turns the unmodified Pokemon Emerald (USA, Europe) ROM that is open in the current tab into CUBE (pokeemerald-expansion, built with all of its features)
/// by applying the BPS patch that ships with the program, and loads CUBE's HexManiac metadata (the .toml that ships with the program) for the result.
///
/// It works like "Apply HUBOL DPE CFRU": it applies to the ROM that is open, and the menu item is grayed out unless that ROM is the one the patch was made for.
/// Unlike HUBOL it does not save by itself: the tab shows CUBE (32 MB, with its anchors and tables) and is marked as changed,
/// so the user decides between File &gt; Save (replaces the ROM and its .toml) and File &gt; Save As (keeps the original untouched).
/// A 32 MB change can not be recorded in the undo history, so there is no undo; closing the tab without saving takes it back.
/// </summary>
public class ApplyCubePatch : IQuickEditItem
{
	private readonly EditorViewModel editor;

	private readonly ICubeResources resources;

	private readonly VanillaRomSpec vanilla;

	private bool running;

	private bool statusShown;

	private WeakReference<byte[]> checkedData;

	private long checkedStamp;

	private bool checkedResult;

	public string Name => "Apply CUBE";

	public string Description => "Cradi's Ultimate Build of Emerald (CUBE).\r\n\r\nTurns the Pokemon Emerald (USA, Europe) ROM that is open in this tab into CUBE: the pokeemerald-expansion based build, with all of its features. It also loads CUBE's HexManiac metadata (the .toml file), so its tables and names show up right away.\r\n\r\nNothing is written to disk yet. The tab becomes CUBE (32 MB) and is marked as changed: File > Save replaces your ROM (and its .toml) with CUBE, File > Save As keeps your original ROM. Undo can not take CUBE back out; to go back, close the tab without saving.\r\n\r\nThis is only available while the open ROM is an unmodified Pokemon Emerald (USA, Europe).";

	public string WikiLink => string.Empty;

	public event EventHandler CanRunChanged;

	public ApplyCubePatch(EditorViewModel editor, ICubeResources resources = null, VanillaRomSpec vanilla = null)
	{
		this.editor = editor;
		this.resources = resources ?? new ShippedCubeResources();
		this.vanilla = vanilla ?? VanillaRomSpec.EmeraldUsV10;
	}

	/// <summary>
	/// True if the tab holds exactly the ROM that the CUBE patch was made for: same length, same game code and same content.
	/// The length and the game code are looked at first, because every other file fails them without being read.
	/// An already patched CUBE ROM, an expanded or edited Emerald, FireRed, Ruby and so on are all "no".
	/// </summary>
	public bool CanRun(IViewPort viewPort)
	{
		if (!(viewPort is ViewPort { Model: var model }))
		{
			return false;
		}
		byte[] data = model?.RawData;
		if (data == null || data.Length != vanilla.Length)
		{
			return false;
		}
		if (EmeraldRomCheck.ReadGameCode(data) != vanilla.GameCode)
		{
			return false;
		}
		long stamp = ModelEditStamp.Current;
		if (stamp == checkedStamp && checkedData != null && checkedData.TryGetTarget(out byte[] known) && data == known)
		{
			return checkedResult;
		}
		bool result = ((vanilla.Crc32 != 0) ? (Patcher.CalcCRC32(data) == (int)vanilla.Crc32) : EmeraldRomCheck.Check(data, vanilla).IsVanilla);
		checkedData = new WeakReference<byte[]>(data);
		checkedStamp = stamp;
		checkedResult = result;
		return result;
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}

	public async Task<ErrorInfo> Run(IViewPort viewPort)
	{
		if (running)
		{
			return new ErrorInfo("CUBE is already being applied.", isWarningLevel: true);
		}
		running = true;
		statusShown = false;
		ErrorInfo result;
		try
		{
			result = await RunInternal(viewPort);
		}
		catch (Exception ex)
		{
			result = new ErrorInfo("Could not apply CUBE: " + ex.Message);
		}
		finally
		{
			running = false;
		}
		if (statusShown && (!result.HasError || !result.IsWarning))
		{
			editor.ShowStatus(string.Empty);
		}
		return result;
	}

	private async Task<ErrorInfo> RunInternal(IViewPort viewPort)
	{
		IWorkDispatcher dispatcher = editor.Singletons.WorkDispatcher;
		if (!(viewPort is ViewPort { Model: not null } tab))
		{
			return new ErrorInfo("Apply CUBE works on the ROM that is open in the current tab. Open a Pokemon Emerald (USA, Europe) ROM first.");
		}
		await dispatcher.WaitForRenderingAsync();
		byte[] patchFile = resources.ReadPatch();
		string[] tomlLines = resources.ReadToml();
		if (patchFile == null || tomlLines == null)
		{
			return new ErrorInfo($"The CUBE files are missing: '{"cube_emerald.bps.gz"}' and '{"cube_emerald.toml"}' were not found in{Environment.NewLine}" + resources.Location + Environment.NewLine + "They come with the release version of this program (in its 'resources' folder). Development builds do not include them.");
		}
		byte[] patch = BpsPatch.DecompressIfGzip(patchFile);
		BpsInfo info = BpsPatch.ReadInfo(patch);
		if (info == null)
		{
			return new ErrorInfo("The CUBE patch that comes with this program is damaged (it is not a BPS patch).");
		}
		byte[] data = tab.Model.RawData;
		RomCheckResult check = EmeraldRomCheck.Check(data, vanilla, info);
		if (!check.IsVanilla)
		{
			return new ErrorInfo(check.Message);
		}
		if (!tab.ChangeHistory.IsSaved)
		{
			return new ErrorInfo("This tab has changes that are not saved yet (for example names or formats you added). Applying CUBE replaces everything in the tab," + Environment.NewLine + "so save them first (File > Save) or close the tab and open the ROM again, then run Apply CUBE.");
		}
		int sourceCrc = Patcher.CalcCRC32(data);
		byte[] source = (byte[])data.Clone();
		statusShown = true;
		editor.ShowStatus($"Applying CUBE to {Path.GetFileName(tab.FileName)} ({FormatMegabytes(info.TargetSize)}), this takes a few seconds...");
		BpsApplyResult applied = null;
		await dispatcher.RunBackgroundWork(() =>
		{
			applied = BpsPatch.Apply(patch, source);
		});
		if (!applied.Success)
		{
			return new ErrorInfo("Could not build CUBE: " + applied.Message);
		}
		CubeErrorScreen.Disable(applied.Target);
		if (tab.Model.RawData != data || Patcher.CalcCRC32(tab.Model.RawData) != sourceCrc || !tab.ChangeHistory.IsSaved)
		{
			return new ErrorInfo("The ROM in this tab was changed while CUBE was being built, so nothing was applied. Run Apply CUBE again.");
		}
		string fileName = Path.GetFileName(tab.FileName);
		if (editor.ReplaceRomTab(tab, applied.Target, tomlLines) == null)
		{
			return new ErrorInfo("The tab was closed while CUBE was being built, so nothing was applied.");
		}
		string screen = (CubeErrorScreen.IsDisabled(applied.Target) ? " The in-game error screen is off." : " (The in-game error screen was not found in this build, so it could not be turned off.)");
		return new ErrorInfo($"Applied CUBE to {fileName} ({FormatMegabytes(applied.Target.Length)}). It is not saved yet: File > Save replaces {fileName} with CUBE, File > Save As keeps your original. " + "Close the tab without saving to go back." + screen, isWarningLevel: true);
	}

	private static string FormatMegabytes(long length)
	{
		if (length >= 1048576)
		{
			return $"{length >> 20} MB";
		}
		return $"{length:N0} bytes";
	}
}
