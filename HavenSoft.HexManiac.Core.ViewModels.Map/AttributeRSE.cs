namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class AttributeRSE : TileAttribute
{
	public AttributeRSE(byte[] data)
	{
		Behavior = data[0];
		Layer = data[1] >> 4;
		if ((data[1] & 0xF) != 0)
		{
			ErrorInfo = "Warning: Expected attribute mask 0F00 to be zero.";
		}
	}

	public override byte[] Serialize()
	{
		return new byte[2]
		{
			(byte)Behavior,
			(byte)(Layer << 4)
		};
	}
}
