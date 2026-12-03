using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>Writing pointers the way the rest of the editor does, so the pointer bookkeeping (what points where) stays right.</summary>
public static class IntroEdit
{
	/// <summary>Points the 4 bytes at 'source' to a new destination. The old destination forgets this pointer and the new one learns it.</summary>
	public static void Repoint(IDataModel model, ModelDelta token, int source, int destination)
	{
		model.ClearFormat(token, source, 4);
		model.WritePointer(token, source, destination);
		model.ObserveRunWritten(token, new PointerRun(source));
	}

	/// <summary>Finds room for new data (or makes room at the end of the ROM) and returns its address. The room is not written.</summary>
	public static int AllocateData(IDataModel model, ModelDelta token, int length)
	{
		int address = model.FindFreeSpace(model.FreeSpaceStart, length);
		if (address < 0)
		{
			address = model.Count;
			model.ExpandData(token, model.Count + length + 16);
		}
		return address;
	}
}
