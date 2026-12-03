using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One slot of a voicegroup (or one distinct instrument of it): the 12 byte ToneData entry a song's VOICE command selects.</summary>
public class InstrumentItem : ViewModelCore
{
	private readonly List<int> sameSlots = new List<int>();

	public int Slot { get; }

	public int Address { get; }

	public ToneData Tone { get; }

	public bool IsBeyondEnd { get; }

	public bool IsValid
	{
		get
		{
			if (Tone != null)
			{
				return Tone.IsValid;
			}
			return false;
		}
	}

	/// <summary>The 12 bytes as hex: two instruments with the same key sound the same.</summary>
	public string BytesKey { get; }

	/// <summary>What the instrument is: "Sample 5.2 KB, 13379 Hz, 0.39 s", "Square wave 1, 50% duty", ...</summary>
	public string Description { get; }

	public string Label
	{
		get
		{
			string also = ((sameSlots.Count == 0) ? string.Empty : ("  (also " + string.Join(", ", from slot in sameSlots.Take(4)
				select "#" + slot) + ((sameSlots.Count > 4) ? ", ..." : string.Empty) + ")"));
			return $"#{Slot}  {Description}{(IsBeyondEnd ? "  (past the end of this voicegroup)" : string.Empty)}{also}";
		}
	}

	public InstrumentItem(IDataModel model, int slot, int address, bool beyondEnd)
	{
		int num = address;
		bool flag = beyondEnd;
		Slot = slot;
		Address = num;
		IsBeyondEnd = flag;
		Tone = ToneData.Read(model, address);
		Description = ((Tone == null) ? "(outside the ROM)" : Tone.Describe(model));
		BytesKey = ((Tone == null) ? string.Empty : string.Concat(from i in Enumerable.Range(0, 12)
			select model[address + i].ToString("X2")));
	}

	/// <summary>Another slot of the same voicegroup holds this very instrument.</summary>
	public void AddSameSlot(int slot)
	{
		sameSlots.Add(slot);
		NotifyPropertyChanged("Label");
	}

	public override string ToString()
	{
		return Label;
	}
}
