using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

/// <summary>
/// Format Specifier:     ""
/// Expected usage:
///                 This format represents text using the pokemon character set.
/// </summary>
public class PCSRunContentStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAdress)
	{
		return 1;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		int length = PCSString.ReadString(owner, destination, allowCharacterRepeates: true);
		if (length < 1)
		{
			return false;
		}
		if (!(token is NoDataChangeDeltaModel))
		{
			IFormattedRun existingRun = owner.GetNextRun(destination);
			if (existingRun.Start < destination)
			{
				return false;
			}
			if (existingRun.Start > destination && existingRun.Start < destination + length)
			{
				return false;
			}
			owner.ObserveRunWritten(token, new PCSRun(owner, destination, length));
		}
		return true;
	}

	public override bool Matches(IFormattedRun run)
	{
		return run is PCSRun;
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		return new PCSRun(owner, destination, 1);
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		int length = PCSString.ReadString(model, run.Start, allowCharacterRepeates: true);
		if (length > 0)
		{
			PCSRun newRun = new PCSRun(model, run.Start, length, run.PointerSources);
			if (!newRun.Equals(run))
			{
				model.ClearFormat(token, newRun.Start, newRun.Length);
			}
			run = newRun;
		}
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		int length = PCSString.ReadString(model, dataIndex, allowCharacterRepeates: true);
		if (length < 0)
		{
			return new ErrorInfo("Format was specified as a string, but no string was recognized.");
		}
		if (PokemonModel.SpanContainsAnchor(model, dataIndex, length))
		{
			return new ErrorInfo("Format was specified as a string, but a string would overlap the next anchor.");
		}
		run = new PCSRun(model, dataIndex, length);
		return ErrorInfo.NoError;
	}
}
