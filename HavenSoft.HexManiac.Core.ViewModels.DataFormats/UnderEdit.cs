using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class UnderEdit : IDataFormat, IEquatable<IDataFormat>
{
	public IDataFormat OriginalFormat { get; }

	public string CurrentText { get; }

	public int EditWidth { get; }

	public IReadOnlyList<AutoCompleteSelectionItem> AutocompleteOptions { get; }

	public UnderEdit(IDataFormat original, string text, int editWidth, IEnumerable<AutoCompleteSelectionItem> autocompleteOptions)
		: this(original, text, editWidth, (autocompleteOptions != null) ? new LazyList<AutoCompleteSelectionItem>(autocompleteOptions) : null)
	{
	}

	public UnderEdit(IDataFormat original, string text, int editWidth = 1, IReadOnlyList<AutoCompleteSelectionItem> autocompleteOptions = null)
	{
		OriginalFormat = original;
		CurrentText = text;
		EditWidth = editWidth;
		AutocompleteOptions = autocompleteOptions;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}

	public bool Equals(IDataFormat format)
	{
		if (!(format is UnderEdit that))
		{
			return false;
		}
		if (!OriginalFormat.Equals(that.OriginalFormat))
		{
			return false;
		}
		if (EditWidth != that.EditWidth)
		{
			return false;
		}
		if ((AutocompleteOptions != null) ^ (that.AutocompleteOptions != null))
		{
			return false;
		}
		if (AutocompleteOptions != null && that.AutocompleteOptions != null && AutocompleteOptions.SequenceEqual(that.AutocompleteOptions))
		{
			return false;
		}
		return CurrentText == that.CurrentText;
	}
}
