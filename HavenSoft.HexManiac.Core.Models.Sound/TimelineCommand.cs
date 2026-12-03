namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// A command of a track other than a note or a wait, with the bytes the engine reads for it (the command byte first, even when the song wrote it with running status).
/// </summary>
public class TimelineCommand
{
	public int Track { get; init; }

	public int Time { get; init; }

	public byte[] Bytes { get; init; }

	public int Command => Bytes[0];
}
