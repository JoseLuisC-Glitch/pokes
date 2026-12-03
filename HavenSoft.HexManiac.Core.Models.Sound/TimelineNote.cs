namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>A note of a song on the timeline: when it starts (in ticks from the start of the song), how long it sounds, which key and how loud.</summary>
public class TimelineNote
{
	public int Track { get; init; }

	public int Start { get; init; }

	public int Length { get; init; }

	public int Key { get; init; }

	public int Velocity { get; init; }

	public int End => Start + Length;
}
