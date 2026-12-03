namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

public interface IFormatRunFactory
{
	RunStrategy GetStrategy(string format, bool allowStreamCompressionErrors = false);
}
