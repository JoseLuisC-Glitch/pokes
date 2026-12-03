using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>
/// Utilities &gt; Misc &gt; "Apply CUBE optimization", right under "Apply CUBE".
/// Shown only for CUBE ROMs; available for a CUBE from before the optimization, grayed out ("already optimized") for an optimized one.
///
/// It works on the ROM in the tab, edited or not, through HexManiac's own knowledge of the ROM (its .toml):
/// every LZ77-compressed asset the metadata knows (Pokemon/trainer pics, OW sprites, tilesets, tilemaps, item icons, ...) is re-encoded with the
/// optimal LZ77 parse that the optimized CUBE build uses. The pictures stay exactly the same (each new stream is checked to decompress to the very same bytes
/// before it is written), the pointers stay the same (each stream keeps its address), and the bytes that are no longer needed become free space (0xFF).
/// Then it writes the optimized marker. It needs no patch file, so it also works on ROMs the user has edited.
///
/// Safety: the ROM file on disk must match the tab (save first); a backup copy of the ROM and its .toml is written next to it before anything changes;
/// every change is one undo step; nothing is saved to disk (File &gt; Save does that).
/// </summary>
public class ApplyCubeOptimization : IQuickEditItem, IQuickEditMenuState
{
	public const string BackupSuffix = ".before-cube-optimization";

	private readonly EditorViewModel editor;

	private readonly IFileSystem fileSystem;

	private bool running;

	private WeakReference<byte[]> checkedData;

	private long checkedStamp;

	private CubeRomState checkedState;

	public string Name => "Apply CUBE optimization";

	public string Description => "Makes a CUBE ROM from an earlier release smaller, without changing anything in the game.\r\n\r\nEvery compressed graphic that HexManiac knows in this ROM (Pokemon and trainer pictures, overworld sprites, tilesets, tilemaps, item icons, ...) is compressed again with the better LZ77 encoder that the optimized CUBE build uses. The pictures stay exactly the same (each one is checked byte for byte before it is written) and stay where they are, so no pointer changes. The bytes that are no longer needed become free space (FF) that you can use for your own additions.\r\n\r\nIt works on edited ROMs too. Before it changes anything it saves a backup copy of your ROM and its .toml next to it (name.before-cube-optimization.gba). The change is one undo step and is not saved until you use File > Save.\r\n\r\nOnly available for CUBE ROMs from before the optimization. It is grayed out when the ROM is already optimized.";

	public string WikiLink => string.Empty;

	public event EventHandler CanRunChanged;

	public ApplyCubeOptimization(EditorViewModel editor, IFileSystem fileSystem)
	{
		this.editor = editor;
		this.fileSystem = fileSystem;
	}

	public CubeRomState GetState(IViewPort viewPort)
	{
		if (viewPort is ViewPort { Model: var model })
		{
			byte[] data = model?.RawData;
			if (data != null)
			{
				long stamp = ModelEditStamp.Current;
				if (stamp == checkedStamp && checkedData != null && checkedData.TryGetTarget(out byte[] known) && known == data)
				{
					return checkedState;
				}
				CubeRomState state = CubeOptimization.GetState(data);
				WeakReference<byte[]> weakReference = new WeakReference<byte[]>(data);
				long num = stamp;
				CubeRomState cubeRomState = state;
				checkedData = weakReference;
				checkedStamp = num;
				checkedState = cubeRomState;
				return state;
			}
		}
		return CubeRomState.NotCube;
	}

	public bool CanRun(IViewPort viewPort)
	{
		if (!running)
		{
			return GetState(viewPort) == CubeRomState.PreviousCube;
		}
		return false;
	}

	public bool IsVisible(IViewPort viewPort)
	{
		return GetState(viewPort) != CubeRomState.NotCube;
	}

	public string ToolTip(IViewPort viewPort)
	{
		return GetState(viewPort) switch
		{
			CubeRomState.OptimizedCube => "This ROM is already optimized.", 
			CubeRomState.PreviousCube => "Re-compresses this CUBE ROM's graphics with the optimized encoder (pictures stay identical) and frees the saved space.", 
			_ => "Only for CUBE ROMs.", 
		};
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}

	public async Task<ErrorInfo> Run(IViewPort viewPort)
	{
		if (running)
		{
			return new ErrorInfo("The CUBE optimization is already running.", isWarningLevel: true);
		}
		running = true;
		try
		{
			return await RunInternal(viewPort);
		}
		catch (Exception ex)
		{
			return new ErrorInfo("Could not apply the CUBE optimization: " + ex.Message + Environment.NewLine + "Nothing was changed.");
		}
		finally
		{
			running = false;
			TabChanged();
		}
	}

	private async Task<ErrorInfo> RunInternal(IViewPort viewPort)
	{
		if (viewPort is ViewPort tab)
		{
			IDataModel model = tab.Model;
			if (model != null && model.RawData != null)
			{
				byte[] data = model.RawData;
				switch (CubeOptimization.GetState(data))
				{
				case CubeRomState.NotCube:
					return new ErrorInfo("This ROM is not CUBE (its header is not 'POKEMON CUBE' / BPEE with the pokeemerald-expansion header), so nothing was changed.");
				case CubeRomState.OptimizedCube:
					return new ErrorInfo("This ROM is already optimized, so nothing was changed.", isWarningLevel: true);
				default:
				{
					if (!tab.ChangeHistory.IsSaved)
					{
						return new ErrorInfo("This tab has changes that are not saved yet. Save them first (File > Save), then run Apply CUBE optimization, so that the backup it makes is your current ROM.");
					}
					string fileName = tab.FileName;
					if (string.IsNullOrEmpty(fileName) || !fileSystem.Exists(fileName))
					{
						return new ErrorInfo("Save the ROM to a file first (File > Save As): the optimization makes a backup of the file next to it before it changes anything.");
					}
					byte[] onDisk = fileSystem.LoadFile(fileName)?.Contents;
					if (onDisk == null || !CubeOptimization.SameBytes(onDisk, data))
					{
						return new ErrorInfo(Path.GetFileName(fileName) + " on disk is not the same as the ROM in this tab (was it changed by another program?). Close the tab and open the ROM again, then run Apply CUBE optimization. Nothing was changed.");
					}
					List<(int Start, int Length)> streams = (from lZRun in model.All<LZRun>()
						where lZRun.Length > 0 && !lZRun.HasLengthErrors
						select (Start: lZRun.Start, Length: lZRun.Length)).ToList();
					byte[] snapshot = (byte[])data.Clone();
					_ = ModelEditStamp.Current;
					editor.ShowStatus($"Optimizing {Path.GetFileName(fileName)}: re-compressing {streams.Count:N0} graphics...");
					List<CubeOptimization.Recode> plan = null;
					await editor.Singletons.WorkDispatcher.RunBackgroundWork(() =>
					{
						plan = CubeOptimization.PlanRecompression(snapshot, streams);
					});
					editor.ShowStatus(string.Empty);
					if (model.RawData != data || !CubeOptimization.SameBytes(model.RawData, snapshot) || !tab.ChangeHistory.IsSaved)
					{
						return new ErrorInfo("The ROM in this tab was changed while the optimization was being prepared, so nothing was changed. Run it again.");
					}
					string backupName = BackupName(fileName);
					if (!fileSystem.Save(new LoadedFile(backupName, onDisk)) || !fileSystem.Exists(backupName))
					{
						return new ErrorInfo("Could not write the backup " + Path.GetFileName(backupName) + ", so nothing was changed.");
					}
					string[] metadata = fileSystem.MetadataFor(fileName);
					if (metadata != null)
					{
						fileSystem.SaveMetadata(backupName, metadata);
					}
					ModelDelta token = tab.ChangeHistory.CurrentChange;
					int written = 0;
					int freed = 0;
					foreach (CubeOptimization.Recode recode in plan)
					{
						if (model.GetNextRun(recode.Start) is LZRun run && run.Start == recode.Start && run.Length == recode.OldLength)
						{
							for (int i = 0; i < recode.NewData.Length; i++)
							{
								token.ChangeData(model, recode.Start + i, recode.NewData[i]);
							}
							for (int i2 = recode.NewData.Length; i2 < recode.OldLength; i2++)
							{
								token.ChangeData(model, recode.Start + i2, byte.MaxValue);
							}
							model.ObserveRunWritten(token, run.Duplicate(recode.Start, run.PointerSources));
							written++;
							freed += recode.OldLength - recode.NewData.Length;
						}
					}
					int markerAddress = model.FindFreeSpace(model.FreeSpaceStart, CubeOptimization.Marker.Count);
					if (markerAddress < 0 || markerAddress + CubeOptimization.Marker.Count > model.Count)
					{
						Revert(tab);
						return new ErrorInfo("There is no free space left for the 16 bytes of the optimized marker, so nothing was changed.");
					}
					for (int i3 = 0; i3 < CubeOptimization.Marker.Count; i3++)
					{
						token.ChangeData(model, markerAddress + i3, CubeOptimization.Marker[i3]);
					}
					model.ObserveAnchorWritten(token, "cube.optimized", new AsciiRun(model, markerAddress, CubeOptimization.Marker.Count));
					foreach (CubeOptimization.Recode recode2 in plan)
					{
						if (model.GetNextRun(recode2.Start) is LZRun run2 && run2.Start == recode2.Start && (run2.Length != recode2.NewData.Length || !new ReadOnlySpan<byte>(model.RawData, recode2.Start, recode2.NewData.Length).SequenceEqual(new ReadOnlySpan<byte>(recode2.NewData))))
						{
							Revert(tab);
							return new ErrorInfo($"The re-compressed data at {recode2.Start:X6} did not read back correctly, so the optimization was taken back. Nothing was changed.");
						}
					}
					if (CubeOptimization.GetState(model.RawData) != CubeRomState.OptimizedCube)
					{
						Revert(tab);
						return new ErrorInfo("The optimized marker could not be written, so the optimization was taken back. Nothing was changed.");
					}
					tab.ChangeHistory.ChangeCompleted();
					tab.Refresh();
					TabChanged();
					return new ErrorInfo($"Optimized {Path.GetFileName(fileName)}: {written:N0} of {streams.Count:N0} compressed graphics re-compressed, {freed:N0} bytes freed (now FF). The pictures are unchanged. A backup is in {Path.GetFileName(backupName)}. It is not saved yet: File > Save keeps it, Undo takes it back.", isWarningLevel: true);
				}
				}
			}
		}
		return new ErrorInfo("Apply CUBE optimization works on the CUBE ROM that is open in the current tab.");
	}

	private static void Revert(ViewPort tab)
	{
		tab.ChangeHistory.ChangeCompleted();
		if (tab.ChangeHistory.Undo.CanExecute(null))
		{
			tab.ChangeHistory.Undo.Execute();
		}
	}

	/// <summary>MyRom.gba -&gt; MyRom.before-cube-optimization.gba, then MyRom.before-cube-optimization (2).gba, ... if that exists.</summary>
	public string BackupName(string fileName)
	{
		string directory = Path.GetDirectoryName(fileName) ?? string.Empty;
		string name = Path.GetFileNameWithoutExtension(fileName);
		string extension = Path.GetExtension(fileName);
		if (string.IsNullOrEmpty(extension))
		{
			extension = ".gba";
		}
		string candidate = Path.Combine(directory, name + ".before-cube-optimization" + extension);
		int i = 2;
		while (fileSystem.Exists(candidate) && i < 1000)
		{
			candidate = Path.Combine(directory, $"{name}{".before-cube-optimization"} ({i}){extension}");
			i++;
		}
		return candidate;
	}
}
