using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Finds the sprites that scripts give to the graphics variables: 'setvar VAR_OBJ_GFX_ID_x sprite' (command 0x16, variable 0x4010 + x).
/// Which sprite a variable really holds is decided at runtime, so this is only a good guess for the editor: the first assignment that is found.
/// </summary>
public static class GraphicsVariableSprites
{
	/// <summary>The variable-to-sprite assignments of some scripts, in the order the scripts were walked.</summary>
	public record Assignments(IReadOnlyList<(int Variable, int Sprite)> All)
	{
		/// <summary>The sprites given to graphics variable number 'variable' (0 to 15), first one first.</summary>
		public IEnumerable<int> For(int variable)
		{
			return from a in All
				where a.Variable == variable
				select a.Sprite;
		}

		public IEnumerable<int> Any()
		{
			return All.Select(((int Variable, int Sprite) a) => a.Sprite);
		}
	}

	private class Snapshot
	{
		public Assignments Result;
	}

	public const int FirstVariable = 16400;

	private const int SetVarCommand = 22;

	private static readonly Assignments None = new Assignments(Array.Empty<(int, int)>());

	private static readonly ConditionalWeakTable<IDataModel, ScriptParser> parsers = new ConditionalWeakTable<IDataModel, ScriptParser>();

	private static readonly ConditionalWeakTable<IDataModel, Snapshot> everywhere = new ConditionalWeakTable<IDataModel, Snapshot>();

	public static void RegisterParser(IDataModel model, ScriptParser parser)
	{
		if (model == null || parser == null)
		{
			return;
		}
		lock (parsers)
		{
			parsers.Remove(model);
			parsers.Add(model, parser);
		}
	}

	private static ScriptParser GetParser(IDataModel model)
	{
		lock (parsers)
		{
			ScriptParser parser;
			return parsers.TryGetValue(model, out parser) ? parser : null;
		}
	}

	/// <summary>The assignments in the scripts that start at these addresses (and the scripts they call).</summary>
	public static Assignments Scan(IDataModel model, ScriptParser parser, IEnumerable<int> scripts)
	{
		if (parser == null)
		{
			return None;
		}
		List<(int, int)> list = new List<(int, int)>();
		try
		{
			foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, scripts, 22))
			{
				int variable = model.ReadMultiByteValue(spot.Address + 1, 2) - 16400;
				if (variable >= 0 && variable < 16)
				{
					int sprite = model.ReadMultiByteValue(spot.Address + 3, 2);
					if (sprite < 16384)
					{
						list.Add((variable, sprite));
					}
				}
			}
		}
		catch (Exception)
		{
		}
		if (list.Count != 0)
		{
			return new Assignments(list);
		}
		return None;
	}

	/// <summary>Every start address of a script of this map: the map scripts, and the scripts of its object, script and signpost events.</summary>
	public static IReadOnlyList<int> GetMapScripts(IDataModel model, ModelArrayElement map)
	{
		List<int> result = new List<int>();
		if (map == null)
		{
			return result;
		}
		if (map.HasField("mapscripts"))
		{
			int start = map.GetAddress("mapscripts");
			int count = 0;
			for (; start >= 0 && start < model.Count && model[start] != 0; start += 5)
			{
				if (count >= 20)
				{
					break;
				}
				byte type = model[start];
				int pointer = model.ReadPointer(start + 1);
				if (type == 2 || type == 4)
				{
					if (pointer >= 0 && pointer < model.Count)
					{
						int child = 0;
						while (child < 100 && pointer + 8 <= model.Count && !model.ReadMultiByteValue(pointer, 2).IsAny(0, 65535))
						{
							Add(model.ReadPointer(pointer + 4));
							child++;
							pointer += 8;
						}
					}
				}
				else
				{
					Add(pointer);
				}
				count++;
			}
		}
		ModelTable eventsTable = (map.HasField("events") ? map.GetSubTable("events") : null);
		ModelArrayElement events = ((eventsTable == null || eventsTable.Count == 0) ? null : eventsTable[0]);
		if (events != null)
		{
			(string, string)[] array = new (string, string)[3]
			{
				("objects", "script"),
				("scripts", "script"),
				("signposts", "arg")
			};
			for (int i = 0; i < array.Length; i++)
			{
				(string, string) tuple = array[i];
				string type2 = tuple.Item1;
				string field = tuple.Item2;
				ModelTable table = events.GetSubTable(type2);
				if (table == null)
				{
					continue;
				}
				foreach (ModelArrayElement element in table)
				{
					if (element.HasField(field))
					{
						Add(element.GetAddress(field));
					}
				}
			}
		}
		return result;
		void Add(int address)
		{
			if (address >= 0 && address < model.Count && !result.Contains(address))
			{
				result.Add(address);
			}
		}
	}

	/// <summary>The graphics variable assignments in the scripts of one map. Remembered until the ROM data changes.</summary>
	public static Assignments InMap(IDataModel model, ScriptParser parser, ModelArrayElement map)
	{
		if (model == null || map == null)
		{
			return None;
		}
		if (parser == null)
		{
			parser = GetParser(model);
		}
		if (parser == null)
		{
			return None;
		}
		return model.CurrentCacheScope.GetOrAdd("graphics-variable-sprites:map:" + map.Start, () => Scan(model, parser, GetMapScripts(model, map)));
	}

	/// <summary>
	/// The assignments in the scripts of every map of the game (the other scripts a map can use: shared scripts, other maps).
	/// Walking every script takes a moment, so it is done once per opened ROM, the first time an event needs it,
	/// and again after <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Map.GraphicsVariableSprites.Invalidate(HavenSoft.HexManiac.Core.Models.IDataModel)" /> (the editor calls it after it changes such an assignment itself).
	/// </summary>
	public static Assignments Everywhere(IDataModel model, ScriptParser parser = null, Func<IEnumerable<int>> scripts = null)
	{
		if (model == null)
		{
			return None;
		}
		Snapshot snapshot;
		lock (everywhere)
		{
			if (!everywhere.TryGetValue(model, out snapshot))
			{
				everywhere.Add(model, snapshot = new Snapshot());
			}
		}
		if (snapshot.Result != null)
		{
			return snapshot.Result;
		}
		if (parser == null)
		{
			parser = GetParser(model);
		}
		if (parser == null)
		{
			return None;
		}
		ScriptParser parser2 = parser;
		IEnumerable<int> scripts2 = scripts?.Invoke() ?? Flags.GetAllTopLevelScripts(model);
		return snapshot.Result = Scan(model, parser2, scripts2);
	}

	public static void Invalidate(IDataModel model)
	{
		if (model == null)
		{
			return;
		}
		lock (everywhere)
		{
			everywhere.Remove(model);
		}
	}
}
