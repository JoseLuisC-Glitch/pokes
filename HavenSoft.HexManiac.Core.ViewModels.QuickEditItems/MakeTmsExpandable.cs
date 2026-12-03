using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>
/// The default implementation of converting a TM item ID to a TM move ID is to use an item offset.
/// This means that all the TM and HM moves are stored in a single list, and all the TM/HM items must be sequential.
///
/// MakingTmsExpandable will change the implementation to be based on item names instead.
/// So 'TM30' will use the 30th move in the tmmove table, no matter which item number it is.
/// To make this work for arbitrary numbers of TMs and HMs, HM moves/compatibility are split out into a separate table.
/// This requires updating 2 tables and 6 functions.
/// </summary>
public class MakeTmsExpandable : IQuickEditItem
{
	public const string HmCompatibility = "hmcompatibility";

	private readonly Dictionary<string, int> SetText = new Dictionary<string, int> { ["BPRE0"] = 36228 };

	private readonly Dictionary<string, int> ReadPokeData = new Dictionary<string, int>
	{
		["BPRE0"] = 261096,
		["BPGE0"] = 261096,
		["AXVE0"] = 248672,
		["AXPE0"] = 248672,
		["BPEE0"] = 435480
	};

	private readonly Dictionary<string, int[]> MagicBufferStrings = new Dictionary<string, int[]> { ["BPRE0"] = new int[5] { 4286207, 4600184, 4284966, 4600188, 4286211 } };

	private readonly Dictionary<string, int> CanPokemonLearnTmOrHmMove = new Dictionary<string, int>
	{
		["BPRE0"] = 277548,
		["BPGE0"] = 277548,
		["AXVE0"] = 263028,
		["AXPE0"] = 263028,
		["BPEE0"] = 450572
	};

	private readonly Dictionary<string, int> IsMoveHmMove2 = new Dictionary<string, int>
	{
		["BPRE0"] = 278968,
		["BPEE0"] = 452612
	};

	private readonly Dictionary<string, int> Special0x196 = new Dictionary<string, int>
	{
		["BPRE0"] = 837836,
		["BPEE0"] = 1284288
	};

	private readonly Dictionary<string, int> GetBattleMoveFromItemNumber = new Dictionary<string, int>
	{
		["BPRE0"] = 1202808,
		["BPEE0"] = 1797372
	};

	private readonly Dictionary<string, int> IsMoveHmMove1 = new Dictionary<string, int>
	{
		["BPRE0"] = 1202832,
		["BPEE0"] = 1797396
	};

	private readonly Dictionary<string, int> BufferTmHmNameForMenu = new Dictionary<string, int> { ["BPRE0"] = 1252680 };

	private readonly Dictionary<string, int> ConvertItemPointerToTmHmBattleMoveId;

	private readonly Dictionary<string, int> IsItemTmHm;

	private readonly Dictionary<string, int> ParseNumber;

	private readonly Dictionary<string, int> ReadBitArray;

	private readonly Dictionary<string, int> IsItemTmHm2;

	public string Name => "Make TMs Expandable";

	public string Description => "The initial games are limited to have no more than 64 TMs+HMs." + Environment.NewLine + "This change will allow you to freely add new TMs, up to 256." + Environment.NewLine + "It will also split TMs and HMs into separate lists, making them easier to manage." + Environment.NewLine + "After this change, TM moves are based on the name given to the TM/HM instead of the item index." + Environment.NewLine + "For example, an item named 'TM30' will use the 30th move in the 'data.pokemon.moves.tms' table.";

	public string WikiLink
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public event EventHandler CanRunChanged;

	public MakeTmsExpandable()
	{
		ConvertItemPointerToTmHmBattleMoveId = new Dictionary<string, int>();
		IsItemTmHm = new Dictionary<string, int>();
		ParseNumber = new Dictionary<string, int>();
		ReadBitArray = new Dictionary<string, int>();
		IsItemTmHm2 = new Dictionary<string, int>();
		foreach (KeyValuePair<string, int> pair in IsMoveHmMove2)
		{
			ReadBitArray.Add(pair.Key, pair.Value + 36);
		}
		foreach (KeyValuePair<string, int> pair2 in Special0x196)
		{
			ParseNumber.Add(pair2.Key, pair2.Value + 48);
		}
		foreach (KeyValuePair<string, int> pair3 in IsMoveHmMove1)
		{
			IsItemTmHm.Add(pair3.Key, pair3.Value + 8);
		}
		foreach (KeyValuePair<string, int> pair4 in BufferTmHmNameForMenu)
		{
			ConvertItemPointerToTmHmBattleMoveId.Add(pair4.Key, pair4.Value + 108);
		}
		foreach (KeyValuePair<string, int> pair5 in ConvertItemPointerToTmHmBattleMoveId)
		{
			IsItemTmHm2.Add(pair5.Key, pair5.Value + 36);
		}
	}

	public bool CanRun(IViewPort viewPortInterface)
	{
		if (!(viewPortInterface is ViewPort viewPort))
		{
			return false;
		}
		IDataModel model = viewPort.Model;
		int tmmoves = model.GetAddressFromAnchor(viewPort.CurrentChange, -1, "data.pokemon.moves.tms");
		int hmmoves = model.GetAddressFromAnchor(viewPort.CurrentChange, -1, "data.pokemon.moves.hms");
		int tmcompatibility = model.GetAddressFromAnchor(viewPort.CurrentChange, -1, "data.pokemon.moves.tmcompatibility");
		if (tmmoves == -134217728 || hmmoves == -134217728 || tmcompatibility == -134217728)
		{
			return false;
		}
		ArrayRun obj = model.GetNextRun(tmmoves) as ArrayRun;
		if (obj == null || obj.ElementCount != 58)
		{
			return false;
		}
		ArrayRun obj2 = model.GetNextRun(hmmoves) as ArrayRun;
		if (obj2 == null || obj2.ElementCount != 8)
		{
			return false;
		}
		return true;
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		ViewPort viewPort = (ViewPort)viewPortInterface;
		string gameCode = viewPort.Model.GetGameCode();
		SplitTmsHms(viewPort);
		InsertCanPokemonLearnTmOrHmMove(viewPort, gameCode);
		InsertIsMoveHmMove2(viewPort, gameCode);
		InsertReadBitArray(viewPort, gameCode);
		InsertSpecial196(viewPort, gameCode);
		InsertParseNumber(viewPort, gameCode);
		InsertGetBattleMoveFromItemNumber(viewPort, gameCode);
		InsertIsMoveHmMove1(viewPort, gameCode);
		InsertIsItemTmHm(viewPort, gameCode);
		InsertBufferTmHmNameForMenu(viewPort, gameCode);
		InsertConvertItemPointerToTmHmBattleMoveId(viewPort, gameCode);
		InsertIsItemTmHm2(viewPort, gameCode);
		PatchItemRemovalFunctions(viewPort, gameCode);
		CanRunChanged?.Invoke(this, EventArgs.Empty);
		return Task.FromResult(ErrorInfo.NoError);
	}

	/// <summary>
	/// Before we do any code changes, split the TMs and HMs into two separate lists.
	/// </summary>
	private void SplitTmsHms(ViewPort viewPort)
	{
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.CurrentChange;
		int compatibilityAddress = model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tmcompatibility");
		int tmMovesAddress = model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tms");
		ArrayRun table = (ArrayRun)model.GetNextRun(compatibilityAddress);
		model.ClearFormat(token, table.Start, table.Length);
		byte[] newTableData = new byte[table.ElementCount];
		for (int i = 0; i < table.ElementCount; i++)
		{
			int index = table.Start + 6 + i * table.ElementLength;
			int hmCompatibility = model.ReadMultiByteValue(index, 2) >> 2;
			newTableData[i] = (byte)hmCompatibility;
			byte lowValue = (byte)(model[index] & 3);
			token.ChangeData(model, index, lowValue);
			token.ChangeData(model, index + 1, 0);
		}
		for (int j = 1; j < table.ElementCount; j++)
		{
			int a = table.Start + j * (table.ElementLength - 1);
			int b = table.Start + j * table.ElementLength;
			for (int k = 0; k < table.ElementLength - 1; k++)
			{
				token.ChangeData(model, a + k, model[b + k]);
			}
		}
		int hmStart = table.Start + table.Length - table.ElementCount;
		for (int l = 0; l < table.ElementCount; l++)
		{
			token.ChangeData(model, hmStart + l, newTableData[l]);
		}
		table = (ArrayRun)model.GetNextRun(tmMovesAddress);
		table = table.Append(token, -8);
		model.ObserveAnchorWritten(token, "data.pokemon.moves.tms", table);
		for (int m = 0; m < 8; m++)
		{
			model.WriteMultiByteValue(table.Start + table.Length + m * 2, 2, token, 0);
		}
		viewPort.Edit($"@{compatibilityAddress:X6} ^{"data.pokemon.moves.tmcompatibility"}[pokemon|b[]{"data.pokemon.moves.tms"}]{"data.pokemon.names"} ");
		viewPort.Edit($"@{hmStart:X6} ^{"hmcompatibility"}[pokemon|b[]{"data.pokemon.moves.hms"}]{"data.pokemon.names"} ");
	}

	private IReadOnlyList<byte> Compile(ViewPort viewPort, int start, string[] code)
	{
		return viewPort.Tools.CodeTool.Parser.Compile(viewPort.CurrentChange, viewPort.Model, start, code);
	}

	private void InsertCanPokemonLearnTmOrHmMove(ViewPort viewPort, string game)
	{
		IDataModel model = viewPort.Model;
		int start = CanPokemonLearnTmOrHmMove[game];
		int length = 88;
		model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = $"\r\nCanPokemonLearnTmOrHmMove:\r\n    push lr, {{r4-r5}}\r\n    mov  r4, r1\r\n    mov  r1, #65\r\n    mov  r2, #0\r\n    bl   <{ReadPokeData[game]:X6}>\r\n    add  r4, #250\r\n    add  r4, #39\r\n    mov  r2, #210\r\n    add  r2, #202\r\n    cmp  r0, r2\r\n    beq  <Fail>\r\n    mov  r5, r0\r\n    mov  r0, r4\r\n    bl   <{IsItemTmHm[game]:X6}>\r\n    cmp  r1, #0\r\n    beq  <Fail>\r\n    mov  r4, r1\r\n    add  r0, #2\r\n    bl   <{ParseNumber[game]:X6}>\r\n    sub  r0, #1\r\n    mov  r1, r5\r\n    cmp  r4, #1\r\n    beq  <CheckTmCompatibility>\r\nCheckHmCompatibility:\r\n    ldr  r2, [pc, <HmCompatibilityTable>]\r\n    ldr  r3, [pc, <HmMoveCount>]\r\n    b    <UseTables>\r\nCheckTmCompatibility:\r\n    ldr  r2, [pc, <TmCompatibilityTable>]\r\n    ldr  r3, [pc, <TmMoveCount>]\r\nUseTables:\r\n    bl   <{ReadBitArray[game]:X6}>\r\n    b    <End>\r\nFail:\r\n    mov   r0, #0\r\nEnd:\r\n    pop   pc, {{r4-r5}}\r\nHmCompatibilityTable:\r\n    .word <hmcompatibility>\r\nHmMoveCount:\r\n    .word 00\r\nTmCompatibilityTable:\r\n    .word <{"data.pokemon.moves.tmcompatibility"}>\r\nTmMoveCount:\r\n    .word 00\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		viewPort.Edit($"@{start + bytes.Count - 16:X6} <> ::{"data.pokemon.moves.hms"} <> ::{"data.pokemon.moves.tms"} ");
	}

	private void InsertIsMoveHmMove2(ViewPort viewPort, string game)
	{
		int start = IsMoveHmMove2[game];
		int length = 60;
		viewPort.Model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = "\r\nIsMoveHmMove2:\r\n    ldr   r1, [pc, <table>]\r\n    ldr   r3, [pc, <numberOfMoves>]\r\n    lsl   r3, r3, #1\r\n    add   r3, r3, r1\r\nLoop:\r\n    cmp   r1, r3\r\n    beq   <Fail>\r\n    ldrh  r2, [r1, #0]\r\n    add   r1, #2\r\n    cmp   r0, r2\r\n    bne   <Loop>\r\n    mov   r0, #1\r\n    b     <End>\r\nFail:\r\n    mov   r0, #0\r\nEnd:\r\n    bx    r14\r\ntable:\r\n    .word <data.pokemon.moves.hms>\r\nnumberOfMoves:\r\n    .word 00\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		viewPort.Edit($"@{start + bytes.Count - 8:X6} <> ::{"data.pokemon.moves.hms"} ");
	}

	private void InsertReadBitArray(ViewPort viewPort, string game)
	{
		int start = ReadBitArray[game];
		_ = viewPort.Model;
		string[] code = "\r\nReadBitArray:\r\n    add   r3, #7\r\n    lsr   r3, r3, #3\r\n    mul   r1, r3\r\n    lsr   r3, r0, #3\r\n    add   r1, r1, r3\r\n    ldrb  r1, [r1, r2]\r\n    mov   r2, #7\r\n    and   r2, r0\r\n    mov   r0, #1\r\n    lsl   r0, r2\r\n    and   r0, r1\r\n    bx    r14\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		Compile(viewPort, start, code);
	}

	private void InsertSpecial196(ViewPort viewPort, string game)
	{
		int start = Special0x196[game];
		int length = 76;
		IDataModel model = viewPort.Model;
		model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = $"\r\nSpecial196:\r\n    push  lr, {{}}\r\n    ldr   r0, [pc, <itemIDLocation>]\r\n    ldrh  r0, [r0, #0]\r\n    bl    <{GetBattleMoveFromItemNumber[game]:X6}>\r\n    cmp   r0, #0\r\n    beq   <Fail>\r\n    mov   r1, #13\r\n    mul   r1, r0\r\n    ldr   r0, [pc, <movenamesTable>]\r\n    add   r1, r1, r0\r\n    ldr   r0, [pc, <bufferLocation>]\r\n    bl    <{SetText[game]:X6}>\r\n    mov   r0, #1\r\n    b     <End>\r\nFail:\r\n    mov   r0, #0\r\nEnd:\r\n    pop   pc, {{}}\r\nmovenamesTable:\r\n    .word <{"data.pokemon.moves.names"}>\r\nitemIDLocation:\r\n    .word 020370C0\r\nbufferLocation:\r\n    .word 02021CD0\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		for (int i = bytes.Count; i < length; i++)
		{
			viewPort.CurrentChange.ChangeData(model, start + i, 0);
		}
		viewPort.Edit($"@{start + bytes.Count - 12:X6} <> ");
	}

	private void InsertParseNumber(ViewPort viewPort, string game)
	{
		int start = ParseNumber[game];
		IDataModel model = viewPort.Model;
		string[] code = "\r\nParseNumber:\r\n    mov  r2, #0\r\n    mov  r3, #10\r\nLoop:\r\n    ldrb r1, [r0, #0]\r\n    cmp  r1, #255\r\n    beq  <Done>\r\n    sub  r1, #161\r\n    mul  r2, r3\r\n    add  r2, r2, r1\r\n    add  r0, #1\r\n    b    <Loop>\r\nDone:\r\n    mov  r0, r2\r\n    bx   r14\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		for (int i = 0; i < bytes.Count; i++)
		{
			viewPort.CurrentChange.ChangeData(model, start + i, bytes[i]);
		}
	}

	private void InsertGetBattleMoveFromItemNumber(ViewPort viewPort, string game)
	{
		int start = GetBattleMoveFromItemNumber[game];
		int length = 24;
		IDataModel model = viewPort.Model;
		model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = $"\r\nGetBattleMoveFromItemNumber:\r\n    push  lr, {{}}\r\n    bl    <{IsItemTmHm[game]:X6}>\r\n    cmp   r1, #0\r\n    beq   <Fail>\r\n    bl    <{ConvertItemPointerToTmHmBattleMoveId[game]:X6}>\r\n    b     <End>\r\nFail:\r\n    mov   r0, #0\r\nEnd:\r\n    pop   pc, {{}}\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = Compile(viewPort, start, code).Count; i < length; i++)
		{
			viewPort.CurrentChange.ChangeData(model, start + i, 0);
		}
	}

	private void InsertIsMoveHmMove1(ViewPort viewPort, string game)
	{
		IDataModel model = viewPort.Model;
		int start = IsMoveHmMove1[game];
		int length = 48;
		model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = $"\r\nIsMoveHmMove1:\r\n    ldr  r1, [pc, <mainroutine>]\r\n    bx   r1\r\nmainroutine:\r\n    .word <{IsMoveHmMove2[game] + 1:X6}>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = Compile(viewPort, start, code).Count; i < length; i++)
		{
			viewPort.CurrentChange.ChangeData(model, start + i, 0);
		}
	}

	private void InsertIsItemTmHm(ViewPort viewPort, string game)
	{
		int start = IsItemTmHm[game];
		_ = viewPort.Model;
		string[] code = "\r\nIsItemTmHm:\r\n    mov  r1, #44\r\n    mul  r0, r1\r\n    ldr  r1, [pc, <ItemsTable>]\r\n    add  r0, r0, r1\r\n    ldrb r2, [r0, #1]\r\n    cmp  r2, #199\r\n    bne  <Fail>\r\n    ldrb r2, [r0, #0]\r\n    cmp  r2, #206\r\n    beq  <IsTm>\r\n    cmp  r2, #194\r\n    bne  <Fail>\r\nIsHm:\r\n    mov  r1, #2\r\n    b    <End>\r\nIsTm:\r\n    mov  r1, #1\r\n    b    <End>\r\nFail:\r\n    mov  r1, #0\r\nEnd:\r\n    bx   r14\r\nItemsTable:\r\n    .word <data.items.stats>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		viewPort.Edit($"@{start + bytes.Count - 4:X6} <> ");
	}

	private void InsertBufferTmHmNameForMenu(ViewPort viewPort, string game)
	{
		IDataModel model = viewPort.Model;
		int start = BufferTmHmNameForMenu[game];
		int length = 208;
		model.ClearFormat(viewPort.CurrentChange, start, length);
		string[] code = $"\r\nBufferTmHmNameForMenu(address, itemID):\r\n    push lr, {{r4-r5}}\r\n    mov  r4, r1\r\n    ldr  r5, [pc, <ItemsTable>]\r\n    ldr  r1, [pc, <MagicString0>]\r\n    bl   <{SetText[game]:X6}>\r\n    mov  r2, #44\r\n    mul  r2, r4\r\n    add  r5, r5, r2\r\n    ldrb r2, [r5, #0]\r\n    cmp  r2, #206\r\n    beq  <CaseTm>\r\n    ldr  r1, [pc, <MagicString1>]\r\n    bl   <{SetText[game]:X6}>\r\nCaseTm:\r\n    ldr  r1, [pc, <MagicString2>]\r\n    bl   <{SetText[game]:X6}>\r\n    add  r1, r5, #2\r\n    bl   <{SetText[game]:X6}>\r\n    ldr  r1, [pc, <MagicString3>]\r\n    bl   <{SetText[game]:X6}>\r\n    ldr  r1, [pc, <MagicString4>]\r\n    bl   <{SetText[game]:X6}>\r\n    mov  r5, r0\r\n    mov  r0, r4\r\n    bl   <{GetBattleMoveFromItemNumber[game]:X6}>\r\n    mov  r1, #13\r\n    mul  r0, r1\r\n    ldr  r1, [pc, <MovesTable>]\r\n    add  r1, r1, r0\r\n    mov  r0, r5\r\n    bl   <{SetText[game]:X6}>\r\n    pop  pc, {{r4-r5}}\r\n    nop\r\nItemsTable:\r\n    .word <{"data.items.stats"}>\r\nMagicString0:\r\n    .word <{MagicBufferStrings[game][0]:X6}>\r\nMagicString1:\r\n    .word <{MagicBufferStrings[game][1]:X6}>\r\nMagicString2:\r\n    .word <{MagicBufferStrings[game][2]:X6}>\r\nMagicString3:\r\n    .word <{MagicBufferStrings[game][3]:X6}>\r\nMagicString4:\r\n    .word <{MagicBufferStrings[game][4]:X6}>\r\nMovesTable:\r\n    .word <{"data.pokemon.moves.names"}>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		for (int i = bytes.Count; i < length; i++)
		{
			viewPort.CurrentChange.ChangeData(model, start + i, 0);
		}
		viewPort.Edit($"@{start + bytes.Count - 28:X6} <> ");
		viewPort.Edit($"@{start + bytes.Count - 4:X6} <> ");
	}

	private void InsertConvertItemPointerToTmHmBattleMoveId(ViewPort viewPort, string game)
	{
		_ = viewPort.Model;
		int start = ConvertItemPointerToTmHmBattleMoveId[game];
		string[] code = $"\r\nConvertItemPointerToTmHmBattleMoveId:\r\n    push  lr, {{r4}}\r\n    cmp   r1, #1\r\n    beq   <LoadTmTable>\r\nLoadHmTable:\r\n    ldr   r4, [pc, <HmMovesTable>]\r\n    b     <DoParse>\r\nLoadTmTable:\r\n    ldr   r4, [pc, <TmMovesTable>]\r\nDoParse:\r\n    add   r0, #2\r\n    bl    <{ParseNumber[game]:X6}>\r\n    sub   r0, #1\r\n    lsl   r0, r0, #1\r\n    ldrh  r0, [r4, r0]\r\n    pop   pc, {{r4}}\r\n    nop\r\nTmMovesTable:\r\n    .word <{"data.pokemon.moves.tms"}>\r\nHmMovesTable:\r\n    .word <{"data.pokemon.moves.hms"}>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		IReadOnlyList<byte> bytes = Compile(viewPort, start, code);
		viewPort.Edit($"@{start + bytes.Count - 8:X6} <> <> ");
	}

	private void InsertIsItemTmHm2(ViewPort viewPort, string game)
	{
		_ = viewPort.Model;
		int start = IsItemTmHm2[game];
		string[] code = $"\r\nIsItemTmHm2:\r\n    push  lr, {{r0}}\r\n    bl    <{IsItemTmHm[game]:X6}>\r\n    pop   pc, {{r0}}\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		Compile(viewPort, start, code);
	}

	private void PatchItemRemovalFunctions(ViewPort viewPort, string game)
	{
		_ = viewPort.Model;
		int deleteLocation = 631256;
		int start = 1199978;
		int length = 18;
		string[] code = $"\r\n    ldrh  r0, [r7, #0]\r\n    bl    <{IsItemTmHm[game]:X6}>\r\n    cmp   r1, #2\r\n    beq   <{start + length:X6}>\r\n    ldrh  r0, [r7, #0]\r\n    mov   r1, #1\r\n    bl    <{deleteLocation:X6}>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		Compile(viewPort, start, code);
		start = 1203316;
		length = 16;
		code = $"\r\n    mov   r0, r4\r\n    bl    <{IsItemTmHm2[game]:X6}>\r\n    cmp   r1, #2\r\n    beq   <{start + length:X6}>\r\n    mov   r1, #1\r\n    bl    <{deleteLocation:X6}>\r\n".Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		Compile(viewPort, start, code);
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
