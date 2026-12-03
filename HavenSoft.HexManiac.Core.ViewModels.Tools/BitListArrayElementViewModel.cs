using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class BitListArrayElementViewModel : ViewModelCore, IReadOnlyList<BitElement>, IEnumerable<BitElement>, IEnumerable, IReadOnlyCollection<BitElement>, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly ChangeHistory<ModelDelta> history;

	private readonly IDataModel model;

	private readonly List<BitElement> children = new List<BitElement>();

	private readonly ArrayRunElementSegment segment;

	private readonly ArrayRun rotatedBitArray;

	private readonly ViewPort viewPort;

	private int start;

	private string theme;

	private bool visible = true;

	private EventHandler dataChanged;

	private EventHandler dataSelected;

	private StubCommand selectAll;

	private StubCommand unselectAll;

	private bool deferChanges;

	public string Name { get; }

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => !string.IsNullOrEmpty(ErrorText);

	public string ErrorText { get; private set; }

	public int ZIndex => 0;

	public ICommand LinkCommand { get; }

	public bool CanMassCopy => rotatedBitArray != null;

	public bool CanMassPaste => rotatedBitArray != null;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public ICommand SelectAll => StubCommand(ref selectAll, () =>
	{
		SetAll(value: true);
	});

	public ICommand UnselectAll => StubCommand(ref unselectAll, () =>
	{
		SetAll(value: false);
	});

	public int Count => children.Count;

	public BitElement this[int index] => children[index];

	public event EventHandler DataChanged
	{
		add
		{
			dataChanged = (EventHandler)Delegate.Combine(dataChanged, value);
		}
		remove
		{
			dataChanged = (EventHandler)Delegate.Remove(dataChanged, value);
		}
	}

	public event EventHandler DataSelected
	{
		add
		{
			dataSelected = (EventHandler)Delegate.Combine(dataSelected, value);
		}
		remove
		{
			dataSelected = (EventHandler)Delegate.Remove(dataSelected, value);
		}
	}

	public void MassCopy(IFileSystem fileSystem)
	{
		StringBuilder content = new StringBuilder();
		foreach (BitElement child in children)
		{
			content.Append(child.IsChecked ? "1" : "0");
		}
		fileSystem.CopyText = content.ToString();
	}

	public void MassPaste(IFileSystem fileSystem)
	{
		string content = fileSystem.CopyText;
		if (!content.All("01".Contains))
		{
			viewPort.RaiseError("Expected only 0s and 1s");
		}
		else if (content.Length != children.Count)
		{
			viewPort.RaiseError($"Expected exactly {children.Count} flags, but there were {content.Length} flags.");
		}
		else
		{
			for (int i = 0; i < children.Count; i++)
			{
				children[i].IsChecked = content[i] == '1';
			}
		}
	}

	private void SetAll(bool value)
	{
		deferChanges = true;
		using (IEnumerator<BitElement> enumerator = GetEnumerator())
		{
			while (enumerator.MoveNext())
			{
				enumerator.Current.IsChecked = value;
			}
		}
		deferChanges = false;
		UpdateModelFromView();
	}

	public BitListArrayElementViewModel(ViewPort viewPort, string name, int start)
	{
		BitListArrayElementViewModel bitListArrayElementViewModel = this;
		this.viewPort = viewPort;
		history = viewPort.ChangeHistory;
		model = viewPort.Model;
		Name = name;
		this.start = start;
		ITableRun array = (ITableRun)model.GetNextRun(start);
		ArrayOffset offset = array.ConvertByteOffsetToArrayOffset(start);
		segment = array.ElementContent[offset.SegmentIndex];
		if (segment is ArrayRunBitArraySegment bitSegment)
		{
			int optionSource = FillBodyFromBitArraySegment(bitSegment);
			LinkCommand = new StubCommand
			{
				CanExecute = (object arg) => optionSource != -134217728,
				Execute = (object arg) =>
				{
					viewPort.Goto.Execute(optionSource);
				}
			};
		}
		else
		{
			if (!(segment is ArrayRunEnumSegment))
			{
				throw new NotImplementedException();
			}
			rotatedBitArray = FillBodyRotated();
			LinkCommand = new StubCommand
			{
				CanExecute = (object arg) => true,
				Execute = (object arg) =>
				{
					viewPort.Goto.Execute(bitListArrayElementViewModel.rotatedBitArray.Start);
				}
			};
		}
		foreach (BitElement child in children)
		{
			AddSilentChild(child);
		}
		UpdateViewFromModel();
	}

	private int FillBodyFromBitArraySegment(ArrayRunBitArraySegment bitSegment)
	{
		int optionSource = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, bitSegment.SourceArrayName);
		model.ReadMultiByteValue(start, bitSegment.Length);
		List<string> names = bitSegment.GetOptions(model)?.ToList() ?? new List<string>();
		if (names.Count == 0)
		{
			ErrorText = "Trying to use " + bitSegment.SourceArrayName + " for a bit-source, but it doesn't exist or has no length.";
			names.Add("UNKNOWN");
		}
		else
		{
			ErrorText = string.Empty;
		}
		for (int i = 0; i < names.Count; i++)
		{
			BitElement element = new BitElement
			{
				BitLabel = names[i]
			};
			children.Add(element);
			element.PropertyChanged += ChildChanged;
		}
		return optionSource;
	}

	private ArrayRun FillBodyRotated()
	{
		ITableRun array = (ITableRun)model.GetNextRun(start);
		string anchor = model.GetAnchorFromAddress(-1, array.Start);
		ArrayRun rotatedBitArray = null;
		foreach (ArrayRun option in model.Arrays)
		{
			if (option.ElementContent[0] is ArrayRunBitArraySegment match && match.SourceArrayName == anchor && option.ElementContent.Count == 1)
			{
				rotatedBitArray = option;
				for (int i = 0; i < option.ElementCount; i++)
				{
					string name = ((option.ElementNames.Count > i) ? option.ElementNames[i] : i.ToString());
					BitElement element = new BitElement
					{
						BitLabel = name
					};
					children.Add(element);
					element.PropertyChanged += ChildChanged;
				}
				break;
			}
			if (rotatedBitArray != null)
			{
				break;
			}
		}
		if (rotatedBitArray == null)
		{
			throw new NotImplementedException($"Trying to Rotate {anchor}:{Name} at {start:X6}, but couldn't find a matching array.");
		}
		return rotatedBitArray;
	}

	public IEnumerator<BitElement> GetEnumerator()
	{
		return children.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return children.GetEnumerator();
	}

	public void UpdateModelFromView()
	{
		if (rotatedBitArray == null)
		{
			for (int i = 0; i < segment.Length; i++)
			{
				byte result = 0;
				for (int j = 0; j < 8 && children.Count > i * 8 + j; j++)
				{
					result += (byte)(children[i * 8 + j].IsChecked ? (1 << j) : 0);
				}
				if (model[start + i] != result)
				{
					history.CurrentChange.ChangeData(model, start + i, result);
				}
			}
		}
		else
		{
			int elementIndex = ((ArrayRun)model.GetNextRun(start)).ConvertByteOffsetToArrayOffset(start).ElementIndex;
			int num = elementIndex / 8;
			int num2 = elementIndex % 8;
			int byteShift = num;
			int bitShift = num2;
			for (int k = 0; k < rotatedBitArray.ElementCount; k++)
			{
				int elementStart = rotatedBitArray.Start + rotatedBitArray.ElementLength * k + byteShift;
				byte bits = model[elementStart];
				bits = ((!children[k].IsChecked) ? ((byte)(bits & (byte)(~(1 << bitShift)))) : ((byte)(bits | (byte)(1 << bitShift))));
				if (bits != model[elementStart])
				{
					history.CurrentChange.ChangeData(model, elementStart, bits);
				}
			}
		}
		dataChanged?.Invoke(this, EventArgs.Empty);
	}

	public void UpdateViewFromModel()
	{
		if (rotatedBitArray == null)
		{
			for (int i = 0; i < segment.Length; i++)
			{
				byte bits = model[start + i];
				for (int j = 0; j < 8 && children.Count > i * 8 + j; j++)
				{
					children[i * 8 + j].PropertyChanged -= ChildChanged;
					children[i * 8 + j].IsChecked = ((bits >> j) & 1) != 0;
					children[i * 8 + j].PropertyChanged += ChildChanged;
				}
			}
			return;
		}
		int elementIndex = ((ArrayRun)model.GetNextRun(start)).ConvertByteOffsetToArrayOffset(start).ElementIndex;
		int num = elementIndex / 8;
		int num2 = elementIndex % 8;
		int byteShift = num;
		int bitShift = num2;
		for (int k = 0; k < rotatedBitArray.ElementCount; k++)
		{
			int elementStart = rotatedBitArray.Start + rotatedBitArray.ElementLength * k + byteShift;
			byte bits2 = model[elementStart];
			children[k].PropertyChanged -= ChildChanged;
			children[k].IsChecked = ((bits2 >> bitShift) & 1) != 0;
			children[k].PropertyChanged += ChildChanged;
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is BitListArrayElementViewModel bitList))
		{
			return false;
		}
		if (Name != bitList.Name)
		{
			return false;
		}
		if (segment != bitList.segment)
		{
			return false;
		}
		if (rotatedBitArray != bitList.rotatedBitArray)
		{
			return false;
		}
		if (!children.Select((BitElement child) => child.BitLabel).SequenceEqual(bitList.children.Select((BitElement child) => child.BitLabel)))
		{
			return false;
		}
		start = bitList.start;
		Visible = other.Visible;
		if (ErrorText != other.ErrorText)
		{
			ErrorText = other.ErrorText;
			NotifyPropertyChanged("ErrorText");
			NotifyPropertyChanged("IsInError");
		}
		for (int i = 0; i < children.Count; i++)
		{
			children[i].PropertyChanged -= ChildChanged;
			children[i].IsChecked = bitList.children[i].IsChecked;
			children[i].PropertyChanged += ChildChanged;
		}
		dataChanged = bitList.dataChanged;
		dataSelected = bitList.dataSelected;
		return true;
	}

	private void ChildChanged(object sender, PropertyChangedEventArgs e)
	{
		if (!deferChanges && !(e.PropertyName == "Visible"))
		{
			UpdateModelFromView();
		}
	}
}
