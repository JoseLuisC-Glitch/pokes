using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// Turns a song in the ROM back into a mid2agb-style .s file.
/// </summary>
public class SongDisassembler
{
	private readonly IDataModel model;

	public SongDisassembler(IDataModel model)
	{
		this.model = model;
	}

	/// <summary>
	/// Walk a track and return the addresses of its commands, its end (exclusive), and any GOTO/PATT targets.
	/// Tracks are read linearly until FINE; pattern targets outside the linear range are followed as extra blocks.
	/// </summary>
	public string Disassemble(SongHeader header, string name)
	{
		StringBuilder text = new StringBuilder();
		text.AppendLine("\t.include \"MPlayDef.s\"");
		text.AppendLine();
		string voicegroupName = VoicegroupNameAt(header.Voicegroup);
		StringBuilder stringBuilder = text;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(27, 3, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_grp, 0x");
		handler.AppendFormatted(header.Voicegroup + 134217728, "X8");
		handler.AppendLiteral("\t@ voicegroup");
		handler.AppendFormatted((voicegroupName == null) ? string.Empty : (" " + voicegroupName));
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 2, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_pri, ");
		handler.AppendFormatted(header.Priority);
		stringBuilder3.AppendLine(ref handler);
		text.AppendLine((header.Reverb >= 128) ? $"\t.equ\t{name}_rev, reverb_set+{header.Reverb - 128}" : $"\t.equ\t{name}_rev, {header.Reverb}");
		stringBuilder = text;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_mvl, 127");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_key, 0");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_tbs, 1");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_exg, 0");
		stringBuilder7.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
		handler.AppendLiteral("\t.equ\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_cmp, 1");
		stringBuilder8.AppendLine(ref handler);
		text.AppendLine();
		text.AppendLine("\t.section .rodata");
		stringBuilder = text;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder);
		handler.AppendLiteral("\t.global\t");
		handler.AppendFormatted(name);
		stringBuilder9.AppendLine(ref handler);
		text.AppendLine("\t.align\t2");
		text.AppendLine();
		Dictionary<int, string> labels = new Dictionary<int, string>();
		List<(int, int, int)> blocks = new List<(int, int, int)>();
		for (int i = 0; i < header.TrackCount; i++)
		{
			labels[header.Tracks[i]] = $"{name}_{i + 1}";
		}
		for (int j = 0; j < header.TrackCount; j++)
		{
			Queue<(int address, bool isPattern)> pending = new Queue<(int, bool)>();
			pending.Enqueue((header.Tracks[j], false));
			HashSet<int> visited = new HashSet<int>();
			int gotoCount = 0;
			int pattCount = 0;
			while (pending.Count > 0)
			{
				var (start, isPattern) = pending.Dequeue();
				if (!visited.Add(start) || blocks.Any(((int start, int end, int track) b) => b.start <= start && start < b.end))
				{
					continue;
				}
				int end = Walk(start, isPattern, (int address, int command) =>
				{
					if (command == 178 || command == 179 || command == 181)
					{
						int num = model.ReadPointer(address + ((command != 181) ? 1 : 2));
						if (num >= 0 && num < model.Count)
						{
							if (!labels.ContainsKey(num))
							{
								labels[num] = ((command == 179) ? $"{name}_{j + 1}_{++pattCount:D3}" : $"{name}_{j + 1}_B{++gotoCount}");
							}
							pending.Enqueue((num, command == 179));
						}
					}
				});
				blocks.Add((start, end, j));
			}
		}
		int i2;
		for (i2 = 0; i2 < header.TrackCount; i2++)
		{
			stringBuilder = text;
			StringBuilder stringBuilder10 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(54, 2, stringBuilder);
			handler.AppendLiteral("@**************** Track ");
			handler.AppendFormatted(i2 + 1);
			handler.AppendLiteral(" (Midi-Chn.");
			handler.AppendFormatted(i2 + 1);
			handler.AppendLiteral(") ****************@");
			stringBuilder10.AppendLine(ref handler);
			text.AppendLine();
			foreach (var (start2, end2, _) in blocks.Where(((int start, int end, int track) b) => b.track == i2).OrderBy(((int start, int end, int track) b) => b.start))
			{
				PrintBlock(text, start2, end2, labels, name);
				text.AppendLine();
			}
		}
		text.AppendLine("@******************************************************@");
		text.AppendLine("\t.align\t2");
		text.AppendLine();
		stringBuilder = text;
		StringBuilder stringBuilder11 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder);
		handler.AppendFormatted(name);
		handler.AppendLiteral(":");
		stringBuilder11.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder12 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder);
		handler.AppendLiteral("\t.byte\t");
		handler.AppendFormatted(header.TrackCount);
		handler.AppendLiteral("\t@ NumTrks");
		stringBuilder12.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder13 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder);
		handler.AppendLiteral("\t.byte\t");
		handler.AppendFormatted(header.BlockCount);
		handler.AppendLiteral("\t@ NumBlks");
		stringBuilder13.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder14 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder);
		handler.AppendLiteral("\t.byte\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_pri\t@ Priority");
		stringBuilder14.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder15 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
		handler.AppendLiteral("\t.byte\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_rev\t@ Reverb.");
		stringBuilder15.AppendLine(ref handler);
		text.AppendLine();
		stringBuilder = text;
		StringBuilder stringBuilder16 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder);
		handler.AppendLiteral("\t.word\t");
		handler.AppendFormatted(name);
		handler.AppendLiteral("_grp");
		stringBuilder16.AppendLine(ref handler);
		text.AppendLine();
		for (int i3 = 0; i3 < header.TrackCount; i3++)
		{
			stringBuilder = text;
			StringBuilder stringBuilder17 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder);
			handler.AppendLiteral("\t.word\t");
			handler.AppendFormatted(name);
			handler.AppendLiteral("_");
			handler.AppendFormatted(i3 + 1);
			stringBuilder17.AppendLine(ref handler);
		}
		text.AppendLine();
		text.AppendLine("\t.end");
		return text.ToString();
	}

	/// <summary>The name of the voicegroup that starts at an address (the part of its anchor name after 'voicegroups.'), or null.</summary>
	private string VoicegroupNameAt(int address)
	{
		if (address < 0 || address >= model.Count)
		{
			return null;
		}
		if (!VoicegroupCatalog.IsVoicegroupAnchor(model.GetAnchorFromAddress(-1, address), out string shortName) || !Enumerable.All(shortName, (char c) => c < '\u0080' && (char.IsLetterOrDigit(c) || c == '_' || c == '.')))
		{
			return null;
		}
		return shortName;
	}

	/// <summary>
	/// The voices (the numbers a voicegroup is indexed by) that the song's tracks select with VOICE commands, including the ones in patterns and in jumped-to blocks.
	/// A track is followed the way the sound engine plays it: to its FINE, a GOTO ends the walk of that block (the command after it can't be reached from it), and PATT / GOTO / REPT targets are walked as well.
	/// A PEND only ends a walk that was started by a PATT: a PEND outside of a pattern does nothing in the engine (mid2agb writes the first copy of a repeated phrase in the middle of the track and
	/// closes it with a PEND, then the track plays on), so the walk of a track goes on after it. Walks that started in a pattern and walks of the track itself keep their own list of visited addresses,
	/// because the same bytes are met both ways.
	/// </summary>
	public SortedSet<int> FindVoices(SongHeader header)
	{
		SortedSet<int> voices = new SortedSet<int>();
		if (header == null)
		{
			return voices;
		}
		HashSet<int> visitedInTrack = new HashSet<int>();
		HashSet<int> visitedInPattern = new HashSet<int>();
		Queue<(int, bool)> pending = new Queue<(int, bool)>();
		foreach (int track in header.Tracks)
		{
			pending.Enqueue((track, false));
		}
		while (pending.Count > 0)
		{
			(int, bool) tuple = pending.Dequeue();
			int address = tuple.Item1;
			bool pattern = tuple.Item2;
			HashSet<int> visited = (pattern ? visitedInPattern : visitedInTrack);
			int runningStatus = 0;
			int guard = 262144;
			while (address >= 0 && address < model.Count && guard-- > 0 && visited.Add(address))
			{
				byte b = model[address];
				int length = CommandLength(address, ref runningStatus, out var effective);
				int argStart = ((b < 128) ? address : (address + 1));
				int argCount = address + length - argStart;
				if (effective == 189 && argCount > 0 && model[argStart] < 128)
				{
					voices.Add(model[argStart]);
				}
				if (effective == 178 || effective == 179 || effective == 181)
				{
					int target = model.ReadPointer(argStart + ((effective == 181) ? 1 : 0));
					if (target >= 0 && target < model.Count)
					{
						pending.Enqueue((target, effective == 179));
					}
				}
				address += length;
				if (effective == 177 || effective == 178 || ((effective == 180) & pattern))
				{
					break;
				}
			}
		}
		return voices;
	}

	/// <summary>
	/// Returns the address just after the FINE command (or after the last readable byte).
	/// </summary>
	private int Walk(int start, bool stopAtPatternEnd, Action<int, int> onCommand)
	{
		int address = start;
		int runningStatus = 0;
		int guard = 262144;
		while (address < model.Count && guard-- > 0)
		{
			int command = model[address];
			int length = CommandLength(address, ref runningStatus, out var _);
			if (command >= 128)
			{
				onCommand(address, command);
			}
			address += length;
			if (command == 177 || (stopAtPatternEnd && command == 180))
			{
				break;
			}
		}
		return address;
	}

	/// <summary>
	/// Length in bytes of the command at the given address, including arguments.
	/// </summary>
	private int CommandLength(int address, ref int runningStatus, out int effectiveCommand)
	{
		int command = model[address];
		int length = 1;
		int argStart = address + 1;
		if (command < 128)
		{
			effectiveCommand = runningStatus;
			length = 0;
			argStart = address;
		}
		else
		{
			effectiveCommand = command;
			if (command >= 189)
			{
				runningStatus = command;
			}
		}
		if (effectiveCommand >= 207)
		{
			length += ArgCountWhileSmall(3);
		}
		else if (effectiveCommand == 206)
		{
			length += ArgCountWhileSmall(1);
		}
		else if (effectiveCommand == 178 || effectiveCommand == 179)
		{
			length += 4;
		}
		else if (effectiveCommand == 181)
		{
			length += 5;
		}
		else if (effectiveCommand == 185)
		{
			length += 3;
		}
		else if (effectiveCommand == 205)
		{
			length += 2;
		}
		else if (effectiveCommand != 177 && effectiveCommand != 180 && effectiveCommand >= 177 && ((effectiveCommand >= 186 && effectiveCommand <= 200) || (effectiveCommand >= 182 && effectiveCommand <= 184)))
		{
			length++;
		}
		if (command < 128 && length == 0)
		{
			length = 1;
		}
		return length;
		int ArgCountWhileSmall(int max)
		{
			int count;
			for (count = 0; count < max && argStart + count < model.Count && model[argStart + count] < 128; count++)
			{
			}
			return count;
		}
	}

	private void PrintBlock(StringBuilder text, int start, int end, IReadOnlyDictionary<int, string> labels, string name)
	{
		int address = start;
		int runningStatus = 0;
		while (address < end)
		{
			if (labels.TryGetValue(address, out string label))
			{
				StringBuilder stringBuilder = text;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder);
				handler.AppendFormatted(label);
				handler.AppendLiteral(":");
				stringBuilder2.AppendLine(ref handler);
			}
			int command = model[address];
			int length = CommandLength(address, ref runningStatus, out var effective);
			List<string> args = new List<string>();
			int argStart = ((command < 128) ? address : (address + 1));
			int argCount = address + length - argStart;
			string commandName = null;
			if (command >= 128)
			{
				commandName = CommandName(command);
			}
			if (effective >= 207)
			{
				if (argCount > 0)
				{
					args.Add(MPlayDef.NoteName(model[argStart]));
				}
				if (argCount > 1)
				{
					args.Add($"v{model[argStart + 1]:D3}");
				}
				if (argCount > 2)
				{
					args.Add((model[argStart + 2] >= 1 && model[argStart + 2] <= 3) ? $"gtp{model[argStart + 2]}" : model[argStart + 2].ToString());
				}
			}
			else
			{
				switch (effective)
				{
				case 206:
					if (argCount > 0)
					{
						args.Add(MPlayDef.NoteName(model[argStart]));
					}
					break;
				case 178:
				case 179:
				{
					int target2 = model.ReadPointer(argStart);
					StringBuilder stringBuilder = text;
					StringBuilder stringBuilder5 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder);
					handler.AppendLiteral("\t.byte\t");
					handler.AppendFormatted(commandName);
					stringBuilder5.AppendLine(ref handler);
					stringBuilder = text;
					StringBuilder stringBuilder6 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder);
					handler.AppendLiteral("\t .word\t");
					handler.AppendFormatted(labels.TryGetValue(target2, out string targetLabel2) ? targetLabel2 : $"0x{target2 + 134217728:X8}");
					stringBuilder6.AppendLine(ref handler);
					address += length;
					continue;
				}
				case 181:
				{
					int target = model.ReadPointer(argStart + 1);
					StringBuilder stringBuilder = text;
					StringBuilder stringBuilder3 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(10, 2, stringBuilder);
					handler.AppendLiteral("\t.byte\t");
					handler.AppendFormatted(commandName);
					handler.AppendLiteral(" , ");
					handler.AppendFormatted(model[argStart]);
					stringBuilder3.AppendLine(ref handler);
					stringBuilder = text;
					StringBuilder stringBuilder4 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder);
					handler.AppendLiteral("\t .word\t");
					handler.AppendFormatted(labels.TryGetValue(target, out string targetLabel) ? targetLabel : $"0x{target + 134217728:X8}");
					stringBuilder4.AppendLine(ref handler);
					address += length;
					continue;
				}
				case 185:
				{
					for (int j = 0; j < argCount; j++)
					{
						args.Add(model[argStart + j].ToString());
					}
					break;
				}
				case 205:
					if (argCount > 0)
					{
						List<string> list2 = args;
						string item;
						if (model[argStart] == 8)
						{
							item = "xIECV";
						}
						else
						{
							item = ((model[argStart] == 9) ? "xIECL" : model[argStart].ToString());
						}
						list2.Add(item);
					}
					if (argCount > 1)
					{
						args.Add(model[argStart + 1].ToString());
					}
					break;
				case 191:
				case 192:
				case 200:
					if (argCount > 0)
					{
						int v = model[argStart] - 64;
						args.Add((v >= 0) ? $"c_v+{v}" : $"c_v{v}");
					}
					break;
				case 190:
					if (argCount > 0)
					{
						args.Add($"{model[argStart]}*{name}_mvl/mxv");
					}
					break;
				case 187:
					if (argCount > 0)
					{
						args.Add($"{model[argStart] * 2}*{name}_tbs/2");
					}
					break;
				case 188:
					if (argCount > 0)
					{
						args.Add($"{name}_key+{(sbyte)model[argStart]}");
					}
					break;
				case 197:
					if (argCount > 0)
					{
						List<string> list = args;
						list.Add(model[argStart] switch
						{
							0 => "mod_vib", 
							1 => "mod_tre", 
							2 => "mod_pan", 
							_ => model[argStart].ToString(), 
						});
					}
					break;
				default:
				{
					for (int i = 0; i < argCount; i++)
					{
						args.Add(model[argStart + i].ToString());
					}
					break;
				}
				}
			}
			List<string> parts = new List<string>();
			if (commandName != null)
			{
				parts.Add(commandName);
			}
			parts.AddRange(args);
			string indent;
			if (command >= 128 && command < 177)
			{
				indent = "\t.byte\t";
			}
			else
			{
				indent = ((command >= 128) ? "\t.byte\t\t" : "\t.byte\t\t        ");
			}
			text.AppendLine(indent + string.Join(" , ", parts));
			address += length;
		}
	}

	private static string CommandName(int command)
	{
		if (command < 177)
		{
			return MPlayDef.WaitName(command - 128) ?? $"0x{command:X2}";
		}
		if (command >= 207)
		{
			return MPlayDef.NoteLengthName(command - 207) ?? $"0x{command:X2}";
		}
		foreach (KeyValuePair<string, int> pair in MPlayDef.Symbols)
		{
			if (pair.Value == command && pair.Key != "PAM" && Enumerable.All(pair.Key, (char c) => char.IsUpper(c) || char.IsDigit(c)))
			{
				return pair.Key;
			}
		}
		return $"0x{command:X2}";
	}
}
