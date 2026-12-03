using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

internal class CompleteCellEdit : IDataFormatVisitor
{
	private readonly IDataModel Model;

	private readonly int memoryLocation;

	private readonly string CurrentText;

	private readonly Func<ModelDelta> currentChange;

	private readonly ScrollRegion scroll;

	public bool Result { get; private set; }

	public int NewDataIndex { get; private set; }

	public bool DataMoved { get; private set; }

	public string MessageText { get; private set; }

	public string ErrorText { get; private set; }

	public HexElement NewCell { get; private set; }

	private ModelDelta CurrentChange => currentChange();

	public CompleteCellEdit(IDataModel model, ScrollRegion scroll, int memoryLocation, string currentText, Func<ModelDelta> currentChange)
	{
		Model = model;
		this.scroll = scroll;
		this.memoryLocation = memoryLocation;
		CurrentText = currentText;
		this.currentChange = currentChange;
		NewDataIndex = memoryLocation;
	}

	public void Visit(Undefined dataFormat, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(None dataFormat, byte data)
	{
		if (CurrentText.StartsWith('<'.ToString()))
		{
			if (CurrentText.Last() == '>' || CurrentText.Last() == ' ')
			{
				CompletePointerEdit();
				Result = true;
			}
		}
		else if (CurrentText.StartsWith("::"))
		{
			if (CurrentText.Last() == ' ')
			{
				CompleteWordEdit();
				Result = true;
			}
		}
		else if (CurrentText.StartsWith(":"))
		{
			if (CurrentText.Last() == ' ')
			{
				CompleteNamedConstantEdit(2);
				Result = true;
			}
		}
		else if (CurrentText.StartsWith("."))
		{
			if (CurrentText.Last() == ' ')
			{
				CompleteNamedConstantEdit(1);
				Result = true;
			}
		}
		else if (CurrentText.Length >= 2)
		{
			CompleteHexEdit(CurrentText);
			Result = true;
		}
	}

	public void Visit(UnderEdit dataFormat, byte data)
	{
		throw new NotImplementedException();
	}

	public void Visit(Pointer pointer, byte data)
	{
		if (Model.GetNextRun(memoryLocation) is ITableRun && CurrentText[0] != '<')
		{
			ErrorText = "Pointers in tables cannot be removed without removing the table.";
		}
		else
		{
			Visit((None)null, data);
		}
	}

	public void Visit(Anchor anchor, byte data)
	{
		anchor.OriginalFormat.Visit(this, data);
		if (NewCell != null)
		{
			NewCell = new HexElement(NewCell, new Anchor(NewCell.Format, anchor.Name, anchor.Format, anchor.Sources));
		}
	}

	public void Visit(SpriteDecorator sprite, byte data)
	{
		sprite.OriginalFormat.Visit(this, data);
	}

	public void Visit(StreamEndDecorator decorator, byte data)
	{
		if (CurrentText == "[]")
		{
			TableStreamRun run = (TableStreamRun)Model.GetNextRun(memoryLocation);
			int newDesiredElementCount = (memoryLocation - run.Start) / run.ElementLength;
			ITableRun newRun = run.Append(CurrentChange, newDesiredElementCount - run.ElementCount);
			Model.ObserveRunWritten(CurrentChange, newRun);
			for (int i = newRun.Length; i < run.Length; i++)
			{
				CurrentChange.ChangeData(Model, newRun.Start + i, byte.MaxValue);
			}
			int endTokenLength = run.Length - run.ElementLength * run.ElementCount;
			NewDataIndex = memoryLocation + endTokenLength;
			Result = true;
		}
		else
		{
			decorator.OriginalFormat.Visit(this, data);
		}
	}

	public void Visit(PCS pcs, byte data)
	{
		VisitPCS(pcs);
	}

	private void VisitPCS(IDataFormatStreamInstance pcs)
	{
		string currentText = CurrentText;
		if (currentText.StartsWith('"'.ToString()))
		{
			currentText = currentText.Substring(1);
		}
		bool containsBadCharacters;
		if (pcs.Position != 0 && CurrentText == '"'.ToString())
		{
			CompleteStringEdit();
			Result = true;
		}
		else if (pcs.Position == 0 && CurrentText == '"' + "\"")
		{
			CompleteStringEdit();
			Result = true;
		}
		else if (PCSString.PCS.Any((string str) => str == currentText))
		{
			CompleteCharacterEdit(pcs);
			Result = true;
		}
		else if (currentText.StartsWith("\\!") && currentText.Length == 4)
		{
			if (currentText.Substring(2).ToUpper().TryParseHex(out var bytes))
			{
				HandleLastCharacterChange(memoryLocation, Model.GetNextRun(memoryLocation), new byte[1] { (byte)bytes });
				Result = true;
			}
		}
		else if (Model.TextConverter.Convert(currentText, out containsBadCharacters).Count > 1 && !containsBadCharacters)
		{
			CompleteCharacterEdit(pcs);
			Result = true;
		}
		if (Result)
		{
			scroll.UpdateHeaders();
		}
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
		if (CurrentText.Length >= 2)
		{
			CompleteCharacterEdit(pcs);
			Result = true;
		}
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
		VisitPCS(pcs);
	}

	public void Visit(Ascii ascii, byte data)
	{
		if (CurrentText == "\\")
		{
			Result = false;
			return;
		}
		string text = CurrentText;
		if (text.Length == 2)
		{
			text = text.Substring(1);
		}
		byte content = (byte)text[0];
		CurrentChange.ChangeData(Model, memoryLocation, content);
		if ((ascii.Position == 0 && (text == "^" || text == " ")) || text == "\\")
		{
			text = "\\" + text;
		}
		NewCell = new HexElement(content, edited: true, new Ascii(ascii.Source, ascii.Position, text));
		NewDataIndex = memoryLocation + 1;
		Result = true;
	}

	public void Visit(Braille braille, byte data)
	{
		string currentText = CurrentText;
		if (currentText.StartsWith('"'.ToString()))
		{
			currentText = currentText.Substring(1);
		}
		if (braille.Position != 0 && CurrentText == '"'.ToString())
		{
			CompleteBrailleStringEdit(braille);
		}
		else if (braille.Position == 0 && CurrentText == '"' + "\"")
		{
			CompleteBrailleStringEdit(braille);
		}
		else
		{
			CompleteBrailleCharacterEdit(braille);
		}
		Result = true;
		scroll.UpdateHeaders();
	}

	public void Visit(Integer integer, byte data)
	{
		if (CurrentText == "+" && Model.GetNextRun(memoryLocation) is LzSpriteRun spriteRun)
		{
			LzSpriteRun newRun = spriteRun.IncreaseHeight(1, CurrentChange);
			if (newRun.Start != spriteRun.Start)
			{
				MessageText = $"Sprite was automatically moved to {newRun.Start:X6}. Pointers were updated.";
				DataMoved = true;
				NewDataIndex = newRun.Start + 1;
			}
			Result = true;
		}
		if (char.IsWhiteSpace(CurrentText.Last()) || CurrentText.Last() == ')')
		{
			if (CurrentText.StartsWith("."))
			{
				CompleteNamedConstantEdit(1);
			}
			else if (CurrentText.StartsWith(":"))
			{
				CompleteNamedConstantEdit(2);
			}
			else
			{
				CompleteIntegerEdit(integer);
			}
			Result = true;
		}
	}

	public void Visit(IntegerEnum integer, byte data)
	{
		int quoteCount = CurrentText.Count((char c) => c == '"');
		if (quoteCount == 0 && (char.IsWhiteSpace(CurrentText.Last()) || CurrentText.Last() == ')'))
		{
			CompleteIntegerEnumEdit();
			Result = true;
		}
		else if (quoteCount == 2)
		{
			CompleteIntegerEnumEdit();
			Result = true;
		}
	}

	public void Visit(IntegerHex integerHex, byte data)
	{
		if (char.IsWhiteSpace(CurrentText.Last()) || CurrentText.Last() == ')')
		{
			CompleteIntegerHexEdit(integerHex);
			Result = true;
		}
	}

	public void Visit(EggSection section, byte data)
	{
		CompleteEggEdit();
	}

	public void Visit(EggItem item, byte data)
	{
		CompleteEggEdit();
	}

	public void Visit(PlmItem item, byte data)
	{
		int memoryLocation = this.memoryLocation;
		PLMRun run = (PLMRun)Model.GetNextRun(memoryLocation);
		if (CurrentText == "[]")
		{
			for (int i = this.memoryLocation; i < run.Start + run.Length; i += 2)
			{
				Model.WriteMultiByteValue(i, 2, CurrentChange, 65535);
			}
			Model.ObserveRunWritten(CurrentChange, new PLMRun(Model, run.Start));
			NewDataIndex = memoryLocation + 2;
			Result = true;
		}
		else
		{
			if (!CurrentText.Contains(" "))
			{
				return;
			}
			int quoteCount = CurrentText.Count((char c) => c == '"');
			if (quoteCount % 2 != 0 || (!CurrentText.EndsWith('"'.ToString()) && !CurrentText.EndsWith(" ")))
			{
				return;
			}
			ErrorText = ValidatePlmText(run, quoteCount, out var level, out var move);
			if (ErrorText != null || move == -1)
			{
				return;
			}
			NewDataIndex = memoryLocation + 2;
			Result = true;
			int value = (level << 9) + move;
			int num = Model.ReadMultiByteValue(memoryLocation, 2);
			Model.WriteMultiByteValue(memoryLocation, 2, CurrentChange, value);
			if (num == 65535)
			{
				PLMRun newRun = Model.RelocateForExpansion(CurrentChange, run, run.Length + 2);
				if (newRun.Start != run.Start)
				{
					MessageText = $"Level Up Moves were automatically moved to {newRun.Start:X6}. Pointers were updated.";
					memoryLocation += newRun.Start - run.Start;
					NewDataIndex = memoryLocation + 2;
					DataMoved = true;
				}
				Model.WriteMultiByteValue(memoryLocation + 2, 2, CurrentChange, 65535);
				PLMRun lvlRun = new PLMRun(Model, newRun.Start);
				Model.ObserveRunWritten(CurrentChange, lvlRun);
			}
		}
	}

	public void Visit(BitArray array, byte data)
	{
		string currentText = CurrentText.Replace(" ", "");
		if (currentText.All("0123456789ABCDEFabcdef".Contains) && currentText.Length == array.Length * 2)
		{
			HandleHexChangeToBitArray(array, currentText);
			return;
		}
		if (CurrentText.Equals("-"))
		{
			HandleBitArrayClear(array);
			return;
		}
		if (CurrentText.EndsWith(" ") && !CurrentText.StartsWith("\""))
		{
			currentText = CurrentText.Replace(" ", "");
			if (!currentText.All("0123456789ABCDEFabcdef".Contains) || (CurrentText.Count((char c) => c == ' ') <= 1 && currentText.Length != 2))
			{
				HandleBitArrayEntry(CurrentText);
				return;
			}
		}
		if (CurrentText.StartsWith("\"") && CurrentText.Trim().EndsWith("\"") && CurrentText.Length > 1)
		{
			HandleBitArrayEntry(CurrentText);
		}
		else if (CurrentText == "/")
		{
			NewDataIndex = memoryLocation + array.Length;
			Result = true;
		}
	}

	public void Visit(MatchedWord word, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(EndStream endStream, byte data)
	{
		if (CurrentText == "[]")
		{
			TableStreamRun tableRun = (TableStreamRun)Model.GetNextRun(memoryLocation);
			int endTokenLength = tableRun.Length - tableRun.ElementLength * tableRun.ElementCount;
			NewDataIndex = memoryLocation + endTokenLength;
			Result = true;
		}
		if (!(CurrentText != "+"))
		{
			Result = true;
			TableStreamRun run = (TableStreamRun)Model.GetNextRun(memoryLocation);
			ITableRun newRun = run.Append(CurrentChange, 1);
			if (newRun.Start != run.Start)
			{
				MessageText = $"Stream was automatically moved to {newRun.Start:X6}. Pointers were updated.";
				NewDataIndex = memoryLocation + newRun.Start - run.Start;
				DataMoved = true;
			}
			Model.ObserveRunWritten(CurrentChange, newRun);
			if (newRun.Start == run.Start)
			{
				scroll.SetTableMode(newRun.Start, newRun.Length);
			}
		}
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
		if (CurrentText.ToLower() == "lz")
		{
			Result = true;
			NewDataIndex = memoryLocation + 1;
		}
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
		if (CurrentText.EndsWith(" ") && byte.TryParse(CurrentText, NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var result))
		{
			byte oldValue = Model[memoryLocation];
			CurrentChange.ChangeData(Model, memoryLocation, result);
			LZRun run = (LZRun)Model.GetNextRun(memoryLocation);
			int runIndex = memoryLocation - run.Start;
			Result = true;
			if (!TryFixupLzRun(ref run, runIndex + 1))
			{
				CurrentChange.ChangeData(Model, memoryLocation, oldValue);
				ErrorText = $"Could not write header {result:X2} without making the compressed data invalid.";
			}
			else
			{
				NewDataIndex = run.Start + runIndex + 1;
			}
		}
	}

	public void Visit(LzCompressed lz, byte data)
	{
		if (!CurrentText.EndsWith(" "))
		{
			return;
		}
		string[] sections = CurrentText.Trim().Split(":");
		if (sections.Length != 2 || !int.TryParse(sections[0], out var runLength) || !int.TryParse(sections[1], out var runOffset))
		{
			return;
		}
		Result = true;
		if (runLength < 3 || runLength > 18)
		{
			ErrorText = "Run Length must be > 2 and < 19";
			return;
		}
		if (runOffset < 1 || runOffset > 4096)
		{
			ErrorText = "Run Offset must be > 0 and <= 4096";
			return;
		}
		IReadOnlyList<byte> result = LZRun.CompressedToken((byte)runLength, (short)runOffset);
		int previousValue = Model.ReadMultiByteValue(memoryLocation, 2);
		CurrentChange.ChangeData(Model, memoryLocation, result[0]);
		CurrentChange.ChangeData(Model, memoryLocation + 1, result[1]);
		LZRun run = (LZRun)Model.GetNextRun(memoryLocation);
		int runIndex = memoryLocation - run.Start;
		if (!TryFixupLzRun(ref run, runIndex + 2))
		{
			Model.WriteMultiByteValue(memoryLocation, 2, CurrentChange, previousValue);
			ErrorText = $"Could not write {runLength}:{runOffset} without making the compressed data invalid.";
		}
		else
		{
			NewDataIndex = run.Start + runIndex + 2;
		}
	}

	public void Visit(LzUncompressed lz, byte data)
	{
		if (CurrentText == "+" && Model.GetNextRun(memoryLocation) is SpriteRun spriteRun)
		{
			SpriteRun newRun = spriteRun.IncreaseHeight(1, CurrentChange);
			if (newRun.Start != spriteRun.Start)
			{
				MessageText = $"Sprite was automatically moved to {newRun.Start:X6}. Pointers were updated.";
				DataMoved = true;
				NewDataIndex = newRun.Start + 1;
			}
			Result = true;
		}
		if (CurrentText.EndsWith(" ") && byte.TryParse(CurrentText, NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var result))
		{
			CurrentChange.ChangeData(Model, memoryLocation, result);
			Result = true;
			NewDataIndex = memoryLocation + 1;
		}
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
		if (!CurrentText.EndsWith(" ") || CurrentText.Length < 4)
		{
			return;
		}
		if (CurrentText.Length == 5 && short.TryParse(CurrentText.Trim(), NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var result))
		{
			Model.WriteMultiByteValue(memoryLocation, 2, CurrentChange, result);
			NewDataIndex = memoryLocation + 2;
			Result = true;
			return;
		}
		if (CurrentText.Length == 6 && byte.TryParse(CurrentText.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var byte1) && byte.TryParse(CurrentText.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var byte2))
		{
			CurrentChange.ChangeData(Model, memoryLocation, byte1);
			CurrentChange.ChangeData(Model, memoryLocation + 1, byte2);
			NewDataIndex = memoryLocation + 2;
			Result = true;
			return;
		}
		string[] channels = CurrentText.Trim().Split(':');
		if (channels.Length == 3 && byte.TryParse(channels[0], out var red) && byte.TryParse(channels[1], out var green) && byte.TryParse(channels[2], out var blue))
		{
			short newColor = (short)((blue << 10) | (green << 5) | red);
			PaletteRun.WriteStoredColor(Model, CurrentChange, memoryLocation, newColor);
			NewDataIndex = memoryLocation + 2;
			Result = true;
		}
		else if (CurrentText.Count((char c) => c == ' ') > 1)
		{
			Result = true;
			ErrorText = "Could not parse " + CurrentText + " as a palette color.";
		}
	}

	public void Visit(HavenSoft.HexManiac.Core.ViewModels.DataFormats.Tuple tuple, byte data)
	{
		Result = CurrentText.EndsWith(")");
		if (CurrentText.EndsWith(" "))
		{
			List<string> list = CurrentText.Split(new char[3] { ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries).ToList();
			TableStreamRun.Recombine(list, "\"", "\"");
			if (list.Count == tuple.Model.VisibleElementCount)
			{
				Result = true;
			}
		}
		if (Result)
		{
			string text = CurrentText;
			tuple.Model.Write(null, Model, CurrentChange, memoryLocation, ref text);
			NewDataIndex = memoryLocation + tuple.Length;
		}
	}

	/// <summary>
	/// Parses text in a PLM run to get the level and move.
	/// returns an error string if the parse fails.
	/// </summary>
	private string ValidatePlmText(PLMRun run, int quoteCount, out int level, out int move)
	{
		level = 0;
		move = 0;
		if (quoteCount == 0)
		{
			string[] split = CurrentText.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (split.Length < 2)
			{
				move = -1;
				return null;
			}
			if (!CurrentText.EndsWith(" "))
			{
				move = -1;
				return null;
			}
			if (!int.TryParse(split[0], out level) || level < 1 || level > 100)
			{
				return "Could not parse '" + split[0] + "' as a pokemon level.";
			}
			if (!run.TryGetMoveNumber(split[1], out move))
			{
				return "Could not parse " + split[1] + " as a pokemon move.";
			}
		}
		else
		{
			string rawLevel = CurrentText.Substring(0, CurrentText.IndexOf(' '));
			string rawMove = CurrentText.Substring(rawLevel.Length + 1);
			if (!int.TryParse(rawLevel, out level) || level < 1 || level > 100)
			{
				return "Could not parse '" + rawLevel + "' as a pokemon level.";
			}
			if (!run.TryGetMoveNumber(rawMove, out move))
			{
				return "Could not parse " + rawMove + " as a pokemon move.";
			}
		}
		return null;
	}

	private void CompleteIntegerHexEdit(IntegerHex integerHex)
	{
		if (!int.TryParse(CurrentText.Replace(')', ' '), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var result))
		{
			ErrorText = "Could not parse " + CurrentText + " as a hex number";
			return;
		}
		Model.WriteMultiByteValue(integerHex.Source, integerHex.Length, CurrentChange, result);
		if ((double)result >= Math.Pow(2.0, integerHex.Length * 8))
		{
			ErrorText = "Warning: number was too big to fit in the available space.";
		}
		if (Model.GetNextRun(memoryLocation) is PIERun run)
		{
			PIERun newRun = run.Refresh(CurrentChange);
			if (newRun.Start != run.Start)
			{
				MessageText = $"Item effect was automatically moved to {newRun.Start:X6}. Pointers were updated.";
				NewDataIndex = memoryLocation + newRun.Start - run.Start + integerHex.Length;
				DataMoved = true;
			}
			Model.ObserveRunWritten(CurrentChange, newRun);
			NewDataIndex = memoryLocation + newRun.Start - run.Start + integerHex.Length;
		}
		else
		{
			NewDataIndex = integerHex.Source + integerHex.Length;
		}
	}

	private void CompleteIntegerEdit(Integer integer)
	{
		if (!int.TryParse(CurrentText.Replace(')', ' '), out var result))
		{
			ErrorText = "Could not parse " + CurrentText + " as a number";
			return;
		}
		IFormattedRun run = Model.GetNextRun(memoryLocation);
		if (run is WordRun wordRun1)
		{
			int desiredValue = result - wordRun1.ValueOffset;
			int maxValue = (int)Math.Pow(2.0, wordRun1.Length * 8) - 1;
			if (desiredValue < 0 || desiredValue > maxValue)
			{
				ErrorText = "Virtual value out of range!";
				return;
			}
		}
		int previousValue = Model.ReadMultiByteValue(integer.Source, integer.Length);
		Model.WriteMultiByteValue(integer.Source, integer.Length, CurrentChange, result);
		if ((double)result >= Math.Pow(2.0, integer.Length * 8))
		{
			ErrorText = "Warning: number was too big to fit in the available space.";
		}
		int runIndex = integer.Source - run.Start;
		LZRun lzRun = run as LZRun;
		if (lzRun != null)
		{
			if (!TryFixupLzRun(ref lzRun, runIndex + integer.Length))
			{
				Model.WriteMultiByteValue(integer.Source, integer.Length, CurrentChange, previousValue);
				ErrorText = $"Could not change the decompressed length to {result} without making the compressed data invalid.";
				return;
			}
			run = lzRun;
		}
		if (run is ITableRun tableRun)
		{
			ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(integer.Source);
			ErrorInfo info = tableRun.NotifyChildren(Model, CurrentChange, offset.ElementIndex, offset.SegmentIndex, previousValue);
			scroll.DataLength = Model.Count;
			if (info != null && info.IsWarning)
			{
				MessageText = info.ErrorMessage;
			}
		}
		(int errorIndex, string message, string error) tuple = UpdateAllWords(Model, run, CurrentChange, result, alsoUpdateArrays: true);
		int newDataIndex = tuple.errorIndex;
		string messageText = tuple.message;
		string errorText = tuple.error;
		NewDataIndex = run.Start + runIndex + integer.Length;
		MessageText = messageText ?? MessageText;
		if (newDataIndex >= 0)
		{
			int num = newDataIndex;
			string text = errorText;
			int num2 = (NewDataIndex = num);
			string text2 = (ErrorText = text);
		}
	}

	public static (int errorIndex, string message, string error) UpdateAllWords(IDataModel model, IFormattedRun run, ModelDelta token, int value, bool alsoUpdateArrays)
	{
		int newDataIndex = -1;
		string messageText = null;
		string errorText = null;
		WordRun wordRun = run as WordRun;
		if (wordRun != null)
		{
			int desiredValue = (value - wordRun.ValueOffset) / wordRun.MultOffset;
			if (alsoUpdateArrays)
			{
				foreach (ArrayRun array in model.Arrays.Where((ArrayRun a) => a.LengthFromAnchor == wordRun.SourceArrayName).ToList())
				{
					int delta = desiredValue - array.ElementCount;
					if (delta == 0)
					{
						continue;
					}
					ArrayRun newArray = array;
					if (!(token is NoDataChangeDeltaModel))
					{
						newArray = model.RelocateForExpansion(token, array, (array.ElementCount + delta) * array.ElementLength);
					}
					newArray = newArray.Append(token, delta);
					if (token is NoDataChangeDeltaModel && newArray.SupportsInnerPointers)
					{
						newArray = newArray.AddSourcesPointingWithinArray(token);
					}
					if (newArray == array)
					{
						continue;
					}
					string name = newArray.Start.ToAddress();
					string anchorName = model.GetAnchorFromAddress(-1, newArray.Start);
					if (!string.IsNullOrWhiteSpace(anchorName))
					{
						name = anchorName;
					}
					messageText = ((newArray.Start == array.Start) ? ("Table " + name + " was resized. Address has not changed.") : ("Table " + name + " was moved. Pointers have been updated."));
					if (newArray.Length > array.Length && newArray.Start == array.Start)
					{
						model.ClearFormat(token, array.Start + array.Length, newArray.Length - array.Length);
						if (model.GetNextRun(newArray.Start).Start != newArray.Start)
						{
							model.ClearFormat(token, newArray.Start, array.Length);
						}
					}
					IFormattedRun nextRun = model.GetNextRun(newArray.Start);
					while (nextRun.Start < newArray.Start + newArray.Length)
					{
						if (nextRun.Start != newArray.Start)
						{
							model.ClearAnchor(token, nextRun.Start, nextRun.Length);
						}
						nextRun = model.GetNextRun(nextRun.Start + nextRun.Length);
					}
					model.ObserveRunWritten(token, newArray);
					model.InsertPointersToRun(token, newArray);
				}
			}
			if (token is NoDataChangeDeltaModel)
			{
				return (errorIndex: newDataIndex, message: messageText, error: errorText);
			}
			foreach (int address in model.GetMatchedWords(wordRun.SourceArrayName))
			{
				if (address != run.Start && model.GetNextRun(address) is WordRun currentRun)
				{
					int writeValue = desiredValue * currentRun.MultOffset + currentRun.ValueOffset;
					int maxValue = (int)Math.Pow(2.0, currentRun.Length * 8) - 1;
					if (writeValue < 0 || writeValue > maxValue)
					{
						newDataIndex = currentRun.Start;
						errorText = $"{currentRun.Start:X6}: value out of range!";
					}
					model.WriteMultiByteValue(address, currentRun.Length, token, writeValue);
				}
			}
		}
		return (errorIndex: newDataIndex, message: messageText, error: errorText);
	}

	private void CompleteIntegerEnumEdit()
	{
		string sanitizedText = CurrentText.Replace(')', ' ');
		if (!(Model.GetNextRun(memoryLocation) is ITableRun array))
		{
			ErrorText = "Enum does not appear to be in a table.";
			return;
		}
		ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(memoryLocation);
		ArrayRunElementSegment contentSegment = array.ElementContent[offsets.SegmentIndex];
		if (contentSegment is ArrayRunRecordSegment record)
		{
			contentSegment = record.CreateConcrete(Model, memoryLocation);
		}
		ArrayRunEnumSegment segment = (ArrayRunEnumSegment)contentSegment;
		if (segment.TryParse(Model, sanitizedText, out var value))
		{
			Model.WriteMultiByteValue(offsets.SegmentStart, segment.Length, CurrentChange, value);
			NewDataIndex = offsets.SegmentStart + segment.Length;
			return;
		}
		ErrorText = $"Could not parse {CurrentText} as an enum from the {segment.EnumName} array.";
	}

	private void CompleteBrailleCharacterEdit(Braille brailleFormat)
	{
		int memoryLocation = this.memoryLocation;
		BrailleRun run = (BrailleRun)Model.GetNextRun(memoryLocation);
		byte content = BrailleRun.DeserializeCharacter(CurrentText[0]);
		CurrentChange.ChangeData(Model, memoryLocation, content);
		NewCell = new HexElement(content, edited: true, new Braille(brailleFormat.Source, brailleFormat.Position, CurrentText[0]));
		if (NewDataIndex == run.Start + run.Length)
		{
			BrailleRun newRun = Model.RelocateForExpansion(CurrentChange, run, run.Length + 1);
			if (newRun != run)
			{
				MessageText = $"Braille text was automatically moved to {newRun.Start:X6}. Pointers were updated.";
				memoryLocation += newRun.Start - run.Start;
				run = newRun;
				DataMoved = true;
			}
			run = new BrailleRun(Model, run.Start, run.PointerSources);
			Model.ObserveRunWritten(CurrentChange, run);
		}
		NewDataIndex = memoryLocation + 1;
	}

	private void CompleteBrailleStringEdit(Braille format)
	{
		BrailleRun run = (BrailleRun)Model.GetNextRun(memoryLocation);
		for (int i = format.Source + format.Position; i < run.Start + run.Length; i++)
		{
			CurrentChange.ChangeData(Model, i, byte.MaxValue);
		}
		NewCell = new HexElement(byte.MaxValue, edited: true, new Braille(format.Source, format.Position, '"'));
		NewDataIndex = memoryLocation + 1;
		Model.ObserveRunWritten(CurrentChange, new BrailleRun(Model, run.Start, run.PointerSources));
	}

	private void CompletePointerEdit()
	{
		if (CurrentText == "< ")
		{
			return;
		}
		string destination = CurrentText.Substring(1, CurrentText.Length - 2);
		if (destination.Length == 2 && destination.All("0123456789ABCDEFabcdef".Contains))
		{
			CompleteHexEdit(destination);
			return;
		}
		Model.ExpandData(CurrentChange, memoryLocation + 3);
		IFormattedRun currentRun = Model.GetNextRun(memoryLocation);
		if (currentRun.Start > memoryLocation)
		{
			currentRun = null;
		}
		bool inArray = currentRun is ITableRun && currentRun.Start <= memoryLocation;
		SortedSpan<int> sources = currentRun?.PointerSources;
		int previousRawDestination = Model.ReadValue(memoryLocation) - 134217728;
		if (!inArray)
		{
			Model.ClearFormat(CurrentChange, memoryLocation, 4);
			sources = null;
		}
		var (destinationValue, offset) = ParseDestination(destination);
		if (destinationValue + offset != previousRawDestination)
		{
			Model.ClearPointer(CurrentChange, memoryLocation, previousRawDestination);
			Model.ClearData(CurrentChange, memoryLocation, 4);
		}
		int fullValue = destinationValue + offset;
		if (fullValue == -134217728 || (0 <= fullValue && fullValue < Model.Count))
		{
			if (inArray)
			{
				UpdateArrayPointer((ITableRun)currentRun, fullValue);
			}
			else
			{
				if (Model.ReadPointer(memoryLocation) != fullValue)
				{
					Model.WritePointer(CurrentChange, memoryLocation, fullValue);
				}
				PointerRun newRun = new PointerRun(memoryLocation, sources);
				if (offset != 0)
				{
					newRun = new OffsetPointerRun(memoryLocation, offset, sources);
				}
				Model.ObserveRunWritten(CurrentChange, newRun);
			}
			NewDataIndex = memoryLocation + 4;
		}
		else if (offset == 0)
		{
			ErrorText = $"Address {destinationValue:X2} is not within the data.";
		}
		else
		{
			ErrorText = $"Address {destinationValue:X2}+{offset} is not within the data.";
		}
	}

	/// <summary>
	/// Reads the user's text and current context to decide the destination for a new pointer.
	/// Can set ErrorText if there is an error in this process.
	/// </summary>
	private (int, int) ParseDestination(string destination)
	{
		int offset = 0;
		int destinationValue;
		if (destination == string.Empty)
		{
			destinationValue = Model.ReadPointer(memoryLocation);
		}
		else if (destination.All("0123456789ABCDEFabcdef".Contains) && destination.Length <= 7)
		{
			while (destination.Length < 6)
			{
				destination = "0" + destination;
			}
			destinationValue = int.Parse(destination, NumberStyles.HexNumber);
		}
		else if (destination.Contains("+") && !destination.Contains("-"))
		{
			string[] destinationParts = destination.Split("+");
			if (!int.TryParse(destinationParts[0], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out destinationValue))
			{
				destinationValue = Model.GetAddressFromAnchor(CurrentChange, memoryLocation, destinationParts[0]);
			}
			if (!int.TryParse(destinationParts[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset))
			{
				ErrorText = $"Could not parse {destinationParts[0]}+{destinationParts[1]} into an address.";
			}
		}
		else if (destination.Contains("-") && !destination.Contains("+"))
		{
			string[] destinationParts2 = destination.Split("-");
			if (!int.TryParse(destinationParts2[0], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out destinationValue))
			{
				destinationValue = Model.GetAddressFromAnchor(CurrentChange, memoryLocation, destinationParts2[0]);
			}
			if (!int.TryParse(destinationParts2[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset))
			{
				ErrorText = $"Could not parse {destinationParts2[0]}-{destinationParts2[1]} into an adress.";
			}
			offset = -offset;
		}
		else
		{
			destinationValue = Model.GetAddressFromAnchor(CurrentChange, memoryLocation, destination);
		}
		return (destinationValue, offset);
	}

	private void CompleteWordEdit()
	{
		string parentName = CurrentText.Substring(2).Trim();
		if (parentName == string.Empty)
		{
			ErrorText = "Cannot write constant with no name.";
			return;
		}
		Model.ExpandData(CurrentChange, memoryLocation + 3);
		Model.ClearFormat(CurrentChange, memoryLocation, 4);
		CurrentChange.AddMatchedWord(Model, memoryLocation, parentName, 4);
		Model.ObserveRunWritten(CurrentChange, new WordRun(memoryLocation, parentName, 4, 0, 1));
		NewDataIndex = memoryLocation + 4;
	}

	private void CompleteNamedConstantEdit(int byteCount)
	{
		string constantName = CurrentText.Substring(1).Trim();
		int offset = 0;
		int multOffset = 1;
		int newValue = int.MinValue;
		if (constantName.Contains("="))
		{
			string[] array = constantName.Split('=');
			if (!int.TryParse(array[1], out newValue))
			{
				newValue = int.MinValue;
			}
			constantName = array[0];
		}
		if (constantName.Contains("+"))
		{
			string[] array2 = constantName.Split('+');
			int.TryParse(array2[1], out offset);
			constantName = array2[0];
		}
		if (constantName.Contains("-"))
		{
			string[] array3 = constantName.Split('-');
			int.TryParse(array3[1], out offset);
			constantName = array3[0];
			offset = -offset;
		}
		if (constantName.Contains("*"))
		{
			string[] array4 = constantName.Split('*');
			int.TryParse(array4[1], out multOffset);
			constantName = array4[0];
			if (multOffset < 1)
			{
				ErrorText = $"Could not create {constantName} with multiplier {multOffset}: the multiplier must be positive.";
				return;
			}
		}
		if (constantName == string.Empty)
		{
			ErrorText = "Cannot write constant with no name.";
			return;
		}
		IFormattedRun coveredRun = Model.GetNextRun(memoryLocation);
		if (!(CurrentChange is NoDataChangeDeltaModel) && (!(coveredRun is ITableRun) || coveredRun.Start >= memoryLocation + byteCount))
		{
			Model.ClearFormat(CurrentChange, memoryLocation, byteCount);
		}
		IReadOnlyList<int> matchedWords = Model.GetMatchedWords(constantName);
		WordRun valueSource = null;
		foreach (int address in matchedWords)
		{
			if (Model.GetNextRun(address) is WordRun candidate && candidate.Start == address)
			{
				valueSource = candidate;
				break;
			}
		}
		if (!(CurrentChange is NoDataChangeDeltaModel) && newValue == int.MinValue && valueSource != null)
		{
			int value = Model.ReadMultiByteValue(valueSource.Start, valueSource.Length);
			value /= valueSource.MultOffset;
			value -= valueSource.ValueOffset;
			Model.WriteMultiByteValue(memoryLocation, byteCount, CurrentChange, (value + offset) * multOffset);
			newValue = (value + offset) * multOffset;
		}
		int coreValue = Model.ReadMultiByteValue(memoryLocation, byteCount) / multOffset - offset;
		if (newValue != int.MinValue)
		{
			coreValue = newValue / multOffset - offset;
		}
		double maxValue = Math.Pow(2.0, byteCount * 8) - 1.0;
		if (coreValue < 0)
		{
			if (offset != 0)
			{
				ErrorText = $"Could not create {constantName} with offset {offset} because then the virtual value would be below 0.";
			}
			else if (multOffset != 1)
			{
				ErrorText = $"Could not create {constantName} with multiplier {multOffset} because then the virtual value would be below 0.";
			}
		}
		else if ((double)coreValue > maxValue)
		{
			if (offset != 0)
			{
				ErrorText = $"Could not create {constantName} with offset {offset} because then the virtual value would be above {maxValue}.";
			}
			else if (multOffset != 1)
			{
				ErrorText = $"Could not create {constantName} with multiplier {offset} because then the virtual value would be above {maxValue}.";
			}
		}
		else
		{
			if (newValue != int.MinValue)
			{
				Model.WriteMultiByteValue(memoryLocation, byteCount, CurrentChange, newValue);
			}
			CurrentChange.AddMatchedWord(Model, memoryLocation, constantName, byteCount);
			Model.ObserveRunWritten(CurrentChange, new WordRun(memoryLocation, constantName, byteCount, offset, multOffset));
			NewDataIndex = memoryLocation + ((newValue != int.MinValue) ? byteCount : 0);
		}
	}

	private void CompleteStringEdit()
	{
		int memoryLocation = this.memoryLocation;
		IFormattedRun run = Model.GetNextRun(memoryLocation);
		if (run is PCSRun)
		{
			while (run.Start + run.Length > memoryLocation)
			{
				CurrentChange.ChangeData(Model, memoryLocation, byte.MaxValue);
				memoryLocation = (NewDataIndex = memoryLocation + 1);
				int newRunLength = PCSString.ReadString(Model, run.Start, allowCharacterRepeates: true);
				Model.ObserveRunWritten(CurrentChange, new PCSRun(Model, run.Start, newRunLength, run.PointerSources));
			}
		}
		else if (run is ITableRun arrayRun)
		{
			ArrayOffset offsets = arrayRun.ConvertByteOffsetToArrayOffset(memoryLocation);
			CurrentChange.ChangeData(Model, memoryLocation, byte.MaxValue);
			memoryLocation = (NewDataIndex = memoryLocation + 1);
			while (offsets.SegmentStart + arrayRun.ElementContent[offsets.SegmentIndex].Length > memoryLocation)
			{
				CurrentChange.ChangeData(Model, memoryLocation, 0);
				memoryLocation = (NewDataIndex = memoryLocation + 1);
			}
		}
	}

	private void CompleteCharacterEdit(IDataFormat originalFormat)
	{
		string editText = CurrentText;
		if (editText.StartsWith("\""))
		{
			editText = editText.Substring(1);
		}
		EscapedPCS escaped = originalFormat as EscapedPCS;
		IFormattedRun run = Model.GetNextRun(memoryLocation);
		if (Model.TextConverter.AnyMacroStartsWith(editText))
		{
			List<byte> byteValues = Model.TextConverter.Convert(editText, out var containsBadCharacters);
			if (!containsBadCharacters && byteValues.Count > 2)
			{
				byteValues = byteValues.Take(byteValues.Count - 1).ToList();
				HandleLastCharacterChange(memoryLocation, run, byteValues);
				return;
			}
		}
		byte byteValue = ((escaped != null) ? byte.Parse(CurrentText, NumberStyles.HexNumber) : ((byte)256.Range().FirstOrDefault((int i) => PCSString.PCS[i] == editText)));
		int position = ((originalFormat is IDataFormatStreamInstance pcs) ? pcs.Position : escaped.Position);
		HandleLastCharacterChange(memoryLocation, editText, run, position, byteValue);
	}

	private void HandleLastCharacterChange(int memoryLocation, string editText, IFormattedRun run, int position, byte byteValue)
	{
		if (run is PCSRun)
		{
			if (run.Length == position + 1)
			{
				int extraBytesNeeded = ((!(editText == "\\\\")) ? 1 : 2);
				IFormattedRun newRun = Model.RelocateForExpansion(CurrentChange, run, run.Length + extraBytesNeeded);
				if (newRun != run)
				{
					MessageText = $"Text was automatically moved to {newRun.Start:X6}. Pointers were updated.";
					memoryLocation += newRun.Start - run.Start;
					run = newRun;
					DataMoved = true;
				}
				CurrentChange.ChangeData(Model, memoryLocation + 1, byte.MaxValue);
				if (editText == "\\\\")
				{
					CurrentChange.ChangeData(Model, memoryLocation + 2, byte.MaxValue);
				}
				run = new PCSRun(Model, run.Start, run.Length + extraBytesNeeded, run.PointerSources);
				Model.ObserveRunWritten(CurrentChange, run);
			}
		}
		else if (run is ITableRun arrayRun)
		{
			ArrayOffset offsets = arrayRun.ConvertByteOffsetToArrayOffset(memoryLocation);
			if (arrayRun.ElementContent[offsets.SegmentIndex].Length == position + 1)
			{
				memoryLocation--;
			}
			else if (Model[memoryLocation] == byte.MaxValue)
			{
				CurrentChange.ChangeData(Model, memoryLocation + 1, byte.MaxValue);
			}
		}
		CurrentChange.ChangeData(Model, memoryLocation, byteValue);
		NewDataIndex = memoryLocation + 1;
	}

	private void HandleLastCharacterChange(int memoryLocation, IFormattedRun run, IReadOnlyList<byte> bytes)
	{
		if (run is PCSRun)
		{
			if (run.Length < memoryLocation - run.Start + bytes.Count + 1)
			{
				IFormattedRun newRun = Model.RelocateForExpansion(CurrentChange, run, run.Length + bytes.Count);
				if (newRun != run)
				{
					MessageText = $"Text was automatically moved to {newRun.Start:X6}. Pointers were updated.";
					memoryLocation += newRun.Start - run.Start;
					run = newRun;
					DataMoved = true;
				}
				CurrentChange.ChangeData(Model, memoryLocation + bytes.Count, byte.MaxValue);
				run = new PCSRun(Model, run.Start, memoryLocation - run.Start + bytes.Count + 1, run.PointerSources);
				Model.ObserveRunWritten(CurrentChange, run);
			}
		}
		else if (run is ITableRun array)
		{
			ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(memoryLocation);
			while (array.ElementContent[offsets.SegmentIndex].Length < memoryLocation - offsets.SegmentStart + bytes.Count + 1)
			{
				memoryLocation--;
			}
			if (bytes.Count.Range().Any((int i) => Model[memoryLocation + i] == byte.MaxValue))
			{
				CurrentChange.ChangeData(Model, memoryLocation + bytes.Count, byte.MaxValue);
			}
		}
		CurrentChange.ChangeData(Model, memoryLocation, bytes);
		NewDataIndex = memoryLocation + bytes.Count;
	}

	private void CompleteHexEdit(string currentText)
	{
		byte byteValue = byte.Parse(currentText, NumberStyles.HexNumber);
		IFormattedRun run = Model.GetNextRun(memoryLocation);
		if ((!(run is NoInfoRun) && !(run is IScriptStartRun)) || run.Start != memoryLocation)
		{
			Model.ClearFormat(CurrentChange, memoryLocation, 1);
		}
		CurrentChange.ChangeData(Model, memoryLocation, byteValue);
		NewDataIndex = memoryLocation + 1;
	}

	private void CompleteEggEdit()
	{
		char endChar = CurrentText[CurrentText.Length - 1];
		if (!$"{"]"} {'"'}".Contains(endChar) || CurrentText.Count((char c) => c == '"') % 2 != 0)
		{
			return;
		}
		NewDataIndex = memoryLocation + 2;
		Result = true;
		EggMoveRun run = (EggMoveRun)Model.GetNextRun(memoryLocation);
		if (CurrentText == "[]")
		{
			Model.WriteMultiByteValue(memoryLocation, 2, CurrentChange, 65535);
			for (int i = memoryLocation + 2; i < run.Start + run.Length; i += 2)
			{
				Model.WriteMultiByteValue(i, 2, CurrentChange, 65535);
			}
			EggMoveRun newRun = new EggMoveRun(Model, run.Start);
			Model.ObserveRunWritten(CurrentChange, newRun);
			newRun = (EggMoveRun)Model.GetNextRun(newRun.Start);
			newRun.UpdateLimiter(CurrentChange);
			return;
		}
		if (CurrentText.EndsWith("]"))
		{
			int value = run.GetPokemonNumber(CurrentText);
			if (value == -1)
			{
				ErrorText = "Could not parse " + CurrentText + " as a pokemon name";
				NewDataIndex -= 2;
			}
			else
			{
				WriteNormalEggEdit(run, value + 20000);
			}
			return;
		}
		string text = CurrentText.Trim();
		int value2 = run.GetMoveNumber(text);
		if (value2 == -1)
		{
			value2 = run.GetPokemonNumber(text);
			if (value2 == -1)
			{
				ErrorText = "Could not parse " + text + " as a move name or pokemon name";
				NewDataIndex -= 2;
			}
			else
			{
				WriteNormalEggEdit(run, value2 + 20000);
			}
		}
		else
		{
			WriteNormalEggEdit(run, value2);
		}
	}

	/// <summary>
	/// Before we write this change to the model, see if we need to extend the egg run to make it fit.
	/// </summary>
	private void WriteNormalEggEdit(EggMoveRun run, int value)
	{
		int memoryLocation = this.memoryLocation;
		int num = Model.ReadMultiByteValue(memoryLocation, 2);
		Model.WriteMultiByteValue(memoryLocation, 2, CurrentChange, value);
		if (num == 65535)
		{
			EggMoveRun newRun = Model.RelocateForExpansion(CurrentChange, run, run.Length + 2);
			if (newRun.Start != run.Start)
			{
				MessageText = $"Egg Moves were automatically moved to {newRun.Start:X6}. Pointers were updated.";
				memoryLocation += newRun.Start - run.Start;
				NewDataIndex = memoryLocation + 2;
				DataMoved = true;
			}
			Model.WriteMultiByteValue(memoryLocation + 2, 2, CurrentChange, 65535);
			EggMoveRun eggRun = new EggMoveRun(Model, newRun.Start);
			Model.ObserveRunWritten(CurrentChange, eggRun);
			eggRun = (EggMoveRun)Model.GetNextRun(eggRun.Start);
			eggRun.UpdateLimiter(CurrentChange);
		}
	}

	private void HandleHexChangeToBitArray(BitArray array, string currentText)
	{
		byte[] parseArray = new byte[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			if (!byte.TryParse(currentText.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture.NumberFormat, out var result))
			{
				ErrorText = "Could not parse " + CurrentText + " as a bit-array.";
				return;
			}
			parseArray[i] = result;
		}
		for (int j = 0; j < array.Length; j++)
		{
			CurrentChange.ChangeData(Model, memoryLocation + j, parseArray[j]);
		}
		NewDataIndex = memoryLocation + array.Length;
		Result = true;
	}

	private void HandleBitArrayClear(BitArray array)
	{
		for (int i = 0; i < array.Length; i++)
		{
			CurrentChange.ChangeData(Model, memoryLocation + i, 0);
		}
		NewDataIndex = memoryLocation;
		Result = true;
	}

	private void HandleBitArrayEntry(string currentText)
	{
		currentText = currentText.Replace("\"", "").Trim();
		ITableRun tableRun = (ITableRun)Model.GetNextRun(memoryLocation);
		ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(memoryLocation);
		string sourceName = ((ArrayRunBitArraySegment)tableRun.ElementContent[offset.SegmentIndex]).SourceArrayName;
		int bit = Model.GetBitOptions(sourceName).IndexOfPartial(currentText);
		if (bit == -1)
		{
			ErrorText = "Could not parse " + CurrentText + " as a bit name.";
			return;
		}
		int dataIndex = memoryLocation;
		while (bit >= 8)
		{
			dataIndex++;
			bit -= 8;
		}
		byte newData = (byte)(Model[dataIndex] | (1 << bit));
		CurrentChange.ChangeData(Model, dataIndex, newData);
		NewDataIndex = memoryLocation;
		Result = true;
	}

	private void UpdateArrayPointer(ITableRun run, int pointerDestination)
	{
		ArrayOffset offsets = run.ConvertByteOffsetToArrayOffset(memoryLocation);
		ArrayRunElementSegment segment = run.ElementContent[offsets.SegmentIndex];
		if (segment is ArrayRunRecordSegment recordSeg)
		{
			segment = recordSeg.CreateConcrete(Model, offsets.SegmentStart);
		}
		if (segment is ArrayRunPointerSegment pointerSegment && !pointerSegment.DestinationDataMatchesPointerFormat(Model, CurrentChange, offsets.SegmentStart, pointerDestination, run.ElementContent, -1))
		{
			ErrorText = "This pointer must point to " + pointerSegment.InnerFormat + " data.";
		}
		else
		{
			Model.UpdateArrayPointer(CurrentChange, segment, run.ElementContent, offsets.ElementIndex, memoryLocation, pointerDestination);
		}
	}

	private bool TryFixupLzRun(ref LZRun run, int runIndex)
	{
		int initialStart = run.Start;
		LZRun newRun = run.FixupEnd(Model, CurrentChange, runIndex);
		if (newRun == null)
		{
			return false;
		}
		Model.ObserveRunWritten(CurrentChange, newRun);
		if (newRun.Start != initialStart)
		{
			MessageText = $"LZ Compressed data was automatically moved to {newRun.Start:X6}. Pointers were updated.";
		}
		run = newRun;
		return true;
	}
}
