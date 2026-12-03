using System;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

public class CubeUpdateException : Exception
{
	public CubeUpdateException(string message)
		: base(message)
	{
	}
}
