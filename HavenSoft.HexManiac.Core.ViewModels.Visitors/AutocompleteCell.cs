using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public class AutocompleteCell : IDataFormatVisitor
{
	public IDataModel Model { get; }

	public string InputText { get; }

	public int SelectionIndex { get; }

	public IEnumerable<AutoCompleteSelectionItem> Result { get; private set; }

	public AutocompleteCell(IDataModel model, string input, int index)
	{
		Model = model;
		InputText = input;
		SelectionIndex = index;
	}

	private void VisitNormal()
	{
		if (InputText.StartsWith('<'.ToString()))
		{
			Result = Model.GetNewPointerAutocompleteOptions(InputText, SelectionIndex);
		}
		else if (InputText.StartsWith('@'.ToString()))
		{
			Result = Model.GetNewPointerAutocompleteOptions(InputText, SelectionIndex);
		}
		else if (InputText.StartsWith(":"))
		{
			Result = Model.GetNewWordAutocompleteOptions(InputText, SelectionIndex);
		}
	}

	public void Visit(Undefined dataFormat, byte data)
	{
	}

	public void Visit(None dataFormat, byte data)
	{
		VisitNormal();
	}

	public void Visit(UnderEdit dataFormat, byte data)
	{
		throw new NotImplementedException();
	}

	public void Visit(Pointer pointer, byte data)
	{
		VisitNormal();
	}

	public void Visit(Anchor anchor, byte data)
	{
		anchor.OriginalFormat.Visit(this, data);
	}

	public void Visit(SpriteDecorator sprite, byte data)
	{
		sprite.OriginalFormat.Visit(this, data);
	}

	public void Visit(StreamEndDecorator decorator, byte data)
	{
		decorator.OriginalFormat.Visit(this, data);
	}

	public void Visit(PCS pcs, byte data)
	{
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
	}

	public void Visit(Ascii ascii, byte data)
	{
	}

	public void Visit(Braille braille, byte data)
	{
	}

	public void Visit(Integer integer, byte data)
	{
	}

	public void Visit(IntegerEnum intEnum, byte data)
	{
		GenerateOptions(intEnum);
	}

	public void Visit(IntegerHex integer, byte data)
	{
	}

	public void Visit(EggSection section, byte data)
	{
		VisitEgg(section);
	}

	public void Visit(EggItem item, byte data)
	{
		VisitEgg(item);
	}

	private void VisitEgg(IDataFormatInstance eggFormat)
	{
		IEnumerable<string> allOptions = ((EggMoveRun)Model.GetNextRun(eggFormat.Source)).GetAutoCompleteOptions();
		Result = AutoCompleteSelectionItem.Generate(allOptions.Where((string option) => option.MatchesPartial(InputText)), SelectionIndex);
	}

	public void Visit(PlmItem item, byte data)
	{
		if (!InputText.Contains(" "))
		{
			Result = AutoCompleteSelectionItem.Generate(Enumerable.Empty<string>(), -1);
			return;
		}
		string moveName = InputText.Substring(InputText.IndexOf(' ')).Trim();
		if (moveName.Length == 0)
		{
			Result = AutoCompleteSelectionItem.Generate(Enumerable.Empty<string>(), -1);
			return;
		}
		IEnumerable<string> allOptions = ((PLMRun)Model.GetNextRun(item.Source)).GetAutoCompleteOptions(InputText.Split(' ')[0]);
		Result = AutoCompleteSelectionItem.Generate(allOptions.Where((string option) => option.MatchesPartial(moveName)), SelectionIndex);
	}

	public void Visit(BitArray array, byte data)
	{
		GenerateOptions(array);
	}

	public void Visit(MatchedWord word, byte data)
	{
		VisitNormal();
	}

	public void Visit(EndStream stream, byte data)
	{
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
	}

	public void Visit(LzCompressed lz, byte data)
	{
	}

	public void Visit(LzUncompressed lz, byte data)
	{
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
	}

	public void Visit(HavenSoft.HexManiac.Core.ViewModels.DataFormats.Tuple tuple, byte data)
	{
		IReadOnlyList<AutocompleteItem> options = tuple.Model.GetAutocomplete(Model, InputText);
		if (options == null || options.Count == 0)
		{
			Result = new AutoCompleteSelectionItem[0];
		}
		else
		{
			Result = AutoCompleteSelectionItem.Generate(options, SelectionIndex);
		}
		foreach (AutoCompleteSelectionItem item in Result)
		{
			item.IsFormatComplete = item.CompletionText.EndsWith(")");
		}
	}

	private void GenerateOptions(IDataFormatInstance format)
	{
		ITableRun tableRun = (ITableRun)Model.GetNextRun(format.Source);
		ArrayOffset offsets = tableRun.ConvertByteOffsetToArrayOffset(format.Source);
		ArrayRunElementSegment contentSegment = tableRun.ElementContent[offsets.SegmentIndex];
		if (contentSegment is ArrayRunRecordSegment record)
		{
			contentSegment = record.CreateConcrete(Model, format.Source);
		}
		IEnumerable<string> allOptions = from option in ((IHasOptions)contentSegment).GetOptions(Model)
			where option != null
			select option + " ";
		Result = AutoCompleteSelectionItem.Generate(ArrayRunEnumSegment.GetBestOptions(allOptions, InputText, onlyCheckLettersAndDigits: true), -1);
	}
}
