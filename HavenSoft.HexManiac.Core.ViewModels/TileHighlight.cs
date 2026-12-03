namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>A rectangle drawn over a tileset picture (scaled pixels).</summary>
public record TileHighlight(double X, double Y, double Width, double Height, bool Selected);
