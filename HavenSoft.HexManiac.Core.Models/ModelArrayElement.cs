using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Numerics;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models;

public class ModelArrayElement : DynamicObject
{
	private readonly IDataModel model;

	private readonly int arrayAddress;

	private readonly int arrayIndex;

	private readonly ITableRun table;

	private readonly Func<ModelDelta> tokenFactory;

	public int Start => table.Start + table.ElementLength * arrayIndex;

	public int ArrayIndex => arrayIndex;

	public int Length => table.ElementLength;

	public string Address => Start.ToAddress();

	public ITableRun Table => table;

	public IDataModel Model => model;

	public ModelDelta Token => tokenFactory();

	public object this[string fieldName]
	{
		get
		{
			ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == fieldName);
			if (seg == null)
			{
				return null;
			}
			int segmentOffset = table.ElementContent.Until((ArrayRunElementSegment s) => s == seg).Sum((ArrayRunElementSegment s) => s.Length);
			if (seg is ArrayRunEnumSegment)
			{
				return GetEnumValue(fieldName);
			}
			if (seg.Type == ElementContentType.Pointer)
			{
				int address = GetAddress(fieldName);
				if (model.GetNextRun(address) is ITableRun table1)
				{
					return new ModelTable(model, table1.Start, tokenFactory);
				}
				return address;
			}
			if (seg.Type == ElementContentType.PCS)
			{
				return GetStringValue(fieldName);
			}
			if (seg is ArrayRunTupleSegment tuple)
			{
				return new ModelTupleElement(model, table, arrayIndex, segmentOffset, tuple, tokenFactory);
			}
			if (seg is ArrayRunBitArraySegment bits)
			{
				return new ModelTupleElement(model, table, arrayIndex, segmentOffset, bits, tokenFactory);
			}
			return GetValue(fieldName);
		}
		set
		{
			ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == fieldName);
			if (seg is ArrayRunEnumSegment)
			{
				if (value is string str)
				{
					SetEnumValue(fieldName, str);
				}
				else if (value is BigInteger big)
				{
					SetValue(fieldName, (int)big);
				}
				else
				{
					SetValue(fieldName, (int)value);
				}
			}
			else if (seg.Type == ElementContentType.Pointer)
			{
				if (value is string str2)
				{
					SetStringValue(fieldName, str2);
				}
				else
				{
					SetAddress(fieldName, (int)value);
				}
			}
			else if (seg.Type == ElementContentType.PCS)
			{
				SetStringValue(fieldName, (string)value);
			}
			else
			{
				SetValue(fieldName, (int)value);
			}
		}
	}

	public ModelArrayElement(IDataModel model, int address, int index, Func<ModelDelta> tokenFactory, ITableRun table)
	{
		this.model = model;
		arrayAddress = address;
		arrayIndex = index;
		this.table = table ?? ((ITableRun)model.GetNextRun(arrayAddress));
		this.tokenFactory = tokenFactory;
	}

	public bool HasField(string name)
	{
		return table.ElementContent.Any((ArrayRunElementSegment field) => field.Name == name);
	}

	public string GetFieldName(int index)
	{
		return table.ElementContent[index].Name;
	}

	public string GetStringValue(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg.Type == ElementContentType.PCS)
		{
			return model.TextConverter.Convert(model, valueAddress, seg.Length).Trim('"');
		}
		if (seg.Type == ElementContentType.Pointer)
		{
			valueAddress = model.ReadPointer(valueAddress);
			if (valueAddress < 0 || valueAddress >= model.Count)
			{
				return string.Empty;
			}
			int length = PCSString.ReadString(model, valueAddress, allowCharacterRepeates: true);
			if (length < 1)
			{
				return string.Empty;
			}
			return model.TextConverter.Convert(model, valueAddress, length).Trim('"');
		}
		throw new NotImplementedException();
	}

	public string Serialize(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg.Type == ElementContentType.Pointer)
		{
			int destination = model.ReadPointer(valueAddress);
			if (destination == -134217728)
			{
				return "null";
			}
			IFormattedRun run = model.GetNextRun(destination);
			if (run is ArrayRun tRun)
			{
				run = new TableStreamRun(model, run.Start, run.PointerSources, run.FormatString, tRun.ElementContent, new FixedLengthStreamStrategy(tRun.ElementCount));
			}
			if (run is IStreamRun sRun)
			{
				return sRun.SerializeRun();
			}
			return destination.ToAddress();
		}
		if (seg.Type == ElementContentType.PCS)
		{
			return GetStringValue(fieldName);
		}
		if (seg is ArrayRunEnumSegment)
		{
			return GetEnumValue(fieldName);
		}
		return GetValue(fieldName).ToString();
	}

	public int[,] GetSprite(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		if (table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName) is ArrayRunPointerSegment pointerSeg)
		{
			int destination = model.ReadPointer(valueAddress);
			ISpriteRun spriteRun = model.GetNextRun(destination) as ISpriteRun;
			if (spriteRun == null)
			{
				IFormattedRun tempRun = new NoInfoRun(destination, new SortedSpan<int>(valueAddress));
				model.FormatRunFactory.GetStrategy(pointerSeg.InnerFormat).TryParseData(model, string.Empty, destination, ref tempRun);
				spriteRun = tempRun as ISpriteRun;
				if (spriteRun == null)
				{
					return null;
				}
			}
			return spriteRun.GetPixels(model, 0, arrayIndex);
		}
		throw new NotImplementedException();
	}

	public IReadOnlyList<short> GetPalette(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		if (table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName) is ArrayRunPointerSegment pointerSeg)
		{
			int destination = model.ReadPointer(valueAddress);
			IPaletteRun palRun = model.GetNextRun(destination) as IPaletteRun;
			if (palRun == null)
			{
				IFormattedRun tempRun = new NoInfoRun(destination, new SortedSpan<int>(valueAddress));
				model.FormatRunFactory.GetStrategy(pointerSeg.InnerFormat).TryParseData(model, string.Empty, destination, ref tempRun);
				palRun = tempRun as IPaletteRun;
				if (palRun == null)
				{
					return null;
				}
			}
			return palRun.GetPalette(model, 0);
		}
		throw new NotImplementedException();
	}

	public int GetValue(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg == null)
		{
			return -1;
		}
		if (seg.Type == ElementContentType.Integer && seg is ArrayRunSignedSegment signedSeg)
		{
			return signedSeg.ReadValue(model, valueAddress);
		}
		if (seg.Type == ElementContentType.Integer)
		{
			return model.ReadMultiByteValue(valueAddress, seg.Length);
		}
		return model.ReadMultiByteValue(valueAddress, seg.Length.LimitToRange(0, 3));
	}

	public int GetValue(int fieldIndex)
	{
		int elementOffset = table.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent[fieldIndex];
		if (seg.Type == ElementContentType.Integer)
		{
			return model.ReadMultiByteValue(valueAddress, seg.Length);
		}
		throw new NotImplementedException();
	}

	public bool TryGetValue(string fieldName, out int value)
	{
		value = -1;
		if (!HasField(fieldName))
		{
			return false;
		}
		value = GetValue(fieldName);
		return true;
	}

	public int GetAddress(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg == null)
		{
			return -134217728;
		}
		if (seg.Type == ElementContentType.Pointer)
		{
			return model.ReadPointer(valueAddress);
		}
		if (seg.Type == ElementContentType.Integer && seg.Length == 4)
		{
			return model.ReadPointer(valueAddress);
		}
		throw new NotImplementedException();
	}

	public string GetEnumValue(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		if (table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName) is ArrayRunEnumSegment enumSeg)
		{
			using (ModelCacheScope.CreateScope(model))
			{
				return enumSeg.ToText(model, valueAddress, 0).Trim('"');
			}
		}
		throw new NotImplementedException();
	}

	public ModelTupleElement GetTuple(string fieldName)
	{
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		int segmentOffset = table.ElementContent.Until((ArrayRunElementSegment s) => s == seg).Sum((ArrayRunElementSegment s) => s.Length);
		if (seg is ArrayRunBitArraySegment)
		{
			return new ModelTupleElement(model, table, arrayIndex, segmentOffset, (ArrayRunBitArraySegment)seg, tokenFactory);
		}
		return new ModelTupleElement(model, table, arrayIndex, segmentOffset, (ArrayRunTupleSegment)seg, tokenFactory);
	}

	public object __getindex__(string key)
	{
		return this[key];
	}

	public void __setindex__(string key, object value)
	{
		this[key] = value;
	}

	public void SetEnumValue(string fieldName, string valueText)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg is ArrayRunEnumSegment enumSeg)
		{
			if (enumSeg.TryParse(model, valueText, out var value))
			{
				model.WriteMultiByteValue(valueAddress, seg.Length, tokenFactory(), value);
				table.NotifyChildren(Model, tokenFactory(), arrayIndex, table.ElementContent.IndexOf(seg));
			}
			return;
		}
		throw new NotImplementedException();
	}

	public void SetAddress(string fieldName, int value, bool writeDestinationFormat = true)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg is ArrayRunRecordSegment rSeg)
		{
			seg = rSeg.CreateConcrete(Model, table, valueAddress);
		}
		if (seg.Type == ElementContentType.Pointer)
		{
			model.UpdateArrayPointer(Token, seg, table.ElementContent, arrayIndex, valueAddress, value, writeDestinationFormat);
		}
		else
		{
			model.WritePointer(Token, valueAddress, value);
		}
	}

	public void SetStringValue(string fieldName, string value)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		ModelDelta token = tokenFactory();
		bool containsBadCharacters;
		if (seg.Type == ElementContentType.PCS)
		{
			List<byte> bytes = model.TextConverter.Convert(value, out containsBadCharacters);
			while (bytes.Count > seg.Length)
			{
				bytes.RemoveAt(bytes.Count - 1);
			}
			bytes[bytes.Count - 1] = byte.MaxValue;
			while (bytes.Count < seg.Length)
			{
				bytes.Add(0);
			}
			token.ChangeData(model, valueAddress, bytes);
			return;
		}
		if (seg.Type == ElementContentType.Pointer)
		{
			valueAddress = model.ReadPointer(valueAddress);
			PCSString.ReadString(model, valueAddress, allowCharacterRepeates: true);
			List<byte> bytes2 = model.TextConverter.Convert(value, out containsBadCharacters);
			PCSRun pcsRun = (PCSRun)model.GetNextRun(valueAddress);
			pcsRun = model.RelocateForExpansion(token, pcsRun, bytes2.Count);
			pcsRun = (PCSRun)pcsRun.DeserializeRun(value, token, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
			model.ObserveRunWritten(token, pcsRun);
			return;
		}
		throw new NotImplementedException();
	}

	public void SetValue(string fieldName, int value)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent.Single((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg.Type == ElementContentType.Integer || seg.Type == ElementContentType.BitArray)
		{
			model.WriteMultiByteValue(valueAddress, seg.Length, tokenFactory(), value);
			table.NotifyChildren(Model, tokenFactory(), arrayIndex, table.ElementContent.IndexOf(seg));
			return;
		}
		throw new NotImplementedException();
	}

	public void SetValue(int fieldIndex, int value)
	{
		int elementOffset = table.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		ArrayRunElementSegment seg = table.ElementContent[fieldIndex];
		if (seg.Type == ElementContentType.Integer || seg.Type == ElementContentType.BitArray)
		{
			model.WriteMultiByteValue(valueAddress, seg.Length, tokenFactory(), value);
			return;
		}
		throw new NotImplementedException();
	}

	public bool TryGetSubTable(string fieldName, out ModelTable table)
	{
		table = GetSubTable(fieldName);
		return table != null;
	}

	public ModelTable GetSubTable(string fieldName)
	{
		int elementOffset = table.ElementContent.Until((ArrayRunElementSegment segment) => segment.Name == fieldName).Sum((ArrayRunElementSegment segment) => segment.Length);
		int valueAddress = table.Start + table.ElementLength * arrayIndex + elementOffset;
		if (valueAddress < 0 || valueAddress >= model.Count)
		{
			return null;
		}
		ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == fieldName);
		if (seg == null)
		{
			return null;
		}
		ArrayRunPointerSegment pointerSeg = seg as ArrayRunPointerSegment;
		if (pointerSeg != null)
		{
			int destination = model.ReadPointer(valueAddress);
			if (destination < 0 || destination >= model.Count)
			{
				return null;
			}
			ITableRun childTable = model.CurrentCacheScope.GetOrAddSubTable(destination, valueAddress, fieldName, pointerSeg.InnerFormat, () => ParseSubTable(fieldName, pointerSeg, destination, valueAddress));
			if (childTable == null)
			{
				return null;
			}
			return new ModelTable(model, destination, tokenFactory, childTable);
		}
		return null;
	}

	private ITableRun ParseSubTable(string fieldName, ArrayRunPointerSegment pointerSeg, int destination, int valueAddress)
	{
		if (ArrayRun.TryParse(model, fieldName, pointerSeg.InnerFormat, destination, SortedSpan.One(valueAddress), table.ElementContent, out ITableRun childTable).HasError)
		{
			childTable = model.GetNextRun(destination) as ITableRun;
		}
		if (childTable == null && ArrayRun.TryParse(model, fieldName, pointerSeg.InnerFormat, destination, SortedSpan.One(valueAddress), table.ElementContent, validate: false, out childTable).HasError)
		{
			return null;
		}
		return childTable;
	}

	/// <summary>
	/// Attempts to render a sprite from a pointer field.
	/// </summary>
	public ReadonlyPixelViewModel Render(string fieldName)
	{
		if (arrayIndex < 0 || arrayIndex >= table.ElementCount || !HasField(fieldName))
		{
			return null;
		}
		int address = GetAddress(fieldName);
		if (!(model.GetNextRun(address) is ISpriteRun spriteRun))
		{
			return null;
		}
		return ReadonlyPixelViewModel.Create(Model, spriteRun, Start, useTransparency: true);
	}

	public override bool TryGetMember(GetMemberBinder binder, out object? result)
	{
		result = null;
		ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == binder.Name);
		if (seg == null)
		{
			throw new ArgumentException("Couldn't find a member named " + binder.Name + ". Available members include: " + ", ".Join(table.ElementContent.Select((ArrayRunElementSegment s) => s.Name)));
		}
		result = this[seg.Name];
		return true;
	}

	public override bool TrySetMember(SetMemberBinder binder, object? value)
	{
		ArrayRunElementSegment seg = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == binder.Name);
		if (seg == null)
		{
			return base.TrySetMember(binder, value);
		}
		this[seg.Name] = value;
		return true;
	}

	public override string ToString()
	{
		StringBuilder result = new StringBuilder("{ ");
		bool first = true;
		foreach (ArrayRunElementSegment seg in table.ElementContent)
		{
			if (!first)
			{
				result.Append(", ");
			}
			first = false;
			result.Append(seg.Name + ": " + this[seg.Name]);
		}
		result.Append(" }");
		return result.ToString();
	}
}
