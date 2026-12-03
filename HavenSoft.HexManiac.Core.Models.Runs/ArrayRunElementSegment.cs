using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunElementSegment
{
	private bool recursionStopper;

	protected ITextConverter TextConverter { get; }

	public string Name { get; }

	public ElementContentType Type { get; }

	public int Length { get; }

	public virtual string SerializeFormat
	{
		get
		{
			if (Type == ElementContentType.PCS)
			{
				return $"{Name}\"\"{Length}";
			}
			if (Type == ElementContentType.Pointer)
			{
				return Name + "<>";
			}
			if (Type == ElementContentType.Integer && Length == 1)
			{
				return Name + ".";
			}
			if (Type == ElementContentType.Integer && Length == 2)
			{
				return Name + ":";
			}
			if (Type == ElementContentType.Integer && Length == 3)
			{
				return Name + ":.";
			}
			if (Type == ElementContentType.Integer && Length == 4)
			{
				return Name + "::";
			}
			throw new NotImplementedException();
		}
	}

	public ArrayRunElementSegment(string name, ElementContentType type, int length, ITextConverter converter = null)
	{
		Name = name;
		Type = type;
		Length = length;
		TextConverter = converter;
	}

	public virtual string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		switch (Type)
		{
		case ElementContentType.PCS:
			return rawData.TextConverter.Convert(rawData, offset, Length);
		case ElementContentType.Integer:
			return ToInteger(rawData, offset, Length).ToString();
		case ElementContentType.Pointer:
		{
			int address = rawData.ReadPointer(offset);
			string anchor = rawData.GetAnchorFromAddress(-1, address);
			if (string.IsNullOrEmpty(anchor))
			{
				anchor = address.ToString("X6");
			}
			IAppendToBuilderRun run = rawData.GetNextRun(address) as IAppendToBuilderRun;
			if (depth < 1 || recursionStopper || run == null)
			{
				return $"{'<'}{anchor}{'>'}";
			}
			StringBuilder builder = new StringBuilder("@{ ");
			recursionStopper = true;
			if (run is ArrayRun { SupportsInnerPointers: not false } arrayRun && arrayRun.ElementContent.Count == 1 && arrayRun.ElementContent[0].Type == ElementContentType.PCS)
			{
				run.AppendTo(rawData, builder, address, arrayRun.ElementLength, 0);
			}
			else
			{
				run.AppendTo(rawData, builder, run.Start, run.Length, depth - 1);
			}
			recursionStopper = false;
			if (run is TableStreamRun { AllowsZeroElements: not false } && builder.Length >= 2 && builder.ToString(builder.Length - 2, 2) != "[]")
			{
				builder.Append(" []");
			}
			builder.Append(" @} ");
			return builder.ToString();
		}
		default:
			throw new NotImplementedException();
		}
	}

	/// <summary>
	/// Writes data to the model.
	/// If data gets parsed into further tokens,
	///   the remaining work is returned in data.
	/// If data gets parsed and submitted fully,
	///   data is returned as an empty string.
	/// </summary>
	/// <returns>
	/// true if the data was changed.
	/// </returns>
	public virtual bool Write(IReadOnlyList<ArrayRunElementSegment> parentSegments, IDataModel model, ModelDelta token, int start, ref string data)
	{
		if (data.StartsWith("(") && data.EndsWith(")"))
		{
			data = data.Substring(1, data.Length - 2);
		}
		string remainder = string.Empty;
		if (Type != ElementContentType.PCS)
		{
			List<string> tokens = TableStreamRun.Tokenize(data);
			remainder = ", ".Join(tokens.Skip(1));
			data = ((tokens.Count > 0) ? tokens[0] : string.Empty);
		}
		switch (Type)
		{
		case ElementContentType.PCS:
		{
			List<byte> bytes = TextConverter.Convert(data, out var _);
			while (bytes.Count > Length)
			{
				bytes.RemoveAt(bytes.Count - 1);
			}
			if (!bytes.Contains(byte.MaxValue))
			{
				bytes[bytes.Count - 1] = byte.MaxValue;
			}
			while (bytes.Count < Length)
			{
				bytes.Add(0);
			}
			data = remainder;
			return token.ChangeData(model, start, bytes);
		}
		case ElementContentType.Integer:
		{
			int intValue;
			if (data.StartsWith("0x"))
			{
				if (!int.TryParse(data.Substring(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out intValue))
				{
					intValue = 0;
				}
			}
			else if (!int.TryParse(data, out intValue))
			{
				intValue = 0;
			}
			data = remainder;
			return model.WriteMultiByteValue(start, Length, token, intValue);
		}
		case ElementContentType.Pointer:
		{
			data = data.Trim();
			if (data.StartsWith("<"))
			{
				data = data.Substring(1);
			}
			if (data.EndsWith(">"))
			{
				data = data.Substring(0, data.Length - 1);
			}
			if (!int.TryParse(data, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
			{
				address = model.GetAddressFromAnchor(token, -1, data);
			}
			data = remainder;
			if (!(this is ArrayRunPointerSegment pointerSegment) || pointerSegment.DestinationDataMatchesPointerFormat(model, token, start, address, null, -1))
			{
				int num = model.ReadPointer(start);
				if (num != address)
				{
					model.UpdateArrayPointer(token, this, parentSegments, 0, start, address);
				}
				return num != address;
			}
			int oldDestination = model.ReadPointer(start);
			IFormattedRun oldRun = model.GetNextRun(oldDestination);
			if (oldRun.Start == oldDestination)
			{
				oldRun = oldRun.RemoveSource(start);
				if (oldRun.PointerSources.Count == 0 && model.GetAnchorFromAddress(-1, oldRun.Start) == string.Empty)
				{
					model.ClearFormat(token, oldDestination, 1);
				}
			}
			bool result = model.WritePointer(token, start, address);
			if (model.GetNextRun(address).Start >= address)
			{
				model.ObserveRunWritten(token, new NoInfoRun(address, new SortedSpan<int>(start)));
			}
			return result;
		}
		default:
			throw new NotImplementedException();
		}
	}

	public static int ToInteger(IReadOnlyList<byte> data, int offset, int length)
	{
		int result = 0;
		int shift = 0;
		for (int i = 0; i < length; i++)
		{
			result += data[offset + i] << shift;
			shift += 8;
		}
		return result;
	}
}
