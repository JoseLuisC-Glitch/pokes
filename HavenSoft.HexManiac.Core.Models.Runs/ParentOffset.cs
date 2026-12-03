using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ParentOffset : IEquatable<ParentOffset>
{
	public static readonly ParentOffset Default = new ParentOffset();

	public int BeginningMargin { get; }

	public int EndMargin { get; }

	public ParentOffset(int start = 0, int end = 0)
	{
		BeginningMargin = start;
		EndMargin = end;
	}

	public static ParentOffset Parse(ref ReadOnlySpan<char> nameToken)
	{
		ReadOnlySpan<char> name = nameToken;
		new ParentOffset();
		List<int> separators = new List<int>();
		for (int i = 0; i < name.Length; i++)
		{
			if (name[i].IsAny('+', '-'))
			{
				separators.Add(i);
			}
		}
		separators.Add(name.Length);
		if (separators.Count == 1)
		{
			return Default;
		}
		int[] margins = new int[separators.Count - 1];
		for (int j = 0; j < margins.Length; j++)
		{
			ReadOnlySpan<char> textMargin = name.Slice(separators[j], separators[j + 1] - separators[j]);
			margins[j] = (int.TryParse(textMargin, out var margin) ? margin : 0);
		}
		if (margins.Length > 2 || margins.Length < 1)
		{
			return Default;
		}
		nameToken = name.Slice(0, separators[0]);
		if (margins.Length == 1 && margins[0] > 0)
		{
			return new ParentOffset(0, margins[0]);
		}
		if (margins.Length == 1 && margins[0] < 0)
		{
			return new ParentOffset(margins[0]);
		}
		if (margins.Length == 1)
		{
			return Default;
		}
		return new ParentOffset(margins[0], margins[1]);
	}

	public override string ToString()
	{
		if (BeginningMargin == 0)
		{
			if (EndMargin == 0)
			{
				return string.Empty;
			}
			if (EndMargin > 0)
			{
				return "+" + EndMargin;
			}
			if (EndMargin < 0)
			{
				return "+0" + EndMargin;
			}
		}
		if (EndMargin == 0)
		{
			if (BeginningMargin > 0)
			{
				return $"+{BeginningMargin}+0";
			}
			return BeginningMargin.ToString();
		}
		string text = string.Empty;
		if (BeginningMargin >= 0)
		{
			text += "+";
		}
		text += BeginningMargin;
		if (EndMargin >= 0)
		{
			text += "+";
		}
		return text + EndMargin;
	}

	public override bool Equals(object obj)
	{
		if (obj is ParentOffset other)
		{
			return Equals(other);
		}
		return false;
	}

	public bool Equals(ParentOffset other)
	{
		if (other != null && other.BeginningMargin == BeginningMargin)
		{
			return other.EndMargin == EndMargin;
		}
		return false;
	}
}
