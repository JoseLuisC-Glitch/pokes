using System;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class RowHeader : ViewModelCore, IEquatable<RowHeader>
{
	private bool isSelected;

	private string content;

	public bool IsSelected
	{
		get
		{
			return isSelected;
		}
		set
		{
			Set(ref isSelected, value, "IsSelected");
		}
	}

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			Set(ref content, value, "Content");
		}
	}

	public static implicit operator RowHeader(string value)
	{
		return new RowHeader
		{
			Content = value
		};
	}

	public bool Equals(RowHeader? other)
	{
		return other?.content == content;
	}
}
