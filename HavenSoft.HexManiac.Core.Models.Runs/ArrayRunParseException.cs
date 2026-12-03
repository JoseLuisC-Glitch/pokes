using System;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunParseException : Exception
{
	public ArrayRunParseException(string message)
		: base(message)
	{
	}
}
