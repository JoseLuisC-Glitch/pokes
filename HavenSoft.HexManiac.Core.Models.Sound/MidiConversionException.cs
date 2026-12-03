using System;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>Thrown when a MIDI file cannot be converted. The message is meant to be shown to the user as it is.</summary>
public class MidiConversionException : Exception
{
	public MidiConversionException(string message)
		: base(message)
	{
	}
}
