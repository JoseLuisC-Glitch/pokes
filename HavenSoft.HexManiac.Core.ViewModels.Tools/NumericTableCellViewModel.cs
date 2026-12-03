using System;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class NumericTableCellViewModel : TableCellViewModel
{
	private string content;

	/// <summary>
	/// The text of the box. Anything that is not a number is kept in the box (so you can keep typing) but is not written.
	/// </summary>
	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			if (TryUpdate(ref content, value, "Content") && content.TryParseInt(out var number))
			{
				viewPort.Model.WriteMultiByteValue(Start, Length, viewPort.CurrentChange, number);
				NotifyTable();
				raiseDataChanged();
			}
		}
	}

	public NumericTableCellViewModel(ViewPort viewPort, string name, int start, int length, Action raiseDataChanged)
		: base(viewPort, name, start, length, raiseDataChanged)
	{
		content = ReadValue().ToString();
	}

	private int ReadValue()
	{
		return viewPort.Model.ReadMultiByteValue(Start, Length);
	}

	/// <summary>Up arrow, like the number fields of the table tool.</summary>
	public void Increment()
	{
		Nudge(1);
	}

	/// <summary>Down arrow, like the number fields of the table tool.</summary>
	public void Decrement()
	{
		Nudge(-1);
	}

	private void Nudge(int amount)
	{
		if ((content ?? string.Empty).TryParseInt(out var number))
		{
			int max = ((Length >= 4) ? int.MaxValue : ((1 << 8 * Length) - 1));
			Content = Math.Min(max, Math.Max(0, number + amount)).ToString();
		}
	}

	public override bool TryCopy(TableCellViewModel other)
	{
		if (!(other is NumericTableCellViewModel that))
		{
			return false;
		}
		if (Name != that.Name || Length != that.Length)
		{
			return false;
		}
		Start = that.Start;
		if (content == null || !content.TryParseInt(out var typed) || typed != ReadValue())
		{
			TryUpdate(ref content, that.content, "Content");
		}
		return true;
	}
}
