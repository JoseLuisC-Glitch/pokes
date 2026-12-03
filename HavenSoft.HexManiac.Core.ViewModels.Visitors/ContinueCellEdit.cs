using System;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

/// <summary>
/// An an existing UnderEdit element is trying to be edited.
/// This object just needs to set Result to true if the Input is valid for the given cell.
/// </summary>
public class ContinueCellEdit : IDataFormatVisitor
{
	private IDataModel Model { get; }

	private char Input { get; }

	private UnderEdit UnderEdit { get; }

	public bool Result { get; private set; }

	public ContinueCellEdit(IDataModel model, char input, UnderEdit underEdit)
	{
		char c = input;
		Model = model;
		Input = c;
		UnderEdit = underEdit;
	}

	public void Visit(Undefined dataFormat, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(None dataFormat, byte data)
	{
		if (UnderEdit.CurrentText.Length > 0)
		{
			if (UnderEdit.CurrentText[0] == '<')
			{
				Result = char.IsLetterOrDigit(Input) || Input.IsAny("/> .+-_".ToCharArray());
				return;
			}
			if (UnderEdit.CurrentText[0] == ':')
			{
				if (UnderEdit.CurrentText.Length == 1)
				{
					Result = char.IsLetterOrDigit(Input) || Input.IsAny(' ', '.', ':');
				}
				else
				{
					Result = char.IsLetterOrDigit(Input) || Input.IsAny(' ', '.');
				}
				return;
			}
			if (UnderEdit.CurrentText[0] == '.')
			{
				Result = char.IsLetterOrDigit(Input) || Input.IsAny(" .+-=".ToCharArray());
				return;
			}
		}
		Result = "0123456789ABCDEFabcdef".Contains(Input);
	}

	public void Visit(UnderEdit dataFormat, byte data)
	{
		throw new NotImplementedException();
	}

	public void Visit(Pointer pointer, byte data)
	{
		Visit((None)null, data);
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
		if (UnderEdit.CurrentText == "[" && Input == ']')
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
		if (Input == '"')
		{
			Result = true;
			return;
		}
		string currentText = UnderEdit.CurrentText;
		if (pcs.Position == 0 && currentText[0] == '"')
		{
			currentText = currentText.Substring(1);
		}
		Result = (currentText + Input).StartsWith("\\!") || PCSString.PCS.Any((string str) => str?.StartsWith(currentText + Input) ?? false) || Model.TextConverter.AnyMacroStartsWith(currentText + Input);
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input);
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
		throw new NotImplementedException();
	}

	public void Visit(Ascii ascii, byte data)
	{
		Result = true;
	}

	public void Visit(Braille braille, byte data)
	{
		throw new NotImplementedException();
	}

	public void Visit(Integer integer, byte data)
	{
		Result = integer.CanStartWithCharacter(Input) || char.IsWhiteSpace(Input) || Input == ')';
		if (UnderEdit.CurrentText.StartsWith(".") || UnderEdit.CurrentText.StartsWith(":"))
		{
			Result |= char.IsLetterOrDigit(Input) || Input.IsAny('+', '-', '.');
		}
	}

	public void Visit(IntegerEnum integer, byte data)
	{
		Result = integer.CanStartWithCharacter(Input) || ".'~|,_&%()".Contains(Input) || char.IsWhiteSpace(Input);
	}

	public void Visit(IntegerHex integerHex, byte data)
	{
		Visit((Integer)integerHex, data);
	}

	public void Visit(EggSection section, byte data)
	{
		VisitEgg();
	}

	public void Visit(EggItem item, byte data)
	{
		VisitEgg();
	}

	public void VisitEgg()
	{
		string specialCharacters = ". '-\\";
		if (UnderEdit.CurrentText.StartsWith("["))
		{
			specialCharacters += "]";
		}
		if (UnderEdit.CurrentText.StartsWith('"'.ToString()))
		{
			specialCharacters += "\"";
		}
		Result = char.IsLetterOrDigit(Input) || specialCharacters.Contains(Input) || char.IsWhiteSpace(Input);
	}

	public void Visit(PlmItem item, byte data)
	{
		string specialCharacters = " -";
		if (UnderEdit.CurrentText == "[")
		{
			Result = Input == ']';
		}
		else if (!UnderEdit.CurrentText.Contains(" "))
		{
			Result = char.IsDigit(Input) || Input == ' ';
		}
		else if (UnderEdit.CurrentText.EndsWith(" ") && !UnderEdit.CurrentText.Contains('"'))
		{
			Result = Input == '"' || char.IsLetterOrDigit(Input);
		}
		else if (UnderEdit.CurrentText.Contains('"'))
		{
			Result = Input == '"' || char.IsLetterOrDigit(Input) || specialCharacters.Contains(Input);
		}
		else
		{
			Result = Input == '"' || char.IsLetterOrDigit(Input) || specialCharacters.Contains(Input);
		}
	}

	public void Visit(BitArray array, byte data)
	{
		Result = char.IsLetterOrDigit(Input) || "?-\" .'~|,_&%)".Contains(Input);
	}

	public void Visit(MatchedWord word, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(EndStream endStream, byte data)
	{
		Result = "[]+".Contains(Input);
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
		Result = char.ToLower(Input) == 'z';
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input) || char.IsWhiteSpace(Input);
	}

	public void Visit(LzCompressed lz, byte data)
	{
		Result = char.IsDigit(Input) || Input == ':' || char.IsWhiteSpace(Input);
	}

	public void Visit(LzUncompressed lz, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input) || char.IsWhiteSpace(Input);
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
		Result = "0123456789ABCDEFabcdef".Contains(Input) || Input.IsAny(':', ' ');
	}

	public void Visit(HavenSoft.HexManiac.Core.ViewModels.DataFormats.Tuple tuple, byte data)
	{
		Result = true;
	}
}
