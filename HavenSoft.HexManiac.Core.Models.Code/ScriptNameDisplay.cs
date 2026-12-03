namespace HavenSoft.HexManiac.Core.Models.Code;

/// <summary>How flags and variables are written in the script editor (View &gt; Script Flags&amp;Vars).</summary>
public enum ScriptNameDisplay
{
	/// <summary>Numbers. Only the flags the ROM named on purpose (list 'scriptnamedflags': level caps, badges, start menu entries, battle options) keep their names.</summary>
	Numbers,
	/// <summary>Every flag and variable by its define (the lists 'scriptflagaliases' and 'scriptvariablealiases').</summary>
	Defines
}
