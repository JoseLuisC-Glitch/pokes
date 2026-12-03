using System;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class BitElement : ViewModelCore, IEquatable<BitElement>
{
	private string bitLabel;

	private bool isChecked;

	private bool visible = true;

	public string BitLabel
	{
		get
		{
			return bitLabel;
		}
		set
		{
			Set(ref bitLabel, value, "BitLabel");
		}
	}

	public bool IsChecked
	{
		get
		{
			return isChecked;
		}
		set
		{
			Set(ref isChecked, value, "IsChecked");
		}
	}

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public bool Equals(BitElement other)
	{
		if (bitLabel == other.bitLabel)
		{
			return isChecked == other.isChecked;
		}
		return false;
	}
}
