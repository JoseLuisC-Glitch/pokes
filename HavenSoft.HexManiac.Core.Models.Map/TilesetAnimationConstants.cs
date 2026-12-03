using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// The RAM/ROM locations the tileset animation engine uses. They come from the ROM's metadata ([[UnmappedConstant]] entries),
/// because they differ between games and between decomp builds.
/// </summary>
public record TilesetAnimationConstants(int Buffer, int BufferSize, int PrimaryCounter, int PrimaryMax, int PrimaryCallback, int SecondaryCounter, int SecondaryMax, int SecondaryCallback, int PrimaryTiles)
{
	public const string Prefix = "tilesetanim.";

	public static bool TryRead(IDataModel model, out TilesetAnimationConstants constants)
	{
		constants = null;
		int buffer = Get("buffer");
		int bufferSize = Get("buffersize");
		int pCounter = Get("primary.counter");
		int pMax = Get("primary.max");
		int pCallback = Get("primary.callback");
		int sCounter = Get("secondary.counter");
		int sMax = Get("secondary.max");
		int sCallback = Get("secondary.callback");
		int primaryTiles = Get("primarytiles");
		if (primaryTiles < 0)
		{
			primaryTiles = (model.IsFRLG() ? 640 : 512);
		}
		if (new int[8] { buffer, bufferSize, pCounter, pMax, pCallback, sCounter, sMax, sCallback }.Any((int value) => value < 0))
		{
			return false;
		}
		constants = new TilesetAnimationConstants(buffer, bufferSize, pCounter, pMax, pCallback, sCounter, sMax, sCallback, primaryTiles);
		return true;
		int Get(string name)
		{
			if (!model.TryGetUnmappedConstant("tilesetanim." + name, out var value))
			{
				return -1;
			}
			return value;
		}
	}
}
