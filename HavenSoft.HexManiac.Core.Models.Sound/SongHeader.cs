using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// The header of an m4a song: { trackCount, blockCount, priority, reverb, voicegroup pointer, track pointers... }
/// </summary>
public class SongHeader
{
	public int Address { get; init; }

	public int TrackCount { get; init; }

	public int BlockCount { get; init; }

	public int Priority { get; init; }

	public int Reverb { get; init; }

	public int Voicegroup { get; init; }

	public IReadOnlyList<int> Tracks { get; init; }

	public int Length => 8 + 4 * TrackCount;

	public static bool TryRead(IDataModel model, int address, out SongHeader header)
	{
		header = null;
		if (address < 0 || address + 8 > model.Count)
		{
			return false;
		}
		int trackCount = model[address];
		if (trackCount > 16 || address + 8 + 4 * trackCount > model.Count)
		{
			return false;
		}
		int voicegroup = model.ReadPointer(address + 4);
		if (trackCount > 0 && (voicegroup < 0 || voicegroup >= model.Count))
		{
			return false;
		}
		List<int> tracks = new List<int>();
		for (int i = 0; i < trackCount; i++)
		{
			int track = model.ReadPointer(address + 8 + 4 * i);
			if (track < 0 || track >= model.Count)
			{
				return false;
			}
			tracks.Add(track);
		}
		header = new SongHeader
		{
			Address = address,
			TrackCount = trackCount,
			BlockCount = model[address + 1],
			Priority = model[address + 2],
			Reverb = model[address + 3],
			Voicegroup = voicegroup,
			Tracks = tracks
		};
		return true;
	}
}
