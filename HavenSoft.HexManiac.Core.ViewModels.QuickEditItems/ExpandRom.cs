using System;
using System.Globalization;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class ExpandRom : IQuickEditItem
{
	public string Name => "Expand Rom";

	public string Description => "Change the size of the gba file (make it bigger or smaller)." + Environment.NewLine + "Warning: Decreasing the size of your ROM will permanently delete some data." + Environment.NewLine + "Edit your ROM size carefully!";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Rom-Expansion-Explained";

	public IFileSystem FileSystem { get; }

	public event EventHandler CanRunChanged;

	public ExpandRom(IFileSystem fs)
	{
		FileSystem = fs;
	}

	public bool CanRun(IViewPort viewPort)
	{
		if (viewPort is IEditableViewPort)
		{
			return viewPort.FileName.EndsWith(".gba");
		}
		return false;
	}

	public Task<ErrorInfo> Run(IViewPort viewPort)
	{
		IEditableViewPort editableViewPort = (IEditableViewPort)viewPort;
		string text = FileSystem.RequestText("New File Length", Environment.NewLine.Join(new string[3] { "What length would you like to expand your file to?", "If you choose a length shorter than the current length, the file will be truncated.", "Enter a number of bytes (hexadecimal) or megabytes (decimal)." }));
		if (string.IsNullOrEmpty(text))
		{
			return Task.FromResult(ErrorInfo.NoError);
		}
		if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var length))
		{
			return Task.FromResult(new ErrorInfo(text + " is not a valid hex length"));
		}
		if (length < 1)
		{
			length = 1u;
		}
		if (length < 1048576)
		{
			if (!uint.TryParse(text, out length))
			{
				return Task.FromResult(new ErrorInfo("The file must be at least 0x100_000 bytes long."));
			}
			length *= 1048576;
		}
		if (length > 33554432)
		{
			return Task.FromResult(new ErrorInfo("GBA games can only be 0x2_000_000 bytes (32 MB) long."));
		}
		viewPort.Model.ExpandData(editableViewPort.ChangeHistory.CurrentChange, (int)(length - 1));
		viewPort.Model.ClearFormat(editableViewPort.ChangeHistory.CurrentChange, (int)length, (int)(editableViewPort.Model.Count - length));
		viewPort.Model.ContractData(editableViewPort.ChangeHistory.CurrentChange, (int)(length - 1));
		viewPort.Refresh();
		return Task.FromResult(ErrorInfo.NoError);
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
