using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

/// <summary>Thrown when a script that was expected to compile (a template, for example) has errors.</summary>
public class ScriptCompileException : InvalidOperationException
{
	public IReadOnlyList<string> Errors { get; }

	public ScriptCompileException(IReadOnlyList<string> errors)
		: base("The script could not be compiled: " + string.Join(" ", errors ?? new string[0]))
	{
		Errors = errors ?? new string[0];
	}
}
