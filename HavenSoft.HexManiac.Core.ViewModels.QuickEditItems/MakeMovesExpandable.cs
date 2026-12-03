using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class MakeMovesExpandable : IQuickEditItem
{
	private const string ExpandLevelUpMovesCode = "resources/expand_levelup_moves_code.hma";

	private const byte OriginalElementLength = 13;

	private const byte NewElementLength = 17;

	public string Name => "Make Moves Expandable";

	public string Description => "Running this utility will remove the move limiters and allow for unlimited moves and effects.";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Move-Expansion-Explained";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPort)
	{
		if (!(viewPort is IEditableViewPort))
		{
			return false;
		}
		if (!File.Exists("resources/expand_levelup_moves_code.hma"))
		{
			return false;
		}
		string[] array = new string[4] { "data.pokemon.moves.levelup", "data.pokemon.moves.stats.battle", "data.pokemon.moves.names", "scripts.moves.effects" };
		foreach (string table in array)
		{
			if (viewPort.Model.GetTable(table) == null)
			{
				return false;
			}
		}
		if (viewPort.Model.GetTable("data.pokemon.moves.stats.battle").ElementContent[0].Length != 1)
		{
			return false;
		}
		int destination = viewPort.Model.GetTable("data.pokemon.moves.levelup").ReadPointer(viewPort.Model, 0);
		if (!(viewPort.Model.GetNextRun(destination) is ITableRun { ElementLength: 2 }))
		{
			return false;
		}
		return true;
	}

	public async Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		IEditableViewPort viewPort = (IEditableViewPort)viewPortInterface;
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		ThumbParser parser = viewPort.Tools.CodeTool.Parser;
		ErrorInfo error = await ExpandMoveEffects(parser, viewPort, token, 0.5);
		if (error.HasError)
		{
			return error;
		}
		error = ReplaceAll(parser, model, token, new string[3] { "mov r0, #177", "lsl r0, r0, #1", "cmp r1, r0" }, new string[3] { "mov r0, #177", "lsl r0, r0, #9", "cmp r1, r0" });
		if (error.HasError)
		{
			return error;
		}
		await viewPort.UpdateProgress(0.6);
		int storeFreeSpaceBuffer = viewPort.Model.FreeSpaceBuffer;
		viewPort.Model.FreeSpaceBuffer = 0;
		using (new StubDisposable
		{
			Dispose = () =>
			{
				viewPort.Model.FreeSpaceBuffer = storeFreeSpaceBuffer;
			}
		})
		{
			ExpandLevelUpMoveData(viewPort.Model, token);
		}
		await viewPort.UpdateProgress(0.7);
		await ExpandLevelUpMoveCode(viewPort, token, 0.7, 1.0);
		viewPort.Refresh();
		CanRunChanged?.Invoke(this, EventArgs.Empty);
		return ErrorInfo.NoError;
	}

	public static async Task<ErrorInfo> ExpandMoveEffects(ThumbParser parser, IEditableViewPort viewPort, ModelDelta token, double targetLoadingPercent)
	{
		IDataModel model = viewPort.Model;
		ITableRun table = model.GetTable("data.pokemon.moves.stats.battle");
		string[] fieldNames = table.ElementContent.Select((ArrayRunElementSegment seg) => seg.Name).ToArray();
		ErrorInfo error = await shiftField(8);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(7);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(6);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(5);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(4);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(3);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(2);
		if (error.HasError)
		{
			return error;
		}
		error = await shiftField(1);
		if (error.HasError)
		{
			return error;
		}
		error = RefactorByteToHalfWordInTable(parser, model, token, "data.pokemon.moves.stats.battle", fieldNames[0]);
		if (error.HasError)
		{
			return error;
		}
		await viewPort.UpdateProgress(targetLoadingPercent);
		foreach (OffsetPointerRun pointerRun in from address in table.PointerSources
			select model.GetNextRun(address) into pointer
			where pointer is OffsetPointerRun
			select pointer)
		{
			model.ClearFormat(token, pointerRun.Start, 4);
			model.WritePointer(token, pointerRun.Start, table.Start + 5);
			model.ObserveRunWritten(token, new OffsetPointerRun(pointerRun.Start, 5));
		}
		return ErrorInfo.NoError;
		async Task<ErrorInfo> shiftField(int i)
		{
			ErrorInfo result = RefactorMoveByteFieldInTable(parser, model, token, "data.pokemon.moves.stats.battle", fieldNames[i], i + 1);
			await viewPort.UpdateProgress((double)(9 - i) / 9.0 * targetLoadingPercent);
			return result;
		}
	}

	public static ErrorInfo RefactorMoveByteFieldInTable(ThumbParser parser, IDataModel model, ModelDelta token, string tableName, string fieldName, int newOffset)
	{
		if (!(model.GetTable(tableName) is ArrayRun table))
		{
			return new ErrorInfo("Couldn't find table " + tableName + ".");
		}
		ArrayRunElementSegment segToMove = table.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == fieldName);
		if (segToMove == null)
		{
			return new ErrorInfo($"Couldn't find field {fieldName} in {tableName}.");
		}
		if (segToMove.Length != 1)
		{
			return new ErrorInfo(fieldName + " must be a 1-byte field to refactor.");
		}
		if (newOffset >= table.ElementLength)
		{
			return new ErrorInfo($"Trying to move {fieldName} to offset {newOffset}, but the table is only {table.ElementLength} bytes wide.");
		}
		int oldFieldIndex = table.ElementContent.IndexOf(segToMove);
		int newFieldIndex = 0;
		int remainingOffset = newOffset;
		while (remainingOffset > 0)
		{
			remainingOffset -= table.ElementContent[newFieldIndex].Length;
			newFieldIndex++;
		}
		ArrayRunElementSegment segToReplace = table.ElementContent[newFieldIndex];
		if (segToReplace.Length != 1)
		{
			return new ErrorInfo(segToReplace.Name + " must be a 1-byte field to be replaced.");
		}
		int oldOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == segToMove).Sum((ArrayRunElementSegment seg) => seg.Length);
		string format = table.FormatString;
		format = format.ReplaceOne(segToMove.SerializeFormat, "#invalidtabletoken#");
		format = format.ReplaceOne(segToReplace.SerializeFormat, segToMove.SerializeFormat);
		format = format.ReplaceOne("#invalidtabletoken#", segToReplace.SerializeFormat);
		ErrorInfo error = ArrayRun.TryParse(model, format, table.Start, table.PointerSources, out ITableRun newTable);
		if (error.HasError)
		{
			return new ErrorInfo($"Failed to create a table from new format {format}: {error.ErrorMessage}.");
		}
		TupleSegment ldrbWriter = new TupleSegment(null, 5);
		foreach (int address in table.FindAllByteReads(parser, oldFieldIndex))
		{
			switch (model[address + 1] >> 3)
			{
			case 15:
				ldrbWriter.Write(model, token, address, 6, newOffset);
				break;
			case 4:
				model[address] = (byte)newOffset;
				break;
			}
		}
		for (int i = 0; i < table.ElementCount; i++)
		{
			byte value = model[table.Start + table.ElementLength * i + oldOffset];
			token.ChangeData(model, table.Start + table.ElementLength * i + oldOffset, 0);
			token.ChangeData(model, table.Start + table.ElementLength * i + newOffset, value);
		}
		model.ObserveRunWritten(token, newTable);
		return ErrorInfo.NoError;
	}

	public static ErrorInfo RefactorByteToHalfWordInTable(ThumbParser parser, IDataModel model, ModelDelta token, string tableName, string fieldName)
	{
		if (!(model.GetTable(tableName) is ArrayRun table))
		{
			return new ErrorInfo("Couldn't find table " + tableName + ".");
		}
		ArrayRunElementSegment segToGrow = table.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == fieldName);
		if (segToGrow == null)
		{
			return new ErrorInfo($"Couldn't find field {fieldName} in {tableName}.");
		}
		if (segToGrow.Length != 1)
		{
			return new ErrorInfo(fieldName + " must be a 1-byte field to refactor.");
		}
		int fieldIndex = table.ElementContent.IndexOf(segToGrow);
		if (fieldIndex + 1 == table.ElementContent.Count)
		{
			return new ErrorInfo(fieldName + " is the last field in the table.");
		}
		ArrayRunElementSegment segToReplace = table.ElementContent[fieldIndex + 1];
		if (segToReplace.Length != 1)
		{
			return new ErrorInfo(segToReplace.Name + " must be a 1-byte field to be replaced.");
		}
		int fieldOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == segToGrow).Sum((ArrayRunElementSegment seg) => seg.Length);
		if (fieldOffset % 2 != 0)
		{
			return new ErrorInfo(fieldName + " must be on an even byte address to extend to a halfword.");
		}
		string format = table.FormatString;
		string newSegFormat = segToGrow.SerializeFormat.ReplaceOne(".", ":");
		format = format.ReplaceOne(segToGrow.SerializeFormat, newSegFormat);
		format = format.ReplaceOne(segToReplace.SerializeFormat, string.Empty);
		ErrorInfo error = ArrayRun.TryParse(model, format, table.Start, table.PointerSources, out ITableRun newTable);
		if (error.HasError)
		{
			return new ErrorInfo($"Failed to create a table from new format {format}: {error.ErrorMessage}.");
		}
		TupleSegment writer = new TupleSegment(null, 5);
		List<string> allChanges = new List<string>();
		foreach (int address in table.FindAllByteReads(parser, fieldIndex))
		{
			allChanges.Add(address.ToAddress());
			writer.Write(model, token, address, 6, fieldOffset / 2);
			writer.Write(model, token, address, 11, 17);
		}
		for (int i = 0; i < table.ElementCount; i++)
		{
			_ = model[table.Start + table.ElementLength * i + fieldOffset];
			token.ChangeData(model, table.Start + table.ElementLength * i + fieldOffset + 1, 0);
		}
		model.ObserveRunWritten(token, newTable);
		return ErrorInfo.NoError;
	}

	public static ErrorInfo ReplaceAll(ThumbParser parser, IDataModel model, ModelDelta token, string[] inputCode, string[] outputCode)
	{
		IReadOnlyList<byte> search = parser.Compile(model, 0, out IReadOnlyList<IFormattedRun> newRuns, inputCode);
		IReadOnlyList<byte> replace = parser.Compile(model, 0, out newRuns, outputCode);
		if (search.Count != replace.Count)
		{
			return new ErrorInfo($"Input length ({search.Count}) doesn't match output length ({replace.Count}).");
		}
		foreach (int result in model.Find(search.ToArray()))
		{
			for (int i = 0; i < replace.Count; i++)
			{
				token.ChangeData(model, result + i, replace[i]);
			}
		}
		return ErrorInfo.NoError;
	}

	public static void ExpandLevelUpMoveData(IDataModel model, ModelDelta token)
	{
		ITableRun levelMovesTable = model.GetTable("data.pokemon.moves.levelup");
		for (int i = 0; i < levelMovesTable.ElementCount; i++)
		{
			int pokemonMovesStart = model.ReadPointer(levelMovesTable.Start + levelMovesTable.ElementLength * i);
			if (model.GetNextRun(pokemonMovesStart) is TableStreamRun pokemonMovesTable)
			{
				byte[] newData = new byte[pokemonMovesTable.ElementCount * 4];
				for (int j = 0; j < pokemonMovesTable.ElementCount; j++)
				{
					var (level, move) = PLMRun.SplitToken(model.ReadMultiByteValue(pokemonMovesTable.Start + pokemonMovesTable.ElementLength * j, 2));
					newData[j * 4] = (byte)move;
					newData[j * 4 + 1] = (byte)(move >> 8);
					newData[j * 4 + 2] = (byte)level;
					newData[j * 4 + 3] = (byte)(level >> 8);
				}
				TableStreamRun newMovesLocation = model.RelocateForExpansion(token, pokemonMovesTable, newData.Length + 7);
				int newStart;
				for (newStart = newMovesLocation.Start; newStart % 4 != 0; newStart++)
				{
				}
				model.WritePointer(token, levelMovesTable.Start + levelMovesTable.ElementLength * i, newStart);
				model.ClearFormatAndData(token, newStart, newMovesLocation.Length * 2);
				for (int k = 0; k < newData.Length; k++)
				{
					token.ChangeData(model, newStart + k, newData[k]);
				}
				for (int l = 0; l < 4; l++)
				{
					token.ChangeData(model, newStart + newData.Length + l, byte.MaxValue);
				}
				int afterThisRun = newStart + newData.Length + 4;
				model.FreeSpaceStart = Math.Max(model.FreeSpaceStart, afterThisRun);
			}
		}
		ErrorInfo errorInfo = ArrayRun.TryParse(model, "[movesFromLevel<[move:data.pokemon.moves.names level:]!FFFFFFFF>]data.pokemon.names", levelMovesTable.Start, levelMovesTable.PointerSources, out ITableRun newTableRun);
		if (errorInfo.HasError)
		{
			throw new NotImplementedException("There was an unexpected error creating the new table: " + errorInfo.ErrorMessage);
		}
		model.ObserveAnchorWritten(token, "data.pokemon.moves.levelup", newTableRun);
	}

	public static async Task ExpandLevelUpMoveCode(IEditableViewPort viewPort, ModelDelta token, double loadingStart, double loadingEnd)
	{
		string script = File.ReadAllText("resources/expand_levelup_moves_code.hma");
		await viewPort.Edit(script, loadingStart, loadingEnd);
	}

	public static void ExpandMoveNameData(IDataModel model, ModelDelta token)
	{
		ITableRun table = model.GetTable("data.pokemon.moves.names");
		table = model.RelocateForExpansion(token, table, table.ElementCount * 17);
		for (int i = table.ElementCount - 1; i >= 0; i--)
		{
			string text = table.ReadText(model, i);
			List<byte> writeBytes = model.TextConverter.Convert(text, out var _);
			while (writeBytes.Count < 17)
			{
				writeBytes.Add(0);
			}
			token.ChangeData(model, table.Start + i * 17, writeBytes.ToArray());
		}
		ArrayRun.TryParse(model, $"[name\"\"{17}]{table.ElementCount}", table.Start, table.PointerSources, out ITableRun newTable);
		model.ObserveRunWritten(token, newTable);
	}

	public static void ExpandMoveNameCode(IDataModel model, ThumbParser parser, ModelDelta token)
	{
		foreach (int source in ((ArrayRun)model.GetTable("data.pokemon.moves.names")).PointerSources)
		{
			int funcLoc = source - 2;
			while (funcLoc >= 0 && model[funcLoc] != 181)
			{
				funcLoc -= 2;
			}
			if (funcLoc < 0)
			{
				continue;
			}
			for (funcLoc += 2; funcLoc < source; funcLoc += 2)
			{
				if (model[funcLoc] == 13 && parser.Parse(model, funcLoc, 2).Trim().SplitLines()
					.Last()
					.Trim()
					.EndsWith(", #" + (byte)13))
				{
					token.ChangeData(model, funcLoc, 17);
				}
			}
		}
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
