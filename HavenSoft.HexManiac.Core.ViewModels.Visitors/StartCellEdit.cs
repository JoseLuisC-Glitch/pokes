using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

/// <summary>
/// StartCellEdit is responsible for 2 things.
/// (1) if Input is a valid change for MemoryLocation, Result should be true after calling the appropriate Visit() method.
/// (2) if the new UnderEdit has something weird about it (such as being more than one space wide), create it and return it as NewFormat.
///     if the new UnderEdit is just the character, NewFormat can be left null, and the calling code will create the appropriate new UnderEdit object.
/// </summary>
public class StartCellEdit : IDataFormatVisitor
{
	private static readonly char[] SpecialAnchorAllowedCharacters = new char[21]
	{
		'^', '[', ']', '(', ')', '"', '`', '<', '>', '|',
		'!', '?', '-', '_', '=', '+', '*', '÷', '/', '.',
		':'
	};

	public IDataModel Model { get; }

	public int MemoryLocation { get; }

	public char Input { get; }

	public UnderEdit NewFormat { get; private set; }

	public bool Result { get; private set; }

	public StartCellEdit(IDataModel model, int memoryLocation, char input)
	{
		char c = input;
		Model = model;
		MemoryLocation = memoryLocation;
		Input = c;
	}

	public void Visit(Undefined dataFormat, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(None dataFormat, byte data)
	{
		BasicVisit(dataFormat, data);
	}

	private void BasicVisit(IDataFormat dataFormat, byte data)
	{
		if (Input == '<')
		{
			string editText = Input.ToString();
			IEnumerable<AutoCompleteSelectionItem> autocompleteOptions = Model.GetNewPointerAutocompleteOptions(editText, -1);
			NewFormat = new UnderEdit(dataFormat, editText, 4, autocompleteOptions);
			Result = true;
		}
		else if (Input == ':')
		{
			string editText2 = Input.ToString();
			IEnumerable<AutoCompleteSelectionItem> autocompleteOptions2 = Model.GetNewWordAutocompleteOptions("::", -1);
			NewFormat = new UnderEdit(dataFormat, editText2, 4, autocompleteOptions2);
			Result = true;
		}
		else if (Input == '.')
		{
			string editText3 = Input.ToString();
			IEnumerable<AutoCompleteSelectionItem> autocompleteOptions3 = Model.GetNewWordAutocompleteOptions(".", -1);
			NewFormat = new UnderEdit(dataFormat, editText3, 4, autocompleteOptions3);
			Result = true;
		}
		else
		{
			Result = "0123456789ABCDEFabcdef".Contains(Input);
		}
	}

	public void Visit(UnderEdit underEdit, byte data)
	{
		if (underEdit.CurrentText.StartsWith('@'.ToString()))
		{
			Result = char.IsLetterOrDigit(Input) || char.IsWhiteSpace(Input);
			Result |= Input.IsAny($"{'/'}{'!'}()~=._+-'\"".ToCharArray());
			if (((IEnumerable<char>)underEdit.CurrentText).Count('(') > ((IEnumerable<char>)underEdit.CurrentText).Count(')') && Input == ' ')
			{
				Result = true;
			}
			if (underEdit.CurrentText.Length == 1)
			{
				Result |= Input.IsAny('{', '}');
			}
		}
		else if (underEdit.CurrentText.StartsWith('^'.ToString()))
		{
			Result = char.IsLetterOrDigit(Input) || char.IsWhiteSpace(Input) || Enumerable.Contains(SpecialAnchorAllowedCharacters, Input);
		}
		else if (underEdit.CurrentText.StartsWith('.'.ToString()) && underEdit.CurrentText.Count((char c) => c == '.') == 1)
		{
			Result = true;
		}
		else if (underEdit.CurrentText.StartsWith('#'.ToString()))
		{
			Result = true;
		}
		else
		{
			ContinueCellEdit editor = new ContinueCellEdit(Model, Input, underEdit);
			(underEdit.OriginalFormat ?? Undefined.Instance).Visit(editor, data);
			Result = editor.Result;
		}
	}

	public void Visit(Pointer pointer, byte data)
	{
		if (Input == ':')
		{
			BasicVisit(pointer, data);
		}
		else if (Input == '<' || char.IsLetterOrDigit(Input))
		{
			string editText = Input.ToString();
			if (Input != '<')
			{
				editText = "<" + editText;
			}
			IEnumerable<AutoCompleteSelectionItem> autocompleteOptions = Model.GetNewPointerAutocompleteOptions(editText, -1);
			NewFormat = new UnderEdit(pointer, editText, 4, autocompleteOptions);
			Result = true;
		}
	}

	public void Visit(Anchor anchor, byte data)
	{
		IDataFormat innerFormat = anchor.OriginalFormat;
		innerFormat.Visit(this, data);
		if (NewFormat != null && NewFormat.OriginalFormat == innerFormat)
		{
			NewFormat = new UnderEdit(anchor, NewFormat.CurrentText, NewFormat.EditWidth, NewFormat.AutocompleteOptions);
		}
	}

	public void Visit(SpriteDecorator sprite, byte data)
	{
		sprite.OriginalFormat.Visit(this, data);
	}

	public void Visit(StreamEndDecorator decorator, byte data)
	{
		if (Input == '[')
		{
			Result = true;
		}
		else
		{
			decorator.OriginalFormat.Visit(this, data);
		}
	}

	public void Visit(PCS pcs, byte data)
	{
		IFormattedRun run = Model.GetNextRun(MemoryLocation);
		if ((!(run is ITableRun array) || array.ConvertByteOffsetToArrayOffset(MemoryLocation).SegmentStart != MemoryLocation || Input != ' ') && (!(run is PCSRun) || run.Start != MemoryLocation || Input != ' '))
		{
			Result = Input == '"' || PCSString.PCS.Any((string str) => str?.StartsWith(Input.ToString()) ?? false) || Model.TextConverter.AnyMacroStartsWith(Input.ToString());
		}
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input);
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
		Visit((PCS)null, data);
	}

	public void Visit(Ascii ascii, byte data)
	{
		if (Input == ' ' && ascii.Position == 0)
		{
			Result = false;
		}
		else
		{
			Result = true;
		}
	}

	public void Visit(Braille braille, byte data)
	{
		Result = true;
	}

	public void Visit(Integer intFormat, byte data)
	{
		IFormattedRun nextRun = Model.GetNextRun(MemoryLocation);
		if (Input == '+' && nextRun is LzSpriteRun spriteRun && nextRun.Start == MemoryLocation - 1 && spriteRun.Pages == 1)
		{
			Result = true;
			return;
		}
		if (nextRun is WordRun && nextRun.Start == MemoryLocation)
		{
			if (nextRun.Length == 1 && Input == '.')
			{
				Result = true;
				return;
			}
			if (nextRun.Length == 2 && Input == ':')
			{
				Result = true;
				return;
			}
		}
		if (intFormat.CanStartWithCharacter(Input))
		{
			NewFormat = new UnderEdit(intFormat, Input.ToString(), intFormat.Length);
			Result = true;
		}
	}

	public void Visit(IntegerEnum integer, byte data)
	{
		if (integer.CanStartWithCharacter(Input))
		{
			AutocompleteCell autocompleteVisitor = new AutocompleteCell(Model, Input.ToString(), MemoryLocation);
			integer.Visit(autocompleteVisitor, data);
			IEnumerable<AutoCompleteSelectionItem> autocomplete = autocompleteVisitor.Result;
			NewFormat = new UnderEdit(integer, Input.ToString(), integer.Length, autocomplete);
			Result = true;
		}
	}

	public void Visit(IntegerHex integerHex, byte data)
	{
		if (integerHex.CanStartWithCharacter(Input))
		{
			NewFormat = new UnderEdit(integerHex, Input.ToString(), integerHex.Length);
			Result = true;
		}
	}

	public void Visit(EggSection section, byte data)
	{
		VisitEgg(section);
	}

	public void Visit(EggItem item, byte data)
	{
		VisitEgg(item);
	}

	public void VisitEgg(IDataFormat eggFormat)
	{
		if (char.IsLetterOrDigit(Input) || $"{'"'}[".Contains(Input))
		{
			IEnumerable<AutoCompleteSelectionItem> autocomplete = AutoCompleteSelectionItem.Generate(from option in ((EggMoveRun)Model.GetNextRun(MemoryLocation)).GetAutoCompleteOptions()
				where option.MatchesPartial(Input.ToString())
				select option, -1);
			NewFormat = new UnderEdit(eggFormat, Input.ToString(), 2, autocomplete);
			Result = true;
		}
	}

	public void Visit(PlmItem item, byte data)
	{
		Result = char.IsDigit(Input) || Input == '[';
		if (Result)
		{
			IEnumerable<AutoCompleteSelectionItem> autocomplete = AutoCompleteSelectionItem.Generate(Enumerable.Empty<string>(), -1);
			NewFormat = new UnderEdit(item, Input.ToString(), 2, autocomplete);
		}
	}

	public void Visit(BitArray array, byte data)
	{
		Result = char.IsLetterOrDigit(Input) || Input.IsAny('"', '-', '/');
		if (Result)
		{
			AutocompleteCell autocompleteVisitor = new AutocompleteCell(Model, Input.ToString(), MemoryLocation);
			array.Visit(autocompleteVisitor, data);
			IEnumerable<AutoCompleteSelectionItem> autocomplete = autocompleteVisitor.Result;
			NewFormat = new UnderEdit(array, Input.ToString(), array.Length, autocomplete);
		}
	}

	public void Visit(MatchedWord word, byte data)
	{
		BasicVisit(word, data);
	}

	public void Visit(EndStream endStream, byte data)
	{
		Result = Input == '+' || Input == '[';
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
		Result = char.ToLower(Input) == 'l';
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input);
	}

	public void Visit(LzCompressed lz, byte data)
	{
		Result = char.IsDigit(Input);
	}

	public void Visit(LzUncompressed lz, byte data)
	{
		if (Input == '+' && Model.GetNextRun(MemoryLocation) is SpriteRun spriteRun && spriteRun.Start == MemoryLocation)
		{
			Result = true;
		}
		else
		{
			Result = "0123456789ABCDEFabcdef".Contains(Input);
		}
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input);
		if (Result)
		{
			NewFormat = new UnderEdit(color, Input.ToString(), 2);
		}
	}

	public void Visit(Tuple tuple, byte data)
	{
		if (" +,".Contains(Input))
		{
			Result = false;
			return;
		}
		Result = true;
		AutocompleteCell autocompleteVisitor = new AutocompleteCell(Model, Input.ToString(), MemoryLocation);
		tuple.Visit(autocompleteVisitor, data);
		IEnumerable<AutoCompleteSelectionItem> autocomplete = autocompleteVisitor.Result;
		NewFormat = new UnderEdit(tuple, Input.ToString(), tuple.Length, autocomplete);
	}
}
