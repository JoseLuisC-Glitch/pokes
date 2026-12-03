using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class PCSSearchByte : ISearchByte
{
	private class MatchESearchByte : ISearchByte
	{
		public static ISearchByte Instance { get; } = new MatchESearchByte();

		private MatchESearchByte()
		{
		}

		public bool Match(byte value)
		{
			if (value != CapitalE && value != CapitalEWithAccent && value != LowerE)
			{
				return value == LowerEWithAccent;
			}
			return true;
		}
	}

	private class ExactMatchSearchByte : ISearchByte
	{
		private byte value;

		public ExactMatchSearchByte(byte value)
		{
			this.value = value;
		}

		public bool Match(byte value)
		{
			return value == this.value;
		}
	}

	private static readonly int CapitalEWithAccent = PCSString.PCS.IndexOf("É");

	private static readonly int LowerEWithAccent = PCSString.PCS.IndexOf("é");

	private static readonly int CapitalE = PCSString.PCS.IndexOf("E");

	private static readonly int LowerE = PCSString.PCS.IndexOf("e");

	private readonly byte match1;

	private readonly byte match2;

	public static ISearchByte Create(byte value, bool matchExactCase)
	{
		if (matchExactCase)
		{
			return new ExactMatchSearchByte(value);
		}
		if (value == CapitalE || value == CapitalEWithAccent || value == LowerE || value == LowerEWithAccent)
		{
			return MatchESearchByte.Instance;
		}
		return new PCSSearchByte(value);
	}

	public PCSSearchByte(int value)
	{
		match1 = (byte)value;
		match2 = match1;
		if (PCSString.PCS[match1] != null && char.IsUpper(PCSString.PCS[match1][0]))
		{
			match2 += 26;
		}
	}

	public bool Match(byte value)
	{
		if (value != match1)
		{
			return value == match2;
		}
		return true;
	}

	private static int IndexOf(IReadOnlyList<string> pcs, string value)
	{
		return 256.Range().Single((int i) => pcs[i] == value);
	}
}
