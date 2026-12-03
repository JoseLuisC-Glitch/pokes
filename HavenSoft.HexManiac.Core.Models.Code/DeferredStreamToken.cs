using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HavenSoft.HexManiac.Core.ViewModels;
using Microsoft.Scripting.Utils;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class DeferredStreamToken
{
	public const int AutoSentinel = -43690;

	private readonly int pointerOffset;

	private readonly string format;

	private byte[] content;

	private int alignment;

	public int ContentLength => content.Length;

	public DeferredStreamToken(int pointerOffset, string format, byte[] defaultContent, int alignment)
	{
		this.pointerOffset = pointerOffset;
		this.format = format;
		content = defaultContent;
		this.alignment = alignment;
	}

	public void UpdateContent(IDataModel model, ExpectedPointerType type, string text)
	{
		switch (type)
		{
		case ExpectedPointerType.Text:
		{
			content = model.TextConverter.Convert(text, out var _).ToArray();
			break;
		}
		case ExpectedPointerType.Mart:
		{
			List<byte> data4 = new List<byte>();
			string[] array = text.SplitLines();
			foreach (string line3 in array)
			{
				if (!string.IsNullOrWhiteSpace(line3) && ArrayRunEnumSegment.TryParse("data.items.stats", model, line3, out var value4))
				{
					data4.AddShort(value4);
				}
			}
			data4.AddShort(0);
			content = data4.ToArray();
			break;
		}
		case ExpectedPointerType.Decor:
		{
			List<byte> data2 = new List<byte>();
			string[] array = text.SplitLines();
			foreach (string line in array)
			{
				if (!string.IsNullOrWhiteSpace(line) && ArrayRunEnumSegment.TryParse("data.decorations.stats", model, line, out var value2))
				{
					data2.AddShort(value2);
				}
			}
			data2.AddShort(0);
			content = data2.ToArray();
			break;
		}
		case ExpectedPointerType.Movement:
		{
			List<byte> data3 = new List<byte>();
			string[] array = text.SplitLines();
			foreach (string line2 in array)
			{
				if (!string.IsNullOrWhiteSpace(line2) && ArrayRunEnumSegment.TryParse("movementtypes", model, line2, out var value3))
				{
					data3.Add((byte)value3);
				}
			}
			data3.Add(254);
			content = data3.ToArray();
			break;
		}
		case ExpectedPointerType.SpriteTemplate:
		{
			string[] format = "tileTag: paletteTag: oam<> anims<> images<> affineAnims<> callback<>".Split(' ');
			byte[] data = new byte[24];
			string[] array = text.SplitLines();
			foreach (string obj in array)
			{
				string[] parts = obj.Split(':');
				if (parts.Length == 1)
				{
					continue;
				}
				string name = parts[0].Trim();
				int index = format.FindIndex((string entry) => entry.TrimEnd(':', '<', '>') == name);
				if (index != -1)
				{
					int offset = index switch
					{
						0 => 0, 
						1 => 2, 
						_ => (index - 1) * 4, 
					};
					var (value, length) = ReadSpriteTemplateField(format[index], parts[1]);
					if (length == 4 && value != 0)
					{
						value |= 0x8000000;
					}
					for (int i2 = 0; i2 < length; i2++)
					{
						data[offset + i2] = (byte)value;
						value >>= 8;
					}
				}
			}
			content = data;
			break;
		}
		default:
			throw new NotImplementedException();
		}
	}

	private (int, int) ReadSpriteTemplateField(string format, string content)
	{
		content = content.Trim();
		if (format.EndsWith(":") && content.TryParseInt(out var result))
		{
			return (result, 2);
		}
		if (format.EndsWith("<>") && content.Trim('<', '>').TryParseHex(out result))
		{
			return (result, 4);
		}
		return (0, 0);
	}

	public void WriteData(IDataModel model, ModelDelta token, int scriptStart, int contentOffset)
	{
		model.ClearFormat(token, scriptStart + pointerOffset, 4);
		model.WritePointer(token, scriptStart + pointerOffset, scriptStart + contentOffset);
		model.ObserveRunWritten(token, new PointerRun(scriptStart + pointerOffset));
		token.ChangeData(model, scriptStart + contentOffset, content);
		new FormatRunFactory(showFullIVByteRange: false).GetStrategy(format).TryAddFormatAtDestination(model, token, scriptStart + pointerOffset, scriptStart + contentOffset, null, null, 0);
	}

	public void WriteData(IList<byte> data, int scriptStart)
	{
		while ((scriptStart + data.Count) % alignment != 0)
		{
			data.Add(0);
		}
		int address = scriptStart + data.Count - -134217728;
		data[pointerOffset] = (byte)address;
		data[pointerOffset + 1] = (byte)(address >> 8);
		data[pointerOffset + 2] = (byte)(address >> 16);
		data[pointerOffset + 3] = (byte)(address >> 24);
		data.AddRange(content);
	}
}
