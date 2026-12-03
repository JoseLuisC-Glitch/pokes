namespace HavenSoft.HexManiac.Core.Models.Map;

public interface IEventModel
{
	ModelArrayElement Element { get; }

	int X { get; }

	int Y { get; }

	int Elevation { get; }
}
