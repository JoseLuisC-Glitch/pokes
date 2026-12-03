using System.Collections.ObjectModel;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.Models.Map;

public class Format
{
	private readonly IDataModel model;

	private BlocksetCache cache;

	public static string RegionSection => "regionSectionID";

	public static string Events => "events";

	public static string Layout => "layout";

	public static string Warps => "warps";

	public static string Objects => "objects";

	public static string Connections => "connections";

	public static string Scripts => "scripts";

	public static string Signposts => "signposts";

	public static string ObjectCount => "objectCount";

	public static string WarpCount => "warpCount";

	public static string ScriptCount => "scriptCount";

	public static string SignpostCount => "signpostCount";

	public static string BorderBlock => "borderblock";

	public static string BlockMap => "blockmap";

	public static string PrimaryBlockset => "blockdata1";

	public static string SecondaryBlockset => "blockdata2";

	public static string Tileset => "tileset";

	public static string BlockAttributes => "attributes";

	public static string Blocks => "blockset";

	public static string TileAnimationRoutine => "animation";

	public static string Palette => "pal";

	public static string BorderWidth => "borderwidth";

	public static string BorderHeight => "borderheight";

	public static string IsSecondary => "isSecondary";

	public BlocksetCache BlocksetCache => cache;

	public string BlockDataFormat { get; private set; }

	public string LayoutFormat { get; private set; }

	public string ObjectsFormat { get; private set; }

	public string WarpsFormat { get; private set; }

	public string ScriptsFormat { get; private set; }

	public string SignpostsFormat { get; private set; }

	public string EventsFormat { get; private set; }

	public string ConnectionsFormat { get; private set; }

	public string HeaderFormat { get; }

	public string MapFormat { get; private set; }

	public int RecentBank { get; set; }

	public Format(IDataModel model)
	{
		this.model = model;
		cache = new BlocksetCache(new ObservableCollection<BlocksetOption>(), new ObservableCollection<BlocksetOption>());
		cache.CalculateBlocksetOptions(model);
		bool flag = !model.IsFRLG();
		BlockDataFormat = $"[isCompressed. isSecondary. padding: {Tileset}<> {Palette}<`ucp4:0123456789ABCDEF`> {Blocks}<> {TileAnimationRoutine}<> {BlockAttributes}<>]1";
		if (flag)
		{
			BlockDataFormat = $"[isCompressed. isSecondary. padding: {Tileset}<> {Palette}<`ucp4:0123456789ABCDEF`> {Blocks}<> {BlockAttributes}<> {TileAnimationRoutine}<>]1";
		}
		LayoutFormat = $"[width:: height:: {BorderBlock}<> {BlockMap}<`blm`> {PrimaryBlockset}<{BlockDataFormat}> {SecondaryBlockset}<{BlockDataFormat}> {BorderWidth}. {BorderHeight}. unused:]1";
		if (flag)
		{
			LayoutFormat = $"[width:: height:: {BorderBlock}<> {BlockMap}<`blm`> {PrimaryBlockset}<{BlockDataFormat}> {SecondaryBlockset}<{BlockDataFormat}>]1";
		}
		string regionSectionIDFormat = "data.maps.names+88";
		if (flag)
		{
			regionSectionIDFormat = "data.maps.names";
		}
		string field3 = ((!flag) ? "kind:" : "unused:1");
		ObjectsFormat = $"[id. graphics.{"graphics.overworld.sprites"} {field3} x:|z y:|z elevation.11 moveType. range:|t|x::|y:: trainerType: trainerRangeOrBerryID: script<`xse`> flag:|h padding:]/{ObjectCount}";
		WarpsFormat = "[x:|z y:|z elevation.11 warpID. map. bank.]/" + WarpCount;
		ScriptsFormat = "[x:|z y:|z elevation:11 trigger:|h index:: script<`xse`>]/" + ScriptCount;
		SignpostsFormat = "[x:|z y:|z elevation.11 kind. unused:1 arg::|h]/" + SignpostCount;
		EventsFormat = $"[{ObjectCount}. {WarpCount}. {ScriptCount}. {SignpostCount}. {Objects}<{ObjectsFormat}> {Warps}<{WarpsFormat}> {Scripts}<{ScriptsFormat}> {Signposts}<{SignpostsFormat}>]1";
		ConnectionsFormat = "[count:: connections<[direction:: offset:: mapGroup. mapNum. unused:]/count>]1";
		HeaderFormat = "music:songnames layoutID:data.maps.layouts+1 regionSectionID." + regionSectionIDFormat + " cave. weather. mapType. allowBiking. flags.|t|allowEscaping.|allowRunning.|showMapName::: floorNum. battleType.";
		MapFormat = $"[{Layout}<{LayoutFormat}> events<{EventsFormat}> mapscripts<[type. pointer<>]!00> {Connections}<{ConnectionsFormat}> {HeaderFormat}]";
		string mapFormat = ExtractPointerContent(model.GetTable("data.maps.banks")?.FormatString, "map<");
		if (mapFormat != null && mapFormat.EndsWith("]1") && !IsVanillaMapFormat(mapFormat))
		{
			MapFormat = mapFormat.Substring(0, mapFormat.Length - 1);
			string layoutFormat = ExtractPointerContent(mapFormat, Layout + "<");
			if (layoutFormat != null)
			{
				LayoutFormat = layoutFormat;
			}
			string eventsFormat = ExtractPointerContent(mapFormat, Events + "<");
			if (eventsFormat != null)
			{
				EventsFormat = eventsFormat;
				ObjectsFormat = ExtractPointerContent(eventsFormat, Objects + "<") ?? ObjectsFormat;
				WarpsFormat = ExtractPointerContent(eventsFormat, Warps + "<") ?? WarpsFormat;
				ScriptsFormat = ExtractPointerContent(eventsFormat, Scripts + "<") ?? ScriptsFormat;
				SignpostsFormat = ExtractPointerContent(eventsFormat, Signposts + "<") ?? SignpostsFormat;
			}
			string connectionsFormat = ExtractPointerContent(mapFormat, Connections + "<");
			if (connectionsFormat != null)
			{
				ConnectionsFormat = connectionsFormat;
			}
			string blockData = ExtractPointerContent(LayoutFormat, PrimaryBlockset + "<");
			if (blockData != null)
			{
				BlockDataFormat = blockData;
			}
		}
	}

	/// <summary>
	/// True if the map format uses the vanilla header fields (cave/allowBiking/floorNum), in which case the built-in formats are kept.
	/// </summary>
	private static bool IsVanillaMapFormat(string mapFormat)
	{
		return mapFormat.Contains(" cave. ");
	}

	public static string ExtractPointerContent(string format, string fieldPrefix)
	{
		if (format == null)
		{
			return null;
		}
		int index = format.IndexOf(fieldPrefix);
		while (index > 0 && !" [<".Contains(format[index - 1]))
		{
			index = format.IndexOf(fieldPrefix, index + 1);
		}
		if (index < 0 || index + fieldPrefix.Length >= format.Length)
		{
			return null;
		}
		int start = index + fieldPrefix.Length;
		if (format[start] != '[')
		{
			return null;
		}
		int depth = 0;
		for (int i = start; i < format.Length; i++)
		{
			if (format[i] == '[')
			{
				depth++;
			}
			if (format[i] == ']')
			{
				depth--;
			}
			if (depth == 0)
			{
				int end;
				for (end = i + 1; end < format.Length && format[end] != '>'; end++)
				{
				}
				return format.Substring(start, end - start);
			}
		}
		return null;
	}

	public void Refresh()
	{
		cache = new BlocksetCache(new ObservableCollection<BlocksetOption>(), new ObservableCollection<BlocksetOption>());
		cache.CalculateBlocksetOptions(model);
	}
}
