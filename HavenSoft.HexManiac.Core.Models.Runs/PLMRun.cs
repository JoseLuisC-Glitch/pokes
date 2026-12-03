using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// PLMRuns have a hard-coded dependency on a table named 'movenames', which it uses to... get the names of the moves.
/// </summary>
public class PLMRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	public const int MaxLearningLevel = 100;

	public static readonly string SharedFormatString = "`plm`";

	private readonly IDataModel model;

	public override int Length { get; }

	public override string FormatString => SharedFormatString;

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	public PLMRun(IDataModel dataModel, int start, SortedSpan<int> pointerSources = null)
		: base(start, pointerSources)
	{
		model = dataModel;
		IReadOnlyList<string> moveNames = dataModel.GetOptions("data.pokemon.moves.names");
		Length = 1;
		for (int i = Start; i < model.Count; i += 2)
		{
			int value = model.ReadMultiByteValue(i, 2);
			if (value == 65535)
			{
				Length = i - Start + 2;
				break;
			}
			var (level, move) = SplitToken(value);
			if (level > 101 || level < 1 || move > moveNames.Count)
			{
				break;
			}
		}
	}

	public static (int level, int move) SplitToken(int value)
	{
		int item = (value & 0xFE00) >> 9;
		int move = value & 0x1FF;
		return (level: item, move: move);
	}

	public static int CombineToken(int level, int move)
	{
		return (level << 9) | move;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		IReadOnlyList<string> moveNames = model.GetOptions("data.pokemon.moves.names");
		int position = index - Start;
		int groupStart = ((position % 2 == 1) ? (position - 1) : position);
		position -= groupStart;
		(int level, int move) tuple = SplitToken(data.ReadMultiByteValue(Start + groupStart, 2));
		int level = tuple.level;
		int move = tuple.move;
		string moveName = ((moveNames.Count > move) ? moveNames[move] : move.ToString());
		return new PlmItem(groupStart + Start, position, level, move, moveName);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new PLMRun(model, Start, newPointerSources);
	}

	public bool TryGetMoveNumber(string moveName, out int move)
	{
		moveName = moveName.Trim('"').ToLower();
		List<string> names = (from name in model.GetOptions("data.pokemon.moves.names")
			select name.Trim('"').ToLower()).ToList();
		move = names.IndexOf(moveName);
		if (move != -1)
		{
			return true;
		}
		move = names.IndexOfPartial(moveName);
		if (move == -1)
		{
			return int.TryParse(moveName, out move);
		}
		return true;
	}

	public IEnumerable<string> GetAutoCompleteOptions(string header)
	{
		return from name in model.GetOptions("data.pokemon.moves.names")
			select header + " " + name + (name.EndsWith("\"") ? "" : " ");
	}

	public string SerializeRun()
	{
		IReadOnlyList<string> moveNames = model.GetOptions("data.pokemon.moves.names");
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < Length - 2; i += 2)
		{
			int address = Start + i;
			(int level, int move) tuple = SplitToken(model.ReadMultiByteValue(address, 2));
			int level = tuple.level;
			int move = tuple.move;
			string moveName = ((moveNames.Count > move) ? moveNames[move] : move.ToString());
			StringBuilder stringBuilder = builder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1, 2, stringBuilder);
			handler.AppendFormatted(level);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(moveName);
			stringBuilder.Append(ref handler);
			if (i < Length - 4)
			{
				builder.AppendLine();
			}
		}
		return builder.ToString();
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		changedRuns = new List<int>();
		List<int> data = new List<int>();
		HashSet<int> changedAddresses = new HashSet<int>();
		IReadOnlyList<string> moveNames = model.GetOptions("data.pokemon.moves.names");
		moveNames = moveNames.Select((string name) => name.Trim('"').ToLower()).ToList();
		string[] array = content.ToLower().Split(new string[1] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
		for (int num = 0; num < array.Length; num++)
		{
			string[] parts = array[num].Split(new char[1] { ' ' }, 2);
			if (!int.TryParse(parts[0], out var level))
			{
				continue;
			}
			string moveName = ((parts.Length == 1) ? "0" : parts[1]);
			moveName = moveName.Trim().Trim('"');
			int index = moveNames.IndexOf(moveName);
			if (index != -1)
			{
				data.Add(CombineToken(level, index));
				continue;
			}
			for (int i = 0; i < moveNames.Count; i++)
			{
				if (moveNames[i].MatchesPartial(moveName))
				{
					data.Add(CombineToken(level, i));
					break;
				}
			}
		}
		PLMRun run = model.RelocateForExpansion(token, this, data.Count * 2 + 2);
		for (int i2 = 0; i2 < data.Count; i2++)
		{
			if (model.WriteMultiByteValue(run.Start + i2 * 2, 2, token, data[i2]))
			{
				changedAddresses.Add(run.Start + i2 * 2);
			}
		}
		model.WriteMultiByteValue(run.Start + data.Count * 2, 2, token, 65535);
		for (int i3 = data.Count * 2 + 2; i3 < Length; i3++)
		{
			token.ChangeData(model, run.Start + i3, byte.MaxValue);
		}
		changedOffsets = new List<int>(changedAddresses);
		return new PLMRun(model, run.Start);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		return new List<AutocompleteItem>();
	}

	public bool DependsOn(string anchorName)
	{
		return anchorName == "data.pokemon.moves.names";
	}

	public IEnumerable<(int, int)> Search(int index)
	{
		for (int i = 0; i < Length - 2; i += 2)
		{
			if (SplitToken(model.ReadMultiByteValue(Start + i, 2)).move == index)
			{
				yield return (Start + i, Start + i + 1);
			}
		}
	}

	public void AppendTo(IDataModel model, StringBuilder text, int start, int length, int depth)
	{
		IReadOnlyList<string> moveNames = model.GetOptions("data.pokemon.moves.names");
		for (int i = 0; i < length && i < Length; i += 2)
		{
			if (i > 0)
			{
				text.Append(" ");
			}
			if (i + start - Start == Length - 2)
			{
				text.Append("[]");
				continue;
			}
			(int level, int move) tuple = SplitToken(model.ReadMultiByteValue(start + i, 2));
			int level = tuple.level;
			int move = tuple.move;
			string moveName = ((moveNames.Count > move) ? moveNames[move] : move.ToString());
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, text);
			handler.AppendFormatted(level);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(moveName);
			handler.AppendLiteral(",");
			text.Append(ref handler);
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
	}
}
