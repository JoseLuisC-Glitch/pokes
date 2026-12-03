using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class ReferenceConstant
{
	public IReadOnlyList<int> Addresses { get; }

	public string Name { get; }

	public int Length { get; }

	public int AddOffset { get; }

	public int MultOffset { get; } = 1;

	public string Note { get; }

	public ReferenceConstant(string line)
	{
		string[] parts = line.Substring(1).Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (line[0] == '.')
		{
			Length = 1;
		}
		else
		{
			if (line[0] != ':')
			{
				throw new NotImplementedException();
			}
			Length = 2;
		}
		if (line[1] == ':')
		{
			Length = 4;
			parts = line.Substring(2).Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		}
		if (parts[0].Contains("-"))
		{
			string[] offsetSplit = parts[0].Split('-');
			Name = offsetSplit[0];
			AddOffset = -int.Parse(offsetSplit[1]);
		}
		else if (parts[0].Contains("+"))
		{
			string[] offsetSplit2 = parts[0].Split('+');
			Name = offsetSplit2[0];
			AddOffset = int.Parse(offsetSplit2[1]);
		}
		else if (parts[0].Contains("*"))
		{
			string[] offsetSplit3 = parts[0].Split('*');
			Name = offsetSplit3[0];
			MultOffset = int.Parse(offsetSplit3[1]);
		}
		else
		{
			Name = parts[0];
		}
		Addresses = (from adr in parts[1].Split(',')
			select int.Parse(adr, NumberStyles.HexNumber)).ToList();
		string[] commentParts = line.Split(new char[1] { '#' }, 2);
		if (commentParts.Length > 1)
		{
			Note = commentParts[1].Trim();
		}
	}

	public IEnumerable<StoredMatchedWord> ToStoredMatchedWords()
	{
		foreach (int address in Addresses)
		{
			yield return new StoredMatchedWord(address, Name, Length, AddOffset, MultOffset, Note);
		}
	}
}
