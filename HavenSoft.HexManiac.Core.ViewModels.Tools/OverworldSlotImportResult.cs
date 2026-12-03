namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class OverworldSlotImportResult
{
	public bool Success { get; set; }

	public string Error { get; set; }

	public int ListAddress { get; set; } = -1;

	public int PaletteAddress { get; set; } = -1;

	public int PaletteId { get; set; }

	public bool CopiedPictures { get; set; }

	public bool CreatedPalette { get; set; }
}
