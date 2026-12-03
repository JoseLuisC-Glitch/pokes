using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class SignpostEventViewModel : BaseEventViewModel
{
	private readonly Action<int> gotoAddress;

	private string argText;

	private string pointerText;

	private string signpostText;

	public ObservableCollection<string> KindOptions { get; } = new ObservableCollection<string>();

	public int Kind
	{
		get
		{
			if (!element.TryGetValue("kind", out var value))
			{
				return -1;
			}
			return value;
		}
		set
		{
			ClearDestinationFormat();
			bool wasPointer = element.GetValue("kind") < 5;
			bool isPointer = value < 5;
			if (wasPointer && !isPointer)
			{
				element.SetAddress("arg", -134217728, writeDestinationFormat: false);
			}
			element.SetValue("kind", value);
			NotifyPropertiesChanged("ShowArg", "ShowPointer", "ShowHiddenItemProperties");
			if (ShowHiddenItemProperties)
			{
				NotifyPropertyChanged("ItemID");
			}
			SetDestinationFormat();
			if (wasPointer != isPointer)
			{
				element.SetValue("arg", 0);
				argText = null;
				pointerText = null;
				NotifyPropertiesChanged("ArgText", "PointerText", "ShowSignpostText", "ItemID", "HiddenItemID", "Quantity", "CanGotoScript", "CanGenerateNewHiddenItemID");
			}
		}
	}

	public bool ShowArg => Kind == 8;

	public string ArgText
	{
		get
		{
			if (argText != null)
			{
				return argText;
			}
			argText = element.GetValue("arg").ToString("X8");
			return argText;
		}
		set
		{
			argText = value;
			if (value.TryParseHex(out var result))
			{
				element.SetValue("arg", result);
			}
		}
	}

	public bool CanCreateScript
	{
		get
		{
			if (ShowPointer)
			{
				return IsValidScriptFreespace(Pointer);
			}
			return false;
		}
	}

	public bool ShowPointer => Kind < 5;

	public int Pointer
	{
		get
		{
			return element.GetAddress("arg");
		}
		set
		{
			SetPointer(value, new ModelDelta());
		}
	}

	public string PointerText
	{
		get
		{
			if (pointerText != null)
			{
				return pointerText;
			}
			int value = element.GetAddress("arg");
			return GetAddressText(value, ref pointerText);
		}
		set
		{
			ClearDestinationFormat();
			SetAddressText(value, ref pointerText, "arg", writeFormat: false);
			IFormattedRun run = element.Model.GetNextRun(Pointer);
			if (run.Start == Pointer && run is NoInfoRun && !IsValidScriptFreespace(Pointer))
			{
				SetDestinationFormat();
			}
			NotifyPropertiesChanged("PointerText", "Pointer", "ArgText", "CanGotoScript", "CanCreateScript");
			UpdateScriptError(Pointer);
		}
	}

	public bool CanGotoScript
	{
		get
		{
			if (0 <= Pointer)
			{
				return Pointer < element.Model.Count;
			}
			return false;
		}
	}

	public bool ShowHiddenItemProperties
	{
		get
		{
			if (Kind >= 5)
			{
				return Kind <= 7;
			}
			return false;
		}
	}

	public ObservableCollection<string> ItemOptions { get; } = new ObservableCollection<string>();

	public int ItemID
	{
		get
		{
			return HiddenItemEncoding.GetItem(element.Model, element.Start + 8);
		}
		set
		{
			HiddenItemEncoding.SetItem(element.Model, element.Token, element.Start + 8, value);
			NotifyPropertyChanged("ItemID");
		}
	}

	/// <summary>The hidden item's flag is FLAG_HIDDEN_ITEMS_START plus this.</summary>
	public int HiddenItemID
	{
		get
		{
			return HiddenItemEncoding.GetFlagOffset(element.Model, element.Start + 8);
		}
		set
		{
			HiddenItemEncoding.SetFlagOffset(element.Model, element.Token, element.Start + 8, value.LimitToRange(0, HiddenItemEncoding.MaxFlagOffset(element.Model)));
			NotifyPropertyChanged("CanGenerateNewHiddenItemID");
		}
	}

	public byte Quantity
	{
		get
		{
			return (byte)(element.Model[element.Start + 11] & 0x7F);
		}
		set
		{
			byte newValue = (byte)SystemExtensions.LimitToRange(value, 0, 127);
			byte previous = element.Model[element.Start + 11];
			newValue |= (byte)(previous & 0x80);
			Token.ChangeData(element.Model, element.Start + 11, newValue);
			NotifyPropertyChanged("Quantity");
		}
	}

	public bool IsUnderFoot
	{
		get
		{
			return element.Model[element.Start + 11] >= 128;
		}
		set
		{
			byte newValue = (byte)(value ? 128 : 0);
			byte previous = element.Model[element.Start + 11];
			newValue |= (byte)(previous & 0x7F);
			Token.ChangeData(element.Model, element.Start + 11, newValue);
			NotifyPropertyChanged("IsUnderFoot");
		}
	}

	public bool CanGenerateNewHiddenItemID
	{
		get
		{
			if (ShowHiddenItemProperties)
			{
				return HiddenItemID == 0;
			}
			return false;
		}
	}

	public bool ShowSignpostText => EventTemplate.GetSignpostTextPointer(element.Model, this) != -134217728;

	public string SignpostText
	{
		get
		{
			if (signpostText != null)
			{
				return signpostText;
			}
			signpostText = GetText(EventTemplate.GetSignpostTextPointer(element.Model, this));
			return signpostText;
		}
		set
		{
			signpostText = value;
			int newAddress = SetText(EventTemplate.GetSignpostTextPointer(element.Model, this), value, "SignpostText");
			if (newAddress >= 0)
			{
				DataMoved.Raise(this, new DataMovedEventArgs("Text", newAddress));
			}
		}
	}

	public event EventHandler<DataMovedEventArgs> DataMoved;

	public SignpostEventViewModel(ModelArrayElement signpostEvent, Action<int> gotoAddress)
		: base(signpostEvent, "signpostCount")
	{
		if (signpostEvent.Model.TryGetList("MapSignpostKindOptions", out ValidationList names))
		{
			names.ForEach(KindOptions.Add);
		}
		foreach (string item in signpostEvent.Model.GetOptions("data.items.stats"))
		{
			ItemOptions.Add(item);
		}
		SetDestinationFormat();
		this.gotoAddress = gotoAddress;
		if (ShowPointer)
		{
			UpdateScriptError(Pointer);
		}
	}

	public void SetDestinationFormat()
	{
		SetDestinationFormat(new ModelDelta());
	}

	private void SetDestinationFormat(ModelDelta token)
	{
		if (ShowPointer && Pointer >= 0 && Pointer < element.Model.Count)
		{
			XSERun destinationRun = new XSERun(Pointer, SortedSpan<int>.None);
			IFormattedRun existingRun = element.Model.GetNextRun(destinationRun.Start);
			if (existingRun.Start >= destinationRun.Start && (existingRun.Start != destinationRun.Start || existingRun is NoInfoRun))
			{
				element.Model.ObserveRunWritten(token, destinationRun);
			}
		}
	}

	public void ClearDestinationFormat()
	{
		if (ShowPointer && Pointer >= 0 && Pointer < element.Model.Count)
		{
			int destination = Pointer;
			IFormattedRun run = element.Model.GetNextRun(Pointer);
			if (run.Start == destination && (run.PointerSources == null || run.PointerSources.Count <= 0))
			{
				element.Model.ClearFormat(element.Token, destination, 1);
			}
		}
	}

	public void CreateScript()
	{
		int start = ((Pointer == -134217728 || !IsValidScriptFreespace(Pointer)) ? element.Model.FindFreeSpace(element.Model.FreeSpaceStart, 16) : Pointer);
		int textStart = start + 9;
		Token.ChangeData(element.Model, start, new byte[10]
		{
			15,
			0,
			(byte)textStart,
			(byte)(textStart >> 8),
			(byte)(textStart >> 16),
			(byte)((textStart >> 24) + 8),
			9,
			3,
			2,
			255
		});
		element.Model.ObserveRunWritten(Token, new PointerRun(start + 2));
		element.Model.ObserveRunWritten(Token, new PCSRun(element.Model, textStart, 1, SortedSpan.One(start + 2)));
		SetPointer(start, Token);
		gotoAddress(start);
	}

	private void SetPointer(int value, ModelDelta formatToken)
	{
		ClearDestinationFormat();
		element.SetAddress("arg", value, writeDestinationFormat: false);
		IFormattedRun run = element.Model.GetNextRun(Pointer);
		if (run.Start == Pointer && run is NoInfoRun && !IsValidScriptFreespace(Pointer))
		{
			SetDestinationFormat(formatToken);
		}
		UpdateScriptError(element.GetAddress("arg"));
		pointerText = (argText = null);
		NotifyPropertiesChanged("PointerText", "ArgText", "CanGotoScript", "CanCreateScript");
	}

	public void GotoScript()
	{
		IFormattedRun run = element.Model.GetNextRun(Pointer);
		if (run.Start == Pointer && run is NoInfoRun)
		{
			SetDestinationFormat();
		}
		gotoAddress(Pointer);
	}

	public void GenerateNewHiddenItemID()
	{
		IDataModel model = element.Model;
		HashSet<int> usedIDs = new HashSet<int>(from signpost in AllMapsModel.Create(model).SelectMany((MapBankModel bank) => bank).SelectMany((MapModel map) => map.Events.Signposts)
			where signpost.IsHiddenItem
			select signpost.HiddenItemFlag);
		int match = 0;
		for (int i = 1; i <= HiddenItemEncoding.MaxFlagOffset(model); i++)
		{
			if (!usedIDs.Contains(i))
			{
				match = i;
				break;
			}
		}
		HiddenItemID = match;
		NotifyPropertyChanged("HiddenItemID");
	}

	public override void Render(IDataModel model, LayoutModel layout)
	{
		EventRender = BaseEventViewModel.BuildEventRender(UncompressedPaletteColor.Pack(31, 0, 0));
	}
}
