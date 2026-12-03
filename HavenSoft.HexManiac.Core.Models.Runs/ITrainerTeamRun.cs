using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Marker for the runs that the map editor's trainer panel and the trainer table tool can edit as a team.
/// </summary>
public interface ITrainerTeamRun : IStreamRun, IFormattedRun, ISearchTreePayload, ITableRun, IAppendToBuilderRun
{
	IEnumerable<int> Search(string parentArrayName, int id);

	/// <summary>
	/// Like IStreamRun.DeserializeRun, but can also fill in each Pokémon's moves (the last 4 level-up moves at its level)
	/// and/or reset the held items to the species default.
	/// </summary>
	ITrainerTeamRun DeserializeRun(string content, ModelDelta token, bool setDefaultMoves, bool setDefaultItems, out IReadOnlyList<int> changedOffsets);
}
