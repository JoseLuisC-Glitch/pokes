namespace HavenSoft.HexManiac.Core.Models.Map;

public record BlockCell(int Tile, int Collision)
{
	public int Block => (Collision << 10) | Tile;
}
