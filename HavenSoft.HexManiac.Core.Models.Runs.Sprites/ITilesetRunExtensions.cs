using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public static class ITilesetRunExtensions
{
	public static IEnumerable<int> GetFillerTiles(this ISpriteRun tileset)
	{
		byte[] data = tileset.GetData();
		int bytesPerTile = tileset.SpriteFormat.BitsPerPixel * 8;
		int tileCount = data.Length / bytesPerTile;
		for (int i = 0; i < tileCount; i++)
		{
			if (IsFiller(data, i * bytesPerTile, bytesPerTile))
			{
				yield return i;
			}
		}
	}

	public static bool IsFiller(byte[] data, int start, int length)
	{
		return length.Range().All((int i) => data[start + i] == 0);
	}
}
