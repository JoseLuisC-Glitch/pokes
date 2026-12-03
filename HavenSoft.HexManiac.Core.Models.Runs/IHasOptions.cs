using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface IHasOptions
{
	IReadOnlyList<string> GetOptions(IDataModel model);
}
