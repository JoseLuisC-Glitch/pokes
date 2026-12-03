namespace HavenSoft.HexManiac.Core.Models;

public interface IMetadataInfo
{
	string VersionNumber { get; }

	bool IsPublicRelease { get; }
}
