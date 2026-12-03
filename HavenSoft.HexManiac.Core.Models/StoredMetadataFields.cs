namespace HavenSoft.HexManiac.Core.Models;

public class StoredMetadataFields
{
	public int FreeSpaceSearch { get; set; } = -1;

	public int FreeSpaceBuffer { get; set; } = -1;

	public int NextExportID { get; set; }

	public bool ShowRawIVByteForTrainer { get; set; }

	public string MetadataLayout { get; set; }
}
