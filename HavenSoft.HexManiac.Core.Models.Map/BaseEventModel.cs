namespace HavenSoft.HexManiac.Core.Models.Map;

public record BaseEventModel(ModelArrayElement Element) : IEventModel
{
	public int X
	{
		get
		{
			if (!Element.TryGetValue("x", out var x))
			{
				return 0;
			}
			return x;
		}
	}

	public int Y
	{
		get
		{
			if (!Element.TryGetValue("y", out var y))
			{
				return 0;
			}
			return y;
		}
	}

	public int Elevation
	{
		get
		{
			if (!Element.TryGetValue("elevation", out var elevation))
			{
				return 0;
			}
			return elevation;
		}
	}
}
