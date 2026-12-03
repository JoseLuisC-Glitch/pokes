namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

public class CubeUpdateResult
{
	public byte[] Rom { get; set; }

	public string[] Toml { get; set; }

	public CubeUpdateReport Report { get; set; }
}
