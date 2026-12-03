using System;
using System.IO;
using System.Text;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>
/// The files that are copied next to the program by the build (see HexManiac.WPF.csproj):
/// resources/cube_emerald.bps.gz and resources/cube_emerald.toml.
/// </summary>
public class ShippedCubeResources : ICubeResources
{
	public const string PatchFileName = "cube_emerald.bps.gz";

	public const string TomlFileName = "cube_emerald.toml";

	public const string VersionsFileName = "cube_versions.fp";

	private readonly string folder;

	public string Location => Path.GetFullPath(folder);

	/// <param name="folder">Defaults to the 'resources' folder next to the program.</param>
	public ShippedCubeResources(string folder = null)
	{
		this.folder = folder ?? Path.Combine(AppContext.BaseDirectory, "resources");
	}

	public byte[] ReadPatch()
	{
		string path = Path.Combine(folder, "cube_emerald.bps.gz");
		if (!File.Exists(path))
		{
			return null;
		}
		return File.ReadAllBytes(path);
	}

	public byte[] ReadVersions()
	{
		string path = Path.Combine(folder, "cube_versions.fp");
		if (!File.Exists(path))
		{
			return null;
		}
		return File.ReadAllBytes(path);
	}

	public string[] ReadToml()
	{
		string path = Path.Combine(folder, "cube_emerald.toml");
		if (!File.Exists(path))
		{
			return null;
		}
		return File.ReadAllLines(path, Encoding.UTF8);
	}
}
