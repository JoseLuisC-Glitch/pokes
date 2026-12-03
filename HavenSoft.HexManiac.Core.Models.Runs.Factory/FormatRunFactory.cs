using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HexManiac.Core.Models.Runs.Factory;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

public class FormatRunFactory : IFormatRunFactory
{
	private readonly bool showFullIVByteRange;

	public FormatRunFactory(bool showFullIVByteRange)
	{
		this.showFullIVByteRange = showFullIVByteRange;
	}

	public RunStrategy GetStrategy(string format, bool allowStreamCompressionErrors = false)
	{
		RunStrategy strategy;
		SpriteFormat spriteFormat;
		PaletteFormat paletteFormat;
		TilesetFormat tilesetFormat;
		TilesetFormat lzTilesetFormat;
		TilemapFormat tilemapFormat;
		TilemapFormat tilemapFormat2;
		SpriteFormat spriteFormat2;
		PaletteFormat paletteFormat2;
		if (format == PCSRun.SharedFormatString)
		{
			strategy = new PCSRunContentStrategy();
		}
		else if (format.StartsWith(AsciiRun.SharedFormatString))
		{
			strategy = new AsciiRunContentStrategy();
		}
		else if (format == BrailleRun.SharedFormatString)
		{
			strategy = new BrailleRunContentStrategy();
		}
		else if (format == EggMoveRun.SharedFormatString)
		{
			strategy = new EggRunContentStrategy();
		}
		else if (format == "`pie`")
		{
			strategy = new PIERunContentStrategy();
		}
		else if (format == PLMRun.SharedFormatString)
		{
			strategy = new PLMRunContentStrategy();
		}
		else if (format == XSERun.SharedFormatString)
		{
			strategy = new XseRunContentStrategy();
		}
		else if (format == BSERun.SharedFormatString)
		{
			strategy = new BseRunContentStrategy();
		}
		else if (format == ASERun.SharedFormatString)
		{
			strategy = new AseRunContentStrategy();
		}
		else if (format == TSERun.SharedFormatString)
		{
			strategy = new TseRunContentStrategy();
		}
		else if (format.StartsWith(OverworldSpriteListRun.SharedFormatString.Substring(0, OverworldSpriteListRun.SharedFormatString.Length - 1)))
		{
			strategy = new OverworldSpriteListContentStrategy(this, format);
		}
		else if (format == TrainerPokemonTeamRun.SharedFormatString)
		{
			strategy = new TrainerPokemonTeamRunContentStrategy(showFullIVByteRange);
		}
		else if (format == ExpansionTrainerTeamRun.SharedFormatString)
		{
			strategy = new ExpansionTrainerTeamRunContentStrategy();
		}
		else if (format == MapAnimationTilesRun.SharedFormatString)
		{
			strategy = new MapAnimationTilesStrategy();
		}
		else if (LzSpriteRun.TryParseSpriteFormat(format, out spriteFormat))
		{
			if (allowStreamCompressionErrors)
			{
				spriteFormat = new SpriteFormat(spriteFormat.BitsPerPixel, spriteFormat.TileWidth, spriteFormat.TileHeight, spriteFormat.PaletteHint, allowStreamCompressionErrors);
			}
			strategy = new LzSpriteRunContentStrategy(spriteFormat);
		}
		else if (LzPaletteRun.TryParsePaletteFormat(format, out paletteFormat))
		{
			if (allowStreamCompressionErrors)
			{
				paletteFormat = new PaletteFormat(paletteFormat.Bits, paletteFormat.Pages, paletteFormat.InitialBlankPages, allowStreamCompressionErrors);
			}
			strategy = new LzPaletteRunContentStrategy(paletteFormat);
		}
		else if (TilesetRun.TryParseTilesetFormat(format, out tilesetFormat))
		{
			strategy = new TilesetRunContentStrategy(tilesetFormat);
		}
		else if (LzTilesetRun.TryParseTilesetFormat(format, out lzTilesetFormat))
		{
			strategy = new LzTilesetRunContentStrategy(lzTilesetFormat);
		}
		else if (LzTilemapRun.TryParseTilemapFormat(format, out tilemapFormat))
		{
			strategy = new LzTilemapRunContentStrategy(tilemapFormat);
		}
		else if (TilemapRun.TryParseTilemapFormat(format, out tilemapFormat2))
		{
			strategy = new TilemapRunContentStrategy(tilemapFormat2);
		}
		else if (SpriteRun.TryParseSpriteFormat(format, out spriteFormat2))
		{
			strategy = new SpriteRunContentStrategy(spriteFormat2);
		}
		else if (format == BlockmapRun.SharedFormatString)
		{
			strategy = new BlockmapRunContentStrategy();
		}
		else if (PaletteRun.TryParsePaletteFormat(format, out paletteFormat2))
		{
			strategy = new PaletteRunContentStrategy(paletteFormat2);
		}
		else
		{
			if (format.IndexOf("[") < 0 || format.IndexOf("[") >= format.IndexOf("]"))
			{
				return null;
			}
			strategy = new TableStreamRunContentStrategy();
		}
		strategy.Format = format;
		return strategy;
	}
}
