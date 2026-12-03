using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class AddTilesetAnimation : IQuickEditItem
{
	private readonly IFileSystem fileSystem;

	public string Name => "Add Tileset Animation";

	public string Description => "Add a new table and code for adding animations to a map tileset." + Environment.NewLine + "Look for your new table with the name `graphics.maps.tilesets.animations. <something>.table`." + Environment.NewLine + "Look for your new animation routine with the name `graphics.maps.tilesets.animations. <something>.init`.";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Tileset-Animations-Explained";

	public event EventHandler CanRunChanged;

	public AddTilesetAnimation(IFileSystem fileSystem)
	{
		this.fileSystem = fileSystem;
	}

	public bool CanRun(IViewPort viewPort)
	{
		if (viewPort is IEditableViewPort vp)
		{
			return vp.Model.GetGameCode() == "BPRE0";
		}
		return false;
	}

	public Task<ErrorInfo> Run(IViewPort viewPort)
	{
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		string name = fileSystem.RequestText("New Animation Anchor Name", "Choose a short name for the new animation (no spaces or special characters)");
		if (name == null)
		{
			return Task.FromResult(ErrorInfo.NoError);
		}
		name = SanitizeName(viewPort, name);
		string newTableName = "graphics.maps.tilesets.animations." + name + ".table";
		int tableAddress = model.FindFreeSpace(model.FreeSpaceStart, 16) + 4;
		PokemonModel.UniquifyName(model, tableAddress, ref newTableName);
		model.WritePointer(token, tableAddress - 4, -134217728);
		model.WritePointer(token, tableAddress, tableAddress - 4);
		model.WriteMultiByteValue(tableAddress + 4, 2, token, 1);
		model.WriteMultiByteValue(tableAddress + 6, 1, token, 4);
		model.WriteMultiByteValue(tableAddress + 7, 1, token, 1);
		model.WriteMultiByteValue(tableAddress + 8, 4, token, 0);
		model.WriteMultiByteValue(tableAddress + 12, 4, token, -16843010);
		ArrayRun.TryParse(model, "[animations<`mat`> frames: timer. tiles. tileOffset::]!FEFEFEFE", tableAddress, SortedSpan<int>.None, out ITableRun tableRun);
		model.ObserveAnchorWritten(token, newTableName, tableRun);
		int callbackAddress = InsertCallback(viewPort, "graphics.maps.tilesets.animations." + name + ".callback", tableAddress);
		InsertInit(viewPort, "graphics.maps.tilesets.animations." + name + ".init", tableAddress, callbackAddress);
		viewPort.Goto.Execute(tableAddress);
		return Task.FromResult(ErrorInfo.NoError);
	}

	/// <summary>
	/// Remove all special characters, spaces, etc
	/// </summary>
	private string SanitizeName(IViewPort viewPort, string name)
	{
		List<char> characters = name.ToCharArray().Where(char.IsLetterOrDigit).ToList();
		if (characters.Count == 0)
		{
			characters.AddRange("temp");
		}
		string candidate = new string(characters.ToArray()).ToLower();
		PokemonModel.UniquifyName(viewPort.Model, viewPort.Model.FreeSpaceStart, ref candidate);
		return candidate;
	}

	private int InsertCallback(IViewPort viewPort, string callbackName, int tableAddress)
	{
		string gameCode = viewPort.Model.GetGameCode();
		if (gameCode == "BPRE0")
		{
			int num = 1984132;
			int mod = num;
			if (gameCode == "BPRE0")
			{
				num = 458500;
				int appendTilesetAnimToBuffer = num;
				IDataModel model = viewPort.Model;
				ModelDelta token = viewPort.ChangeHistory.CurrentChange;
				ThumbParser parser = viewPort.Tools.CodeTool.Parser;
				int start = model.FindFreeSpace(model.FreeSpaceStart, 128);
				string code = $"\r\npush {{r4-r7, lr}}\r\n\r\nldr   r4, =<{tableAddress:X6}>  @ r4 is the item\r\nsub   r4, #12\r\nldr   r5, =0xFEFEFEFE           @ r5 is the end token\r\nmov   r6, r0                    @ r6 is the timer\r\n                                @ r7 is reserved for long branch-link\r\nloop:\r\n  add  r4, #12\r\n\r\n  @ if end of table, break\r\n  ldr  r0, [r4, #0] @ check end of table\r\n  cmp  r0, r5\r\n  beq  <end>\r\n\r\n  @ verify that timer is a multiple of the proper power of 2 (item.timer)\r\n  mov  r0, #1\r\n  ldrb r1, [r4, #6] @ item.timer\r\n  lsl  r0, r1\r\n  sub  r0, #1\r\n  and  r0, r6\r\n  cmp  r0, #0\r\n  bne  <loop>\r\n\r\n  @ arg0 = the current animation frame graphics\r\n  mov  r0, r6\r\n  lsr  r0, r1\r\n  ldrh r1, [r4, #4] @ item.frames\r\n  ldr  r7, =<{mod:X6}>\r\n  bl   <long_branch>                   @ r0 %= r1\r\n  lsl  r0, #2\r\n  ldr  r2, [r4, #0] @ item.frame\r\n  ldr  r0, [r2, r0]\r\n\r\n  @ arg1 = the address to apply the tiles, in RAM\r\n  ldr  r1, [r4, #8] @ item.tileOffset\r\n  lsl  r1, #5\r\n  ldr  r2, =0x6000000\r\n  add  r1, r2\r\n\r\n  @ arg2 = the number of bytes to copy from ROM to RAM\r\n  ldrb r2, [r4, #7] @ item.tiles\r\n  lsl  r2, #5\r\n\r\n  @ AppendTilesetAnimToBuffer(arg0, arg1, arg2)\r\n  ldr  r7, =<{appendTilesetAnimToBuffer:X6}>\r\n  bl   <long_branch>\r\n  b    <loop>\r\n\r\nend:\r\npop  {{r4-r7, pc}}\r\nlong_branch:\r\n  add r7, #1\r\n  bx r7\r\n";
				parser.Compile(token, model, start, code.SplitLines());
				PokemonModel.UniquifyName(model, start, ref callbackName);
				model.ObserveAnchorWritten(token, callbackName, new NoInfoRun(start + 1));
				return start;
			}
			throw new NotImplementedException();
		}
		throw new NotImplementedException();
	}

	private int InsertInit(IViewPort viewPort, string initName, int tableAddress, int callbackAddress)
	{
		int sPrimaryTilesetAnimCounter = 50335662;
		int sPrimaryTilesetAnimCounterMax = 50335664;
		int sPrimaryTilesetAnimCallback = 50335672;
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		ThumbParser parser = viewPort.Tools.CodeTool.Parser;
		int start = model.FindFreeSpace(model.FreeSpaceStart, 128);
		string code = $"\r\npush {{lr}}\r\n\r\n@ sPrimaryTilesetAnimCounter = 0\r\nldr   r0, =0x{sPrimaryTilesetAnimCounter:X8}\r\nmov   r1, #0\r\nstrh  r1, [r0, #0]\r\n\r\n@ sPrimaryTilesetAnimCounterMax = 1 << table.Max(.timer)\r\nldr   r2, =0x08{tableAddress:X6}\r\nsub   r2, #12\r\nldr   r3, =0xFEFEFEFE\r\nloop1:\r\n  add  r2, #12\r\n  ldr  r0, [r2, #0]\r\n  cmp  r0, r3\r\n  beq  <done_loop1>\r\n  ldrb r0, [r2, #6]\r\n  cmp  r0, r1\r\n  blt  <loop1>\r\n  mov  r1, r0\r\ndone_loop1:\r\nmov   r0, #1\r\nlsl   r0, r1\r\nmov   r1, r0\r\n\r\n@ sPrimaryTilesetAnimCounterMax *= table.Each(.frames)\r\nldr   r2, =0x08{tableAddress:X6}\r\nsub   r2, #12\r\nloop2:\r\n  add  r2, #12\r\n  ldr  r0, [r2, #0]\r\n  cmp  r0, r3\r\n  beq  <done_loop2>\r\n  ldrh r0, [r2, #4]\r\n  mul  r1, r0\r\n  b <loop2>\r\ndone_loop2:\r\nldr   r0, =0x{sPrimaryTilesetAnimCounterMax:X8}\r\nstrh  r1, [r0, #0]\r\n\r\n@ sPrimaryTilesetAnimCallback = TilesetAnim_Custom\r\nldr   r0, =0x{sPrimaryTilesetAnimCallback:X8}\r\nldr   r1, =<{callbackAddress + 1:X6}>\r\nstr   r1, [r0, #0]\r\n\r\npop   {{pc}}\r\n";
		parser.Compile(token, model, start, code.SplitLines());
		PokemonModel.UniquifyName(model, start, ref initName);
		model.ObserveAnchorWritten(token, initName, new NoInfoRun(start + 1));
		return start;
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
