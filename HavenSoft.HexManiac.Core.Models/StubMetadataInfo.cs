using HavenSoft.AutoImplement.Delegation;

namespace HavenSoft.HexManiac.Core.Models;

public class StubMetadataInfo : IMetadataInfo
{
	public PropertyImplementation<string> VersionNumber = new PropertyImplementation<string>();

	public PropertyImplementation<bool> IsPublicRelease = new PropertyImplementation<bool>(initialValue: false);

	string IMetadataInfo.VersionNumber => VersionNumber.get();

	bool IMetadataInfo.IsPublicRelease => IsPublicRelease.get();
}
