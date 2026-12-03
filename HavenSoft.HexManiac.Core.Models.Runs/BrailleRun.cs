using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class BrailleRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	public static readonly IReadOnlyDictionary<byte, char> Encoding = new Dictionary<byte, char>
	{
		{ 1, 'A' },
		{ 5, 'B' },
		{ 3, 'C' },
		{ 11, 'D' },
		{ 9, 'E' },
		{ 7, 'F' },
		{ 15, 'G' },
		{ 13, 'H' },
		{ 6, 'I' },
		{ 14, 'J' },
		{ 17, 'K' },
		{ 21, 'L' },
		{ 19, 'M' },
		{ 27, 'N' },
		{ 25, 'O' },
		{ 23, 'P' },
		{ 31, 'Q' },
		{ 29, 'R' },
		{ 22, 'S' },
		{ 30, 'T' },
		{ 49, 'U' },
		{ 53, 'V' },
		{ 46, 'W' },
		{ 51, 'X' },
		{ 59, 'Y' },
		{ 57, 'Z' },
		{ 0, ' ' },
		{ 4, ',' },
		{ 44, '.' },
		{
			byte.MaxValue,
			'$'
		}
	};

	public static readonly string SharedFormatString = "`brl`";

	private readonly IDataModel model;

	public override int Length { get; }

	public override string FormatString => SharedFormatString;

	public IReadOnlyList<IPixelViewModel> Visualizations => null;

	public ITextPreProcessor PreFormatter { get; }

	public BrailleRun(IDataModel model, int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.model = model;
		int length;
		while (model.Count > start + Length && Length < 100 && model[start + Length] != byte.MaxValue)
		{
			length = Length;
			Length = length + 1;
		}
		length = Length;
		Length = length + 1;
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		for (int i = 0; i < length - 1; i++)
		{
			if (model[start] != byte.MaxValue && Encoding.TryGetValue(model[start + i], out var c))
			{
				builder.Append(c);
			}
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, byte.MaxValue);
		}
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		int start = Start;
		int position = index - Start;
		char value;
		if (data[index] == byte.MaxValue)
		{
			value = '"';
		}
		else
		{
			value = (Encoding.TryGetValue(data[index], out var value2) ? value2 : ' ');
		}
		return new Braille(start, position, value);
	}

	public bool DependsOn(string anchorName)
	{
		return false;
	}

	public static byte DeserializeCharacter(char content)
	{
		return Encoding.Keys.FirstOrDefault((byte key) => Encoding[key] == content);
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		List<int> changes = new List<int>();
		content = content.ToUpper();
		List<byte> bytes = new List<byte>();
		string text = content;
		foreach (char c in text)
		{
			bytes.Add(DeserializeCharacter(c));
		}
		bytes.Add(byte.MaxValue);
		BrailleRun run = model.RelocateForExpansion(token, this, bytes.Count);
		if (run.Start != Start)
		{
			changes.AddRange(from num in (Length - 1).Range()
				select Start + num);
			token.ChangeData(model, run.Start, bytes);
			changes.AddRange(from num in (Length - 1).Range()
				select run.Start + num);
		}
		else
		{
			for (int i2 = 0; i2 < bytes.Count; i2++)
			{
				if (bytes[i2] != model[Start + i2])
				{
					changes.Add(Start + i2);
					token.ChangeData(model, Start + i2, bytes[i2]);
				}
			}
			for (int i3 = bytes.Count; i3 < Length - 1; i3++)
			{
				changes.Add(Start + i3);
				token.ChangeData(model, Start + i3, byte.MaxValue);
			}
		}
		changedOffsets = changes;
		changedRuns = new List<int>();
		return new BrailleRun(model, run.Start, PointerSources);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		return null;
	}

	public string SerializeRun()
	{
		StringBuilder builder = new StringBuilder();
		AppendTo(model, builder, Start, Length - 1, 0);
		return builder.ToString();
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new BrailleRun(model, Start, newPointerSources);
	}
}
