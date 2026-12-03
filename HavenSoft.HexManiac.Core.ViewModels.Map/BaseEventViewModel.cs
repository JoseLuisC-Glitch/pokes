using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public abstract class BaseEventViewModel : ViewModelCore, IEventViewModel, IEquatable<IEventViewModel>, INotifyPropertyChanged
{
	private StubCommand cycleEventCommand;

	protected readonly ModelArrayElement element;

	private readonly string parentLengthField;

	private bool ignoreUpdateXY;

	private string xy;

	private bool hasScriptAddressError;

	private string scriptAddressError;

	private static readonly Point[] focalPoints = new Point[4]
	{
		new Point(0, 7),
		new Point(7, 0),
		new Point(15, 8),
		new Point(8, 15)
	};

	public ICommand CycleEventCommand => StubCommand(ref cycleEventCommand, (EventCycleDirection direction) =>
	{
		CycleEvent?.Invoke(this, direction);
	});

	public ModelArrayElement Element => element;

	public ModelDelta Token => element.Token;

	public string EventType => GetType().Name.Replace("EventViewModel", " Event");

	public string EventIndex => $"{element.ArrayIndex + 1} / {element.Table.ElementCount}";

	public virtual int TopOffset => 0;

	public virtual int LeftOffset => 0;

	public int X
	{
		get
		{
			return element.GetValue("x");
		}
		set
		{
			element.SetValue("x", value);
			NotifyPropertyChanged("X");
			if (!ignoreUpdateXY)
			{
				xy = null;
			}
			NotifyPropertyChanged("XY");
			RaiseEventVisualUpdated();
		}
	}

	public int Y
	{
		get
		{
			return element.GetValue("y");
		}
		set
		{
			element.SetValue("y", value);
			NotifyPropertyChanged("Y");
			if (!ignoreUpdateXY)
			{
				xy = null;
			}
			NotifyPropertyChanged("XY");
			RaiseEventVisualUpdated();
		}
	}

	public string XY
	{
		get
		{
			if (xy == null)
			{
				xy = $"({X}, {Y})";
			}
			return xy;
		}
		set
		{
			xy = value;
			string[] parts = value.Split(new char[4] { ',', ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 2)
			{
				ignoreUpdateXY = true;
				if (parts[0].TryParseInt(out var x))
				{
					X = x;
				}
				if (parts[1].TryParseInt(out var y))
				{
					Y = y;
				}
				ignoreUpdateXY = false;
			}
		}
	}

	public int Elevation
	{
		get
		{
			return element.GetValue("elevation");
		}
		set
		{
			element.SetValue("elevation", value);
		}
	}

	public IPixelViewModel EventRender { get; protected set; }

	public bool HasScriptAddressError
	{
		get
		{
			return hasScriptAddressError;
		}
		private set
		{
			Set(ref hasScriptAddressError, value, "HasScriptAddressError");
		}
	}

	public string ScriptAddressError
	{
		get
		{
			return scriptAddressError;
		}
		private set
		{
			Set(ref scriptAddressError, value, "ScriptAddressError");
		}
	}

	public event EventHandler EventVisualUpdated;

	public event EventHandler<EventCycleDirection> CycleEvent;

	public BaseEventViewModel(ModelArrayElement element, string parentLengthField)
	{
		this.element = element;
		this.parentLengthField = parentLengthField;
	}

	protected void UpdateScriptError(int address)
	{
		if (address == -134217728)
		{
			ScriptAddressError = "Event has no script.";
			HasScriptAddressError = true;
			return;
		}
		if (address < 0 || address >= element.Model.Count)
		{
			ScriptAddressError = "Address is not valid.";
			HasScriptAddressError = true;
			return;
		}
		IFormattedRun run = element.Model.GetNextRun(address);
		if (run.Start != address || (!(run is XSERun) && !(run is NoInfoRun)))
		{
			ScriptAddressError = (IsValidScriptFreespace(address) ? "Freespace found at that address." : "No script found at that address.");
			HasScriptAddressError = true;
		}
		else
		{
			HasScriptAddressError = false;
			ScriptAddressError = string.Empty;
		}
	}

	protected bool IsValidScriptFreespace(int address)
	{
		if (address == -134217728)
		{
			return true;
		}
		if (address < 0 || address >= element.Model.Count - 10)
		{
			return false;
		}
		for (int i = 0; i < 10; i++)
		{
			if (element.Model[address + i] != byte.MaxValue)
			{
				return false;
			}
		}
		IFormattedRun run = element.Model.GetNextRun(address);
		IFormattedRun nextRun = element.Model.GetNextRun(address + 1);
		if (address != run.Start)
		{
			return false;
		}
		if (run is NoInfoRun)
		{
			return nextRun.Start > address + 10;
		}
		return false;
	}

	public bool Delete()
	{
		return DeleteElement(parentLengthField);
	}

	public virtual bool Equals(IEventViewModel other)
	{
		if (!(other is BaseEventViewModel bem))
		{
			return false;
		}
		return bem.element.Start == element.Start;
	}

	public abstract void Render(IDataModel model, LayoutModel layout);

	protected void RaiseEventVisualUpdated()
	{
		EventVisualUpdated.Raise(this);
	}

	/// <summary>the segment as it is for the element at this address: a switch field (like the argument of a signpost) is a pointer or a number, depending on another field. Null if it is not a pointer.</summary>
	private static ArrayRunElementSegment GetPointerSegment(IDataModel model, ITableRun table, ArrayRunElementSegment segment, int address)
	{
		if (segment is ArrayRunRecordSegment record)
		{
			segment = record.CreateConcrete(model, table, address);
		}
		if (segment.Type != ElementContentType.Pointer)
		{
			return null;
		}
		return segment;
	}

	protected bool DeleteElement(string parentCountField)
	{
		ITableRun table = element.Table;
		IDataModel model = element.Model;
		ModelDelta token = element.Token;
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(element.Start);
		int editCount = table.ElementCount - offset.ElementIndex - 1;
		for (int i = 0; i < editCount; i++)
		{
			int destinationStart = element.Start + i * element.Length;
			int sourceStart = destinationStart + element.Length;
			ArrayRunElementSegment[] oldPointer = new ArrayRunElementSegment[table.ElementContent.Count];
			ArrayRunElementSegment[] newPointer = new ArrayRunElementSegment[table.ElementContent.Count];
			int segmentStart = 0;
			for (int j = 0; j < table.ElementContent.Count; j++)
			{
				if (table.ElementContent[j] is ArrayRunRecordSegment)
				{
					oldPointer[j] = GetPointerSegment(model, table, table.ElementContent[j], destinationStart + segmentStart);
					newPointer[j] = GetPointerSegment(model, table, table.ElementContent[j], sourceStart + segmentStart);
				}
				segmentStart += table.ElementContent[j].Length;
			}
			int segmentOffset = 0;
			for (int k = 0; k < table.ElementContent.Count; k++)
			{
				int source = element.Start + (i + 1) * element.Length + segmentOffset;
				int destination = source - element.Length;
				int length = table.ElementContent[k].Length;
				if (table.ElementContent[k] is ArrayRunRecordSegment)
				{
					if (oldPointer[k] != null)
					{
						model.UpdateArrayPointer(token, null, null, 0, destination, -134217728);
					}
					int pointer = ((newPointer[k] == null) ? (-134217728) : model.ReadPointer(source));
					if (pointer >= 0)
					{
						model.UpdateArrayPointer(token, newPointer[k], table.ElementContent, offset.ElementIndex, destination, pointer);
					}
					else
					{
						model.WriteMultiByteValue(destination, length, token, model.ReadMultiByteValue(source, length));
					}
				}
				else if (table.ElementContent[k].Type == ElementContentType.Pointer)
				{
					model.UpdateArrayPointer(token, table.ElementContent[k], table.ElementContent, offset.ElementIndex, destination, model.ReadPointer(source));
				}
				else
				{
					model.WriteMultiByteValue(destination, length, token, model.ReadMultiByteValue(source, length));
				}
				segmentOffset += length;
			}
		}
		if (table.ElementCount > 1)
		{
			int lastStart = table.Start + (table.ElementCount - 1) * table.ElementLength;
			int segmentStart2 = 0;
			foreach (ArrayRunElementSegment segment in table.ElementContent)
			{
				if (segment is ArrayRunRecordSegment && GetPointerSegment(model, table, segment, lastStart + segmentStart2) != null)
				{
					model.UpdateArrayPointer(token, null, null, 0, lastStart + segmentStart2, -134217728);
				}
				segmentStart2 += segment.Length;
			}
			ITableRun shorterTable = table.Append(token, -1);
			model.ObserveRunWritten(token, shorterTable);
		}
		else
		{
			foreach (int source2 in table.PointerSources)
			{
				model.UpdateArrayPointer(token, null, null, 0, source2, -134217728);
				if (model.GetNextRun(source2) is ITableRun parentTable)
				{
					new ModelArrayElement(model, parentTable.Start, 0, () => token, parentTable).SetValue(parentCountField, 0);
				}
			}
			model.ClearFormatAndData(token, table.Start, table.Length);
		}
		return true;
	}

	protected string GetText(int pointer)
	{
		if (pointer == -134217728)
		{
			return null;
		}
		int address = element.Model.ReadPointer(pointer);
		if (address < 0 || address >= element.Model.Count)
		{
			return null;
		}
		IFormattedRun run = element.Model.GetNextRun(address);
		if (run.Start != address)
		{
			if (run.Start < address)
			{
				return null;
			}
			int length = PCSString.ReadString(element.Model, address, allowCharacterRepeates: true);
			if (run.Start < address + length || length < 1)
			{
				return null;
			}
			run = new PCSRun(element.Model, address, length, SortedSpan.One(pointer));
			if (element.Model.GetNextRun(pointer).Start >= pointer + 4)
			{
				element.Model.ObserveRunWritten(element.Token, new PointerRun(pointer));
			}
			element.Model.ObserveRunWritten(element.Token, run);
		}
		PCSRun pcs = run as PCSRun;
		if (pcs == null)
		{
			int length2 = PCSString.ReadString(element.Model, address, allowCharacterRepeates: true);
			element.Model.ClearFormat(element.Token, address, length2);
			pcs = new PCSRun(element.Model, address, length2, run.PointerSources);
		}
		if (pcs.Length < 1)
		{
			return string.Empty;
		}
		return pcs.SerializeRun();
	}

	protected int SetText(int pointer, string text, [CallerMemberName] string propertyName = null)
	{
		if (pointer == -134217728)
		{
			return -134217728;
		}
		int address = element.Model.ReadPointer(pointer);
		if (address < 0 || address >= element.Model.Count)
		{
			return -1;
		}
		if (!(element.Model.GetNextRun(address) is PCSRun pcs))
		{
			return -1;
		}
		IStreamRun newRun = pcs.DeserializeRun(text, element.Token, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
		element.Model.ObserveRunWritten(element.Token, newRun);
		NotifyPropertyChanged(propertyName);
		if (newRun.Start == pcs.Start)
		{
			return -1;
		}
		return newRun.Start;
	}

	protected string GetAddressText(int address, ref string field)
	{
		if (field == null)
		{
			field = "<" + address.ToAddress() + ">";
			if (address == -134217728)
			{
				field = "<null>";
			}
		}
		return field;
	}

	protected void SetAddressText(string value, ref string field, string fieldName, bool writeFormat)
	{
		field = value;
		value = field.Trim("<nul> ".ToCharArray());
		element.SetAddress(fieldName, value.TryParseHex(out var result) ? result : (-134217728), writeFormat);
	}

	public static IPixelViewModel BuildEventRender(short color, bool indentSides = false)
	{
		short[] pixels = new short[256];
		for (int x = 1; x < 15; x++)
		{
			int y;
			for (y = 1; y < 15; y++)
			{
				if (((x + y) & 1) == 0 && (!indentSides || !focalPoints.Any((Point p) => Math.Abs(p.X - x) + Math.Abs(p.Y - y) < 4)))
				{
					pixels[y * 16 + x] = color;
					y++;
				}
			}
		}
		return new ReadonlyPixelViewModel(new SpriteFormat(4, 2, 2, null), pixels, 0);
	}

	public static IPixelViewModel BuildInvisibleEventRender(IPixelViewModel colors)
	{
		short[] pixels = new short[colors.PixelData.Length];
		for (int x = 0; x < colors.PixelWidth; x++)
		{
			for (int y = 0; y < colors.PixelHeight; y++)
			{
				if (((x + y) & 1) != 0)
				{
					pixels[y * colors.PixelWidth + x] = colors.Transparent;
				}
				else
				{
					pixels[y * colors.PixelWidth + x] = colors.PixelData[y * colors.PixelWidth + x];
				}
			}
		}
		return new ReadonlyPixelViewModel(new SpriteFormat(4, colors.PixelWidth / 8, colors.PixelHeight / 8, null), pixels, colors.Transparent);
	}
}
