namespace HavenSoft.HexManiac.Core;

/// <summary>The numbers stored in a BPS patch header/footer. Cheap to read, does not decode any action.</summary>
public class BpsInfo
{
	public long SourceSize { get; init; }

	public long TargetSize { get; init; }

	public uint SourceCrc32 { get; init; }

	public uint TargetCrc32 { get; init; }

	public uint PatchCrc32 { get; init; }
}
