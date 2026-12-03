namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>Where the CUBE patch and the matching HexManiac metadata (.toml) come from.</summary>
public interface ICubeResources
{
	/// <summary>Where the files are expected, for error messages.</summary>
	string Location { get; }

	/// <summary>The bytes of the shipped patch (gzip-compressed BPS), or null if it is not there.</summary>
	byte[] ReadPatch();

	/// <summary>The lines of the shipped CUBE .toml, or null if it is not there.</summary>
	string[] ReadToml();

	/// <summary>What the older CUBE versions look like (gzip file written by CubeFingerprint.Write), or null if it is not there.</summary>
	byte[] ReadVersions();
}
