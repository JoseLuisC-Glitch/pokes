using System;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public abstract class TileAttribute
{
	public int Behavior { get; set; }

	public int Layer { get; set; }

	public string ErrorInfo { get; protected init; }

	public abstract byte[] Serialize();

	public static TileAttribute Create(byte[] data)
	{
		if (data.Length == 2)
		{
			return new AttributeRSE(data);
		}
		return new AttributeFRLG(data);
	}

	public static TileAttribute Create(byte[] fullData, int start, int length)
	{
		byte[] data = new byte[length];
		Array.Copy(fullData, start, data, 0, length);
		if (length == 2)
		{
			return new AttributeRSE(data);
		}
		return new AttributeFRLG(data);
	}
}
