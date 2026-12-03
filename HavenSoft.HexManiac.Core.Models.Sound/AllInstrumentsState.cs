namespace HavenSoft.HexManiac.Core.Models.Sound;

public enum AllInstrumentsState
{
	/// <summary>The ROM only has its own voicegroups.</summary>
	NotApplied,
	/// <summary>The ROM has the All Instruments voicegroup.</summary>
	Applied,
	/// <summary>A voicegroup is named all_instruments, but the data there does not look like instruments (the name is wrong, or the data was damaged).</summary>
	Unreadable
}
