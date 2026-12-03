using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class AttributeFRLG : TileAttribute
{
	public int Terrain { get; set; }

	public int Encounter { get; set; }

	public AttributeFRLG(byte[] data)
	{
		Behavior = data[0];
		Terrain = data[1] >> 1;
		Encounter = data[3] & 3;
		Layer = data[3] >> 5;
		if ((data.ReadMultiByteValue(0, 4) & 0x9CFFF900u) != 0L)
		{
			ErrorInfo = "Warning: Expected attribute mask 9CFFF900 to be zero.";
		}
	}

	public override byte[] Serialize()
	{
		return new byte[4]
		{
			(byte)Behavior,
			(byte)(Terrain << 1),
			0,
			(byte)((Layer << 5) | Encounter)
		};
	}
}
