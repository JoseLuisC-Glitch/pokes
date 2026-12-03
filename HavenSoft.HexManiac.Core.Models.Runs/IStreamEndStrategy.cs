using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface IStreamEndStrategy
{
	int ExtraLength { get; }

	int GetCount(TableStreamRun table, int start, int elementLength, IReadOnlyList<int> pointerSources);

	/// <summary>
	/// Creates a new TableStreamRun with the changed length, but does not add it to the model.
	/// </summary>
	TableStreamRun Append(TableStreamRun run, ModelDelta token, int length);
}
