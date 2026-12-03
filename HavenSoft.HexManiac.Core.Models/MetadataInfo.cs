using System.Diagnostics;
using System.Reflection;

namespace HavenSoft.HexManiac.Core.Models;

internal class MetadataInfo : IMetadataInfo
{
	public string VersionNumber { get; }

	public bool IsPublicRelease => FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).FilePrivatePart == 0;

	public MetadataInfo()
	{
		FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location);
		VersionNumber = ((fvi.FileBuildPart == 0) ? $"{fvi.FileMajorPart}.{fvi.FileMinorPart}" : $"{fvi.FileMajorPart}.{fvi.FileMinorPart}.{fvi.FileBuildPart}");
		if (fvi.FilePrivatePart != 0)
		{
			VersionNumber = VersionNumber + "." + fvi.FilePrivatePart;
		}
	}
}
