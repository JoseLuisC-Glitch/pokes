using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Format Specifier: `tpte`
/// A trainer's party in pokeemerald-expansion (struct TrainerMon, 36 bytes per Pokémon):
///    0 nickname(pointer)  4 evs(pointer)  8 ivs::  12 move1: move2: move3: move4:  20 species:  22 item:  24 ability:  26 level.  27 ball.
///    28 friendship.  29 nature:5 gender:2 shiny:1  30 teraType:5 gmax:1 dynamax:1 pad:1  31 dynamaxLevel:4 pad:4  32 tags::
/// The number of Pokémon comes from the 'pokemonCount' field of the trainer that points here.
/// The text form is the same as HexManiac's vanilla team editor (level, species, IVs, item, moves), plus an optional
/// '*' line per Pokémon for the expansion-only fields. Fields that aren't mentioned in the text keep their old values.
/// </summary>
public class ExpansionTrainerTeamRun : BaseRun, ITrainerTeamRun, IStreamRun, IFormattedRun, ISearchTreePayload, ITableRun, IAppendToBuilderRun, IUpdateFromParentRun
{
	internal record ExtraField(string Key, string Value, int Start, int Length);

	public static readonly string SharedFormatString = "`tpte`";

	public const int ElementSize = 36;

	public const int MaxTeamSize = 6;

	private const int Offset_Nickname = 0;

	private const int Offset_Evs = 4;

	private const int Offset_Ivs = 8;

	private const int Offset_Moves = 12;

	private const int Offset_Species = 20;

	private const int Offset_Item = 22;

	private const int Offset_Ability = 24;

	private const int Offset_Level = 26;

	private const int Offset_Ball = 27;

	private const int Offset_Friendship = 28;

	private const int Offset_NatureGenderShiny = 29;

	private const int Offset_TeraDynamax = 30;

	private const int Offset_DynamaxLevel = 31;

	private const int Offset_Tags = 32;

	private const int Ball_Default = 28;

	private const int Ball_Random = 29;

	private const int Gender_Default = 3;

	private const int DynamaxLevel_Default = 10;

	public const string SpeciesTable = "data.pokemon.stats";

	public const string MovesTable = "data.pokemon.moves.stats";

	public const string NatureList = "natures";

	public const string TypesTable = "data.pokemon.type.names";

	private readonly IDataModel model;

	private readonly int primarySource;

	private static readonly string[] statOrder = new string[6] { "hp", "atk", "def", "spe", "spa", "spd" };

	public override int Length => ElementLength * ElementCount;

	public override string FormatString => SharedFormatString;

	public int ElementCount { get; }

	public int ElementLength => 36;

	public IReadOnlyList<string> ElementNames { get; } = new List<string>();

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public bool CanAppend => ElementCount < 6;

	string IUpdateFromParentRun.RepointContentShortName => "Team";

	public IReadOnlyList<IPixelViewModel> Visualizations
	{
		get
		{
			List<IPixelViewModel> list = new List<IPixelViewModel>();
			ITableRun speciesTable = model.GetTable("data.pokemon.stats");
			if (speciesTable == null)
			{
				return list;
			}
			int picOffset = -1;
			int offset = 0;
			foreach (ArrayRunElementSegment segment in speciesTable.ElementContent)
			{
				if (segment.Name == "frontPic")
				{
					picOffset = offset;
					break;
				}
				offset += segment.Length;
			}
			if (picOffset == -1)
			{
				return list;
			}
			for (int i = 0; i < ElementCount; i++)
			{
				int index = model.ReadMultiByteValue(Start + ElementLength * i + 20, 2);
				if (index >= speciesTable.ElementCount)
				{
					index = 0;
				}
				int spriteAddress = model.ReadPointer(speciesTable.Start + speciesTable.ElementLength * index + picOffset);
				if (!(model.GetNextRun(spriteAddress) is ISpriteRun sprite) || sprite.Start != spriteAddress)
				{
					return new List<IPixelViewModel>();
				}
				ReadonlyPixelViewModel pixels = SpriteDecorator.BuildSprite(model, sprite, useTransparency: true);
				if (pixels == null)
				{
					return new List<IPixelViewModel>();
				}
				if (pixels.PixelHeight == pixels.PixelWidth * 2)
				{
					pixels = ReadonlyPixelViewModel.Crop(pixels, 0, 0, pixels.PixelWidth, pixels.PixelWidth);
				}
				list.Add(pixels);
			}
			return list;
		}
	}

	public ITextPreProcessor PreFormatter => new ExpansionTrainerTextFormatter(model);

	public ExpansionTrainerTeamRun(IDataModel model, int start, SortedSpan<int> sources)
		: base(start, sources)
	{
		this.model = model;
		primarySource = -1;
		ElementCount = 1;
		foreach (int source in sources ?? SortedSpan<int>.None)
		{
			if (model.GetNextRun(source) is ITableRun table && table.Start <= source)
			{
				primarySource = source;
				int count = ReadParentCount(model, table, source);
				if (count >= 0)
				{
					ElementCount = count;
				}
				break;
			}
		}
		ElementCount = ElementCount.LimitToRange(1, 6);
		ElementContent = CreateSegments(model);
	}

	private static IReadOnlyList<ArrayRunElementSegment> CreateSegments(IDataModel model)
	{
		return new List<ArrayRunElementSegment>
		{
			new ArrayRunElementSegment("nickname", ElementContentType.Pointer, 4),
			new ArrayRunElementSegment("evs", ElementContentType.Pointer, 4),
			new ArrayRunHexSegment("ivs", 4),
			new ArrayRunEnumSegment("move1", 2, "data.pokemon.moves.stats"),
			new ArrayRunEnumSegment("move2", 2, "data.pokemon.moves.stats"),
			new ArrayRunEnumSegment("move3", 2, "data.pokemon.moves.stats"),
			new ArrayRunEnumSegment("move4", 2, "data.pokemon.moves.stats"),
			new ArrayRunEnumSegment("species", 2, "data.pokemon.stats"),
			new ArrayRunEnumSegment("item", 2, "data.items.stats"),
			new ArrayRunEnumSegment("ability", 2, "data.abilities.names"),
			new ArrayRunElementSegment("level", ElementContentType.Integer, 1),
			new ArrayRunElementSegment("ball", ElementContentType.Integer, 1),
			new ArrayRunElementSegment("friendship", ElementContentType.Integer, 1),
			new ArrayRunElementSegment("natureGenderShiny", ElementContentType.Integer, 1),
			new ArrayRunElementSegment("teraDynamax", ElementContentType.Integer, 1),
			new ArrayRunElementSegment("dynamaxLevel", ElementContentType.Integer, 1),
			new ArrayRunHexSegment("tags", 4)
		};
	}

	/// <summary>
	/// Given a pointer within the trainer table, find the address of the trainer's party-size field.
	/// </summary>
	public static int FindParentCountAddress(IDataModel model, ITableRun table, int pointerSource)
	{
		ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(pointerSource);
		if (offsets.ElementIndex < 0)
		{
			return -1;
		}
		int elementStart = table.Start + table.ElementLength * offsets.ElementIndex;
		int fieldOffset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			switch (segment.Name.ToLower())
			{
			case "pokemoncount":
			case "partysize":
			case "pokemonCount":
				return elementStart + fieldOffset;
			}
			fieldOffset += segment.Length;
		}
		return -1;
	}

	private static int ReadParentCount(IDataModel model, ITableRun table, int pointerSource)
	{
		int address = FindParentCountAddress(model, table, pointerSource);
		if (address < 0)
		{
			return -1;
		}
		return model[address];
	}

	private void WriteParentCount(ModelDelta token, IReadOnlyList<int> sources, int count)
	{
		foreach (int source in sources)
		{
			if (model.GetNextRun(source) is ITableRun table && table.Start <= source)
			{
				int address = FindParentCountAddress(model, table, source);
				if (address >= 0 && model[address] != count)
				{
					token.ChangeData(model, address, (byte)count);
				}
			}
		}
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return this.CreateSegmentDataFormat(data, index);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new ExpansionTrainerTeamRun(model, Start, newPointerSources);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		return new ExpansionTrainerTeamRun(model, start, pointerSources);
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		int newCount = (ElementCount + length).LimitToRange(1, 6);
		length = newCount - ElementCount;
		ExpansionTrainerTeamRun workingRun = this;
		if (length > 0)
		{
			workingRun = model.RelocateForExpansion(token, workingRun, ElementLength * newCount);
		}
		for (int i = 0; i < length; i++)
		{
			int start = workingRun.Start + (ElementCount + i) * ElementLength;
			int template = workingRun.Start + (ElementCount + i - 1) * ElementLength;
			for (int j = 0; j < ElementLength; j++)
			{
				token.ChangeData(model, start + j, model[template + j]);
			}
		}
		for (int k = newCount * ElementLength; k < ElementCount * ElementLength; k++)
		{
			token.ChangeData(model, workingRun.Start + k, byte.MaxValue);
		}
		WriteParentCount(token, workingRun.PointerSources, newCount);
		return new ExpansionTrainerTeamRun(model, workingRun.Start, workingRun.PointerSources);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		ITableRunExtensions.Clear(this, model, changeToken, start, length);
	}

	IUpdateFromParentRun IUpdateFromParentRun.UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		if (!(model.GetNextRun(pointerSource) is ITableRun table))
		{
			return this;
		}
		if (!parentSegmentChange.InRange(0, table.ElementContent.Count))
		{
			return this;
		}
		string changed = table.ElementContent[parentSegmentChange].Name.ToLower();
		if (!(changed == "pokemoncount") && !(changed == "partysize"))
		{
			return this;
		}
		int newCount = ReadParentCount(model, table, pointerSource);
		if (newCount < 1 || newCount > 6 || newCount == ElementCount)
		{
			return this;
		}
		return (IUpdateFromParentRun)Append(token, newCount - ElementCount);
	}

	public IEnumerable<int> Search(string parentArrayName, int id)
	{
		for (int i = 0; i < ElementCount; i++)
		{
			int start = Start + i * ElementLength;
			switch (parentArrayName)
			{
			case "data.pokemon.stats":
				if (model.ReadMultiByteValue(start + 20, 2) == id)
				{
					yield return start + 20;
				}
				break;
			case "data.pokemon.moves.stats":
			{
				for (int j = 0; j < 4; j++)
				{
					if (model.ReadMultiByteValue(start + 12 + j * 2, 2) == id)
					{
						yield return start + 12 + j * 2;
					}
				}
				break;
			}
			case "data.items.stats":
				if (model.ReadMultiByteValue(start + 22, 2) == id)
				{
					yield return start + 22;
				}
				break;
			case "data.abilities.names":
				if (model.ReadMultiByteValue(start + 24, 2) == id)
				{
					yield return start + 24;
				}
				break;
			}
		}
	}

	private IReadOnlyList<string> Names(string table)
	{
		return ModelCacheScope.GetCache(model).GetOptions(table);
	}

	private static string NameOf(IReadOnlyList<string> names, int id)
	{
		if (names == null || id < 0 || id >= names.Count || string.IsNullOrEmpty(names[id]))
		{
			return id.ToString();
		}
		return names[id];
	}

	/// <summary>
	/// Options with spaces are stored quoted ("Great Ball"), so compare with and without quotes, exact first, then by prefix, then partial.
	/// </summary>
	private static int FindOption(IReadOnlyList<string> names, string text)
	{
		if (names == null || names.Count == 0)
		{
			return 0;
		}
		text = text.Trim().Trim('"');
		if (text.Length == 0)
		{
			return 0;
		}
		string quoted = "\"" + text + "\"";
		for (int i = 0; i < names.Count; i++)
		{
			if (names[i] == text || names[i] == quoted)
			{
				return i;
			}
		}
		for (int j = 0; j < names.Count; j++)
		{
			if (string.Equals(names[j].Trim('"'), text, StringComparison.OrdinalIgnoreCase))
			{
				return j;
			}
		}
		for (int k = 0; k < names.Count; k++)
		{
			if (names[k].Trim('"').StartsWith(text, StringComparison.OrdinalIgnoreCase))
			{
				return k;
			}
		}
		return Math.Max(0, names.IndexOfPartial(text));
	}

	/// <summary>
	/// Like FindOption, but a number is used as-is, and when the name list isn't available (the table's anchor is missing or broken)
	/// the old value is kept: FindOption would answer 0 for every name, which wipes species / moves / items.
	/// </summary>
	private static int FindOptionOrKeep(IReadOnlyList<string> names, string text, int oldValue)
	{
		if (int.TryParse(text.Trim().Trim('"'), out var number) && number >= 0)
		{
			return number;
		}
		if (names == null || names.Count == 0)
		{
			return oldValue;
		}
		return FindOption(names, text);
	}

	private static int ReadValue(byte[] bytes, int offset, int width)
	{
		int value = 0;
		for (int i = 0; i < width; i++)
		{
			value |= bytes[offset + i] << 8 * i;
		}
		return value;
	}

	private static string Quote(string name)
	{
		if (!name.Contains(' ') || name.StartsWith("\""))
		{
			return name;
		}
		return "\"" + name + "\"";
	}

	private static int[] UnpackIVs(int packed)
	{
		return (from i in Enumerable.Range(0, 6)
			select (packed >> 5 * i) & 0x1F).ToArray();
	}

	private static int PackIVs(IReadOnlyList<int> ivs)
	{
		int packed = 0;
		for (int i = 0; i < 6; i++)
		{
			packed |= ivs[i].LimitToRange(0, 31) << 5 * i;
		}
		return packed;
	}

	public string SerializeRun()
	{
		IReadOnlyList<string> species = Names("data.pokemon.stats");
		IReadOnlyList<string> moves = Names("data.pokemon.moves.stats");
		IReadOnlyList<string> items = Names("data.items.stats");
		IReadOnlyList<string> abilities = Names("data.abilities.names");
		IReadOnlyList<string> natures = Names("natures");
		IReadOnlyList<string> types = Names("data.pokemon.type.names");
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < ElementCount; i++)
		{
			int start = Start + i * ElementLength;
			byte level = model[start + 26];
			int speciesID = model.ReadMultiByteValue(start + 20, 2);
			int itemID = model.ReadMultiByteValue(start + 22, 2);
			int[] ivs = UnpackIVs(model.ReadMultiByteValue(start + 8, 4));
			string ivText = (Enumerable.All(ivs, (int iv) => iv == ivs[0]) ? ivs[0].ToString() : "/".Join(ivs.Select((int iv) => iv.ToString())));
			StringBuilder stringBuilder = builder;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 3, stringBuilder);
			handler.AppendFormatted(level);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(Quote(NameOf(species, speciesID)));
			handler.AppendLiteral(" (IVs=");
			handler.AppendFormatted(ivText);
			handler.AppendLiteral(")");
			stringBuilder2.Append(ref handler);
			if (itemID != 0)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
				handler.AppendLiteral(" @");
				handler.AppendFormatted(Quote(NameOf(items, itemID)));
				stringBuilder3.Append(ref handler);
			}
			builder.AppendLine();
			for (int j = 0; j < 4; j++)
			{
				int moveID = model.ReadMultiByteValue(start + 12 + j * 2, 2);
				if (moveID != 0)
				{
					stringBuilder = builder;
					StringBuilder stringBuilder4 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
					handler.AppendLiteral("- ");
					handler.AppendFormatted(NameOf(moves, moveID));
					stringBuilder4.AppendLine(ref handler);
				}
			}
			List<string> extras = new List<string>();
			int ability = model.ReadMultiByteValue(start + 24, 2);
			if (ability != 0)
			{
				extras.Add("ability=" + Quote(NameOf(abilities, ability)));
			}
			byte b = model[start + 29];
			int nature = b & 0x1F;
			int gender = (b >> 5) & 3;
			int num = (b >> 7) & 1;
			if (nature != 0)
			{
				extras.Add("nature=" + NameOf(natures, nature));
			}
			if (gender != 3)
			{
				extras.Add("gender=" + gender switch
				{
					2 => "female", 
					1 => "male", 
					_ => gender.ToString(), 
				});
			}
			if (num != 0)
			{
				extras.Add("shiny=yes");
			}
			byte ball = model[start + 27];
			if (ball != 28)
			{
				extras.Add("ball=" + ((ball == 29) ? "random" : Quote(NameOf(items, ball))));
			}
			byte friendship = model[start + 28];
			if (friendship != 0)
			{
				extras.Add($"friendship={friendship}");
			}
			byte b2 = model[start + 30];
			int tera = b2 & 0x1F;
			int gmax = (b2 >> 5) & 1;
			int num2 = (b2 >> 6) & 1;
			if (tera != 0)
			{
				extras.Add("tera=" + NameOf(types, tera));
			}
			int dmaxLevel = model[start + 31] & 0xF;
			if (gmax != 0)
			{
				extras.Add("gmax=yes");
			}
			if (num2 != 0)
			{
				extras.Add("dynamax=yes");
			}
			else if (gmax != 0 || dmaxLevel != 10)
			{
				extras.Add("dynamax=no");
			}
			if (dmaxLevel != 10)
			{
				extras.Add($"dmaxlevel={dmaxLevel}");
			}
			int tags = model.ReadMultiByteValue(start + 32, 4);
			if (tags != 0)
			{
				extras.Add($"tags={tags:X}");
			}
			int evPointer = model.ReadPointer(start + 4);
			if (evPointer >= 0 && evPointer + 6 <= model.Count)
			{
				extras.Add("evs=" + "/".Join(from k in 6.Range()
					select model[evPointer + k].ToString()));
			}
			int nickPointer = model.ReadPointer(start);
			if (nickPointer >= 0 && nickPointer < model.Count)
			{
				string nick = model.TextConverter.Convert(model, nickPointer, 12).Trim('"');
				extras.Add("nickname=\"" + nick + "\"");
			}
			if (extras.Count > 0)
			{
				builder.AppendLine("* " + " ".Join(extras));
			}
			if (i + 1 < ElementCount)
			{
				builder.AppendLine();
			}
		}
		return builder.ToString();
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> movedChildren)
	{
		movedChildren = new List<int>();
		return DeserializeRun(content, token, setDefaultMoves: false, setDefaultItems: false, out changedOffsets);
	}

	public ITrainerTeamRun DeserializeRun(string content, ModelDelta token, bool setDefaultMoves, bool setDefaultItems, out IReadOnlyList<int> changedOffsets)
	{
		List<int> changed = new List<int>();
		content = NormalizeShowdown(content);
		List<string> list = (from text in content.Split('\n')
			select text.Trim('\r').Trim()).ToList();
		IReadOnlyList<string> species = Names("data.pokemon.stats");
		IReadOnlyList<string> moves = Names("data.pokemon.moves.stats");
		IReadOnlyList<string> items = Names("data.items.stats");
		IReadOnlyList<string> abilities = Names("data.abilities.names");
		IReadOnlyList<string> natures = Names("natures");
		IReadOnlyList<string> types = Names("data.pokemon.type.names");
		List<byte[]> records = new List<byte[]>();
		List<bool> evsWritten = new List<bool>();
		byte[] current = null;
		int moveIndex = 0;
		foreach (string line in list)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				continue;
			}
			if (line.StartsWith("-"))
			{
				if (current != null && moveIndex < 4)
				{
					string moveName = line.Substring(1).Trim().Trim('"');
					int num;
					switch (moveName)
					{
					default:
						num = FindOptionOrKeep(moves, moveName, ReadValue(current, 12 + moveIndex * 2, 2));
						break;
					case "":
					case "-":
					case "none":
						num = 0;
						break;
					}
					int moveID = num;
					WriteValue(current, 12 + moveIndex * 2, 2, moveID);
					moveIndex++;
				}
			}
			else if (line.StartsWith("*"))
			{
				if (current != null && ApplyExtras(current, line.Substring(1), items, abilities, natures, types, token))
				{
					evsWritten[evsWritten.Count - 1] = true;
				}
			}
			else
			{
				if (records.Count >= 6)
				{
					continue;
				}
				string[] tokens = line.Split(' ', 2);
				if (tokens.Length < 2 || !int.TryParse(tokens[0], out var level))
				{
					continue;
				}
				current = TemplateFor(records.Count);
				ResetExtras(current);
				records.Add(current);
				evsWritten.Add(item: false);
				moveIndex = 0;
				if (moves != null && moves.Count > 0)
				{
					for (int j = 0; j < 4; j++)
					{
						WriteValue(current, 12 + j * 2, 2, 0);
					}
				}
				current[26] = (byte)level.LimitToRange(0, 255);
				string[] itemSplit = tokens[1].Split('@', 2);
				int itemID = 0;
				if (itemSplit.Length == 2)
				{
					itemID = FindOptionOrKeep(items, itemSplit[1], ReadValue(current, 22, 2));
				}
				WriteValue(current, 22, 2, itemID);
				string[] ivSplit = itemSplit[0].Split('(', 2);
				if (ivSplit.Length == 2)
				{
					string[] parts = ivSplit[1].Replace(")", "").Split('=').Last()
						.Trim()
						.Split('/');
					int[] ivs = new int[6];
					if (parts.Length == 1 && int.TryParse(parts[0], out var all))
					{
						for (int k = 0; k < 6; k++)
						{
							ivs[k] = all;
						}
					}
					else
					{
						for (int k2 = 0; k2 < 6 && k2 < parts.Length; k2++)
						{
							int.TryParse(parts[k2], out ivs[k2]);
						}
					}
					WriteValue(current, 8, 4, PackIVs(ivs));
				}
				string speciesName = ivSplit[0].Trim().Trim('"');
				WriteValue(current, 20, 2, FindOptionOrKeep(species, speciesName, ReadValue(current, 20, 2)));
			}
		}
		for (int i = 0; i < records.Count; i++)
		{
			if (!evsWritten[i])
			{
				WriteValue(records[i], 4, 4, 0);
			}
		}
		if (records.Count == 0)
		{
			records.Add(TemplateFor(0));
		}
		if (setDefaultMoves | setDefaultItems)
		{
			foreach (byte[] record in records)
			{
				int speciesID = record[20] | (record[21] << 8);
				if (setDefaultMoves)
				{
					IReadOnlyList<int> defaults = GetDefaultMoves(speciesID, record[26]);
					for (int j2 = 0; j2 < 4; j2++)
					{
						WriteValue(record, 12 + j2 * 2, 2, defaults[j2]);
					}
				}
				if (setDefaultItems)
				{
					ITableRun pokemonTable = model.GetTable("data.pokemon.stats");
					WriteValue(record, 22, 2, (pokemonTable != null) ? pokemonTable.ReadValue(model, speciesID, "item1") : 0);
				}
			}
		}
		ExpansionTrainerTeamRun workingRun = this;
		int newLength = records.Count * ElementLength;
		if (newLength > Length)
		{
			workingRun = model.RelocateForExpansion(token, workingRun, newLength);
		}
		for (int i2 = 0; i2 < records.Count; i2++)
		{
			int start = workingRun.Start + i2 * ElementLength;
			for (int j3 = 0; j3 < ElementLength; j3++)
			{
				if (model[start + j3] != records[i2][j3])
				{
					token.ChangeData(model, start + j3, records[i2][j3]);
					changed.Add(start + j3);
				}
			}
		}
		for (int i3 = newLength; i3 < Length; i3++)
		{
			token.ChangeData(model, workingRun.Start + i3, byte.MaxValue);
		}
		WriteParentCount(token, workingRun.PointerSources, records.Count);
		changedOffsets = changed;
		return new ExpansionTrainerTeamRun(model, workingRun.Start, workingRun.PointerSources);
	}

	/// <summary>
	/// Accepts Pokémon Showdown sets and pokeemerald-expansion .party sets (the format trainerproc reads) and converts them into this run's native text.
	/// Native lines pass through unchanged, so the two formats can be mixed. Example input:
	///   Geodude @ Oran Berry
	///   Level: 12
	///   Ability: Rock Head
	///   EVs: 252 Atk / 4 Def
	///   IVs: 31 HP / 0 Atk
	///   Adamant Nature
	///   - Tackle
	/// </summary>
	public static string NormalizeShowdown(string content)
	{
		StringBuilder output = new StringBuilder();
		string header = null;
		string species = null;
		string item = null;
		string ivs = null;
		int level = 100;
		bool showdownBlock = false;
		List<string> moves = new List<string>();
		List<string> extras = new List<string>();
		string[] array = content.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string line = array[i].Trim('\r').Trim();
			if (line.Length == 0)
			{
				continue;
			}
			if (line.StartsWith("-"))
			{
				if (header == null && species == null)
				{
					output.AppendLine(line);
				}
				else
				{
					moves.Add(line.Substring(1).Trim());
				}
				continue;
			}
			if (line.StartsWith("*"))
			{
				if (header == null && species == null)
				{
					output.AppendLine(line);
				}
				else
				{
					extras.Add(line.Substring(1).Trim());
				}
				continue;
			}
			if (char.IsDigit(line[0]))
			{
				Flush();
				header = line;
				level = -1;
				continue;
			}
			int colon = line.IndexOf(':');
			bool inBlock = header != null || species != null;
			if (colon > 0)
			{
				int scratchLevel = level;
				string scratchIvs = ivs;
				List<string> scratchExtras = (inBlock ? extras : new List<string>());
				if (TryShowdownKey(line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim(), ref scratchLevel, ref scratchIvs, scratchExtras))
				{
					if (inBlock)
					{
						level = scratchLevel;
						ivs = scratchIvs;
					}
					continue;
				}
			}
			if (line.EndsWith(" Nature", StringComparison.OrdinalIgnoreCase))
			{
				if (inBlock)
				{
					extras.Add("nature=" + line.Substring(0, line.Length - " Nature".Length).Trim());
				}
				continue;
			}
			Flush();
			showdownBlock = true;
			level = 100;
			string text = line;
			int at = text.IndexOf('@');
			if (at >= 0)
			{
				item = text.Substring(at + 1).Trim();
				text = text.Substring(0, at).Trim();
			}
			while (text.EndsWith(")"))
			{
				int open = text.LastIndexOf('(');
				if (open < 0)
				{
					break;
				}
				string inner = text.Substring(open + 1, text.Length - open - 2).Trim();
				text = text.Substring(0, open).Trim();
				if (inner.Equals("M", StringComparison.OrdinalIgnoreCase))
				{
					extras.Add("gender=male");
				}
				else if (inner.Equals("F", StringComparison.OrdinalIgnoreCase))
				{
					extras.Add("gender=female");
				}
				else if (inner.Length > 0)
				{
					text = inner;
				}
			}
			species = text.Trim();
		}
		Flush();
		return output.ToString();
		void Flush()
		{
			if (header != null || species != null)
			{
				if (showdownBlock)
				{
					header = $"{level} {Quote(species)}";
					if (ivs != null)
					{
						header = header + " (IVs=" + ivs + ")";
					}
					if (!string.IsNullOrEmpty(item))
					{
						header = header + " @" + Quote(item);
					}
				}
				else if (level >= 0 && header != null)
				{
					string[] parts = header.Split(' ', 2);
					if (parts.Length == 2 && int.TryParse(parts[0], out var _))
					{
						header = $"{level} {parts[1]}";
					}
				}
				output.AppendLine(header);
				foreach (string move in moves)
				{
					output.AppendLine("- " + move);
				}
				if (extras.Count > 0)
				{
					output.AppendLine("* " + " ".Join(extras));
				}
				header = (species = (item = (ivs = null)));
				level = -1;
				showdownBlock = false;
				moves.Clear();
				extras.Clear();
			}
		}
	}

	private static bool TryShowdownKey(string key, string value, ref int level, ref string ivs, List<string> extras)
	{
		switch (key.ToLowerInvariant())
		{
		case "level":
		{
			if (int.TryParse(value, out var lv))
			{
				level = lv;
			}
			return true;
		}
		case "ability":
			extras.Add("ability=" + value);
			return true;
		case "evs":
			extras.Add("evs=" + ParseStatList(value, 0));
			return true;
		case "ivs":
			ivs = ParseStatList(value, 31);
			return true;
		case "shiny":
			extras.Add("shiny=" + (IsYes(value) ? "yes" : "no"));
			return true;
		case "ball":
			extras.Add("ball=" + value);
			return true;
		case "happiness":
		case "friendship":
			extras.Add("friendship=" + value);
			return true;
		case "gender":
			extras.Add("gender=" + value);
			return true;
		case "nature":
			extras.Add("nature=" + value);
			return true;
		case "tera type":
		case "tera":
			extras.Add("tera=" + value);
			return true;
		case "dynamax level":
			extras.Add("dmaxlevel=" + value);
			return true;
		case "gigantamax":
			extras.Add("gmax=" + (IsYes(value) ? "yes" : "no"));
			return true;
		case "dynamax":
			extras.Add("dynamax=" + (IsYes(value) ? "yes" : "no"));
			return true;
		case "nickname":
			return true;
		default:
			return false;
		}
	}

	/// <summary>
	/// '252 Atk / 4 Def / 252 Spe' -&gt; 'hp/atk/def/spe/spa/spd' values in the game's order; unspecified stats get the default.
	/// </summary>
	private static string ParseStatList(string text, int defaultValue)
	{
		int[] values = Enumerable.Repeat(defaultValue, 6).ToArray();
		string[] array = text.Split('/');
		for (int i = 0; i < array.Length; i++)
		{
			string[] tokens = array[i].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (tokens.Length >= 2 && int.TryParse(tokens[0], out var amount))
			{
				string text2;
				switch (tokens[1].ToLowerInvariant())
				{
				case "hp":
					text2 = "hp";
					break;
				case "atk":
				case "attack":
					text2 = "atk";
					break;
				case "def":
				case "defense":
					text2 = "def";
					break;
				case "spe":
				case "speed":
					text2 = "spe";
					break;
				case "spa":
				case "spatk":
				case "sp.atk":
				case "sp.att":
				case "spattack":
					text2 = "spa";
					break;
				case "spd":
				case "spdef":
				case "sp.def":
				case "spdefense":
					text2 = "spd";
					break;
				default:
					text2 = null;
					break;
				}
				string stat = text2;
				int index = Array.IndexOf(statOrder, stat);
				if (index >= 0)
				{
					values[index] = amount;
				}
			}
		}
		return "/".Join(values.Select((int v) => v.ToString()));
	}

	/// <summary>
	/// The last 4 level-up moves the species knows at the given level, read from the species' levelUpMoves list ([move: level:] records).
	/// </summary>
	private IReadOnlyList<int> GetDefaultMoves(int speciesID, int level)
	{
		List<int> results = new List<int>();
		ITableRun species = model.GetTable("data.pokemon.stats");
		if (species != null && speciesID < species.ElementCount)
		{
			int offset = 0;
			int listOffset = -1;
			foreach (ArrayRunElementSegment segment in species.ElementContent)
			{
				if (segment.Name == "levelUpMoves")
				{
					listOffset = offset;
					break;
				}
				offset += segment.Length;
			}
			if (listOffset >= 0)
			{
				int listStart = model.ReadPointer(species.Start + species.ElementLength * speciesID + listOffset);
				if (model.GetNextRun(listStart) is ITableRun list && list.Start == listStart && list.ElementContent.Count >= 2)
				{
					int moveWidth = list.ElementContent[0].Length;
					int levelWidth = list.ElementContent[1].Length;
					for (int i = 0; i < list.ElementCount; i++)
					{
						int move = model.ReadMultiByteValue(list.Start + i * list.ElementLength, moveWidth);
						int moveLevel = model.ReadMultiByteValue(list.Start + i * list.ElementLength + moveWidth, levelWidth);
						if (move == 0 && moveLevel == 0)
						{
							break;
						}
						if (moveLevel <= level)
						{
							results.Remove(move);
							results.Add(move);
						}
					}
				}
			}
		}
		while (results.Count > 4)
		{
			results.RemoveAt(0);
		}
		while (results.Count < 4)
		{
			results.Add(0);
		}
		return results;
	}

	private byte[] TemplateFor(int index)
	{
		byte[] bytes = new byte[ElementLength];
		if (index < ElementCount)
		{
			Array.Copy(model.RawData, Start + index * ElementLength, bytes, 0, ElementLength);
		}
		else if (ElementCount > 0)
		{
			Array.Copy(model.RawData, Start + (ElementCount - 1) * ElementLength, bytes, 0, ElementLength);
			WriteValue(bytes, 0, 4, 0);
			WriteValue(bytes, 4, 4, 0);
		}
		else
		{
			bytes[27] = 28;
			bytes[29] = 96;
			bytes[31] = 10;
		}
		return bytes;
	}

	private static void WriteValue(byte[] bytes, int offset, int width, int value)
	{
		for (int i = 0; i < width; i++)
		{
			bytes[offset + i] = (byte)(value >> 8 * i);
		}
	}

	/// <summary>
	/// Sets every field that the '*' line can change to its default (the value that SerializeRun doesn't write).
	/// The pointers (nickname, EVs) and the padding bits are kept.
	/// </summary>
	private static void ResetExtras(byte[] record)
	{
		WriteValue(record, 24, 2, 0);
		record[27] = 28;
		record[28] = 0;
		record[29] = 96;
		record[30] = (byte)(record[30] & 0x80);
		record[31] = (byte)((record[31] & 0xF0) | 0xA);
		WriteValue(record, 32, 4, 0);
	}

	/// <summary>
	/// Applies one '*' line. Returns true if the line had an 'evs=' key.
	/// Like the expansion's trainerproc ('Gigantamax: Yes' / 'Dynamax Level: n' set shouldUseDynamax), gmax=yes and dmaxlevel=n
	/// also mean dynamax=yes, unless the line says dynamax=no.
	/// </summary>
	private bool ApplyExtras(byte[] record, string text, IReadOnlyList<string> items, IReadOnlyList<string> abilities, IReadOnlyList<string> natures, IReadOnlyList<string> types, ModelDelta token)
	{
		bool hasEvs = false;
		bool impliesDynamax = false;
		bool? dynamax = null;
		foreach (ExtraField item in ParseKeyValues(text))
		{
			string v = item.Value.Trim().Trim('"');
			switch (CanonicalKey(item.Key))
			{
			case "ability":
				WriteValue(record, 24, 2, FindOption(abilities, v));
				break;
			case "nature":
			{
				int n = FindOption(natures, v);
				record[29] = (byte)((record[29] & -32) | (n & 0x1F));
				break;
			}
			case "gender":
			{
				int g = ParseGender(v);
				if (g >= 0)
				{
					record[29] = (byte)((record[29] & -97) | ((g & 3) << 5));
				}
				break;
			}
			case "shiny":
			{
				int s = ParseBool(v);
				if (s >= 0)
				{
					record[29] = (byte)((record[29] & 0x7F) | (s << 7));
				}
				break;
			}
			case "ball":
			{
				string text2 = v.ToLower();
				int b;
				if (text2 == "default" || text2 == "")
				{
					b = 28;
				}
				else if (v.ToLower() == "random")
				{
					b = 29;
				}
				else
				{
					b = (int.TryParse(v, out var bv) ? bv : FindOption(items, v));
				}
				record[27] = (byte)b.LimitToRange(0, 255);
				break;
			}
			case "friendship":
			{
				if (int.TryParse(v, out var f))
				{
					record[28] = (byte)f.LimitToRange(0, 255);
				}
				break;
			}
			case "tera":
			{
				int t = ParseType(types, v);
				if (t >= 0)
				{
					record[30] = (byte)((record[30] & -32) | (t & 0x1F));
				}
				break;
			}
			case "gmax":
			{
				int g2 = ParseBool(v);
				if (g2 >= 0)
				{
					record[30] = (byte)((record[30] & -33) | (g2 << 5));
					if (g2 == 1)
					{
						impliesDynamax = true;
					}
				}
				break;
			}
			case "dynamax":
			{
				int d = ParseBool(v);
				if (d >= 0)
				{
					dynamax = d == 1;
				}
				break;
			}
			case "dmaxlevel":
			{
				if (int.TryParse(v, out var dl) && dl.InRange(0, 11))
				{
					record[31] = (byte)((record[31] & 0xF0) | dl);
					impliesDynamax = true;
				}
				break;
			}
			case "tags":
			{
				if (int.TryParse(v, NumberStyles.HexNumber, null, out var tags))
				{
					WriteValue(record, 32, 4, tags);
				}
				break;
			}
			case "evs":
			{
				hasEvs = true;
				string[] parts = v.Split('/');
				int[] evs = new int[6];
				for (int k = 0; k < 6 && k < parts.Length; k++)
				{
					int.TryParse(parts[k], out evs[k]);
				}
				int pointer = (record[4] | (record[5] << 8) | (record[6] << 16) | (record[7] << 24)) - 134217728;
				if (Enumerable.All(evs, (int e) => e == 0) && (pointer < 0 || pointer >= model.Count))
				{
					break;
				}
				if (pointer < 0 || pointer + 6 > model.Count)
				{
					pointer = model.FindFreeSpace(256, 8);
					if (pointer < 0)
					{
						break;
					}
					WriteValue(record, 4, 4, pointer + 134217728);
				}
				for (int k2 = 0; k2 < 6; k2++)
				{
					if (model[pointer + k2] != evs[k2])
					{
						token.ChangeData(model, pointer + k2, (byte)evs[k2].LimitToRange(0, 255));
					}
				}
				break;
			}
			}
		}
		bool? useDynamax = dynamax ?? (impliesDynamax ? new bool?(true) : ((bool?)null));
		if (useDynamax.HasValue)
		{
			record[30] = (byte)((record[30] & -65) | ((useDynamax.Value ? 1 : 0) << 6));
		}
		return hasEvs;
	}

	private static bool IsYes(string v)
	{
		return ParseBool(v) == 1;
	}

	/// <summary>1 for yes, 0 for no, -1 if it's neither.</summary>
	internal static int ParseBool(string v)
	{
		switch (v.Trim().Trim('"').ToLowerInvariant())
		{
		case "yes":
		case "true":
		case "1":
		case "y":
		case "on":
			return 1;
		case "no":
		case "false":
		case "0":
		case "n":
		case "off":
			return 0;
		default:
			return -1;
		}
	}

	/// <summary>1 male, 2 female, 3 random, -1 if unknown.</summary>
	internal static int ParseGender(string v)
	{
		switch (v.Trim().Trim('"').ToLowerInvariant())
		{
		case "male":
		case "m":
		case "1":
			return 1;
		case "female":
		case "f":
		case "2":
			return 2;
		case "random":
		case "any":
		case "3":
		case "default":
			return 3;
		case "0":
			return 0;
		default:
			return -1;
		}
	}

	/// <summary>
	/// A type by name ('Fire', 'fire', 'TYPE_FIRE', '"Fire"'), by the beginning of its name ('Fir'), or by number.
	/// 'none' / 'no' / '-' clear it. Returns -1 when nothing matches (a partial match anywhere in a name would pick a random type).
	/// </summary>
	internal static int ParseType(IReadOnlyList<string> types, string text)
	{
		text = text.Trim().Trim('"').Trim();
		if (text.StartsWith("TYPE_", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(5);
		}
		text = text.Replace('_', ' ');
		if (int.TryParse(text, out var number))
		{
			if (!number.InRange(0, 32))
			{
				return -1;
			}
			return number;
		}
		switch (text.ToLowerInvariant())
		{
		case "":
		case "none":
		case "no":
		case "-":
		case "0":
			return 0;
		default:
		{
			if (types == null)
			{
				return -1;
			}
			for (int i = 0; i < types.Count; i++)
			{
				if (string.Equals(types[i]?.Trim('"'), text, StringComparison.OrdinalIgnoreCase))
				{
					if (i >= 32)
					{
						return -1;
					}
					return i;
				}
			}
			if (text.Length >= 2)
			{
				for (int j = 0; j < types.Count && j < 32; j++)
				{
					if (types[j] != null && types[j].Trim('"').StartsWith(text, StringComparison.OrdinalIgnoreCase))
					{
						return j;
					}
				}
			}
			return -1;
		}
		}
	}

	/// <summary>
	/// The key of a '*' line field, in its canonical spelling, or null if it isn't one.
	/// Spaces, '_' and '-' and capital letters don't matter, and the Showdown / .party names are accepted too ('Tera Type', 'Gigantamax', 'Dynamax Level').
	/// </summary>
	internal static string CanonicalKey(string key)
	{
		switch (new string((key ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant())
		{
		case "ability":
			return "ability";
		case "nature":
			return "nature";
		case "gender":
			return "gender";
		case "shiny":
		case "isshiny":
			return "shiny";
		case "ball":
		case "pokeball":
			return "ball";
		case "friendship":
		case "happiness":
			return "friendship";
		case "tera":
		case "teratype":
			return "tera";
		case "gmax":
		case "gigantamax":
		case "gigantamaxfactor":
			return "gmax";
		case "dynamax":
		case "dmax":
		case "shouldusedynamax":
		case "shoulddynamax":
			return "dynamax";
		case "dmaxlevel":
		case "dynamaxlevel":
		case "dmaxlvl":
			return "dmaxlevel";
		case "tags":
			return "tags";
		case "evs":
		case "ev":
			return "evs";
		case "nickname":
		case "nick":
			return "nickname";
		default:
			return null;
		}
	}

	/// <summary>
	/// key=value key="value with spaces" key=value with spaces (words without '=' continue the previous value).
	/// 'key = value' and 'key: value' work too, and so do the two-word keys 'Tera Type' and 'Dynamax Level'.
	/// A word on its own at the start of the line, or after a value that doesn't take more words, is 'word=yes' ('* dynamax gmax').
	/// Start/Length cover the whole 'key=value' text (for the error marks of the text editor).
	/// </summary>
	internal static IReadOnlyList<ExtraField> ParseKeyValues(string text)
	{
		List<(string, int, int, bool)> tokens = new List<(string, int, int, bool)>();
		int i = 0;
		while (i < text.Length)
		{
			for (; i < text.Length && (char.IsWhiteSpace(text[i]) || text[i] == ',' || text[i] == ';'); i++)
			{
			}
			if (i >= text.Length)
			{
				break;
			}
			int start = i;
			string word;
			if (text[i] == '"')
			{
				int close = text.IndexOf('"', i + 1);
				if (close == -1)
				{
					close = text.Length;
				}
				word = text.Substring(start, Math.Min(close + 1, text.Length) - start);
				i = Math.Min(close + 1, text.Length);
			}
			else
			{
				for (; i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '=' && text[i] != ':' && text[i] != ',' && text[i] != ';'; i++)
				{
				}
				word = text.Substring(start, i - start);
			}
			int end = i;
			int j;
			for (j = i; j < text.Length && text[j] == ' '; j++)
			{
			}
			bool separator = j < text.Length && (text[j] == '=' || text[j] == ':');
			if (separator)
			{
				i = j + 1;
			}
			if (word.Length == 0 && !separator)
			{
				i++;
			}
			else
			{
				tokens.Add((word, start, separator ? i : end, separator));
			}
		}
		List<ExtraField> pairs = new List<ExtraField>();
		List<bool> continued = new List<bool>();
		for (int t = 0; t < tokens.Count; t++)
		{
			(string, int, int, bool) tuple = tokens[t];
			var (word2, start2, end2, _) = tuple;
			if (tuple.Item4)
			{
				string key = word2;
				if (t > 0 && !tokens[t - 1].Item4 && CanonicalKey(key) == null && CanonicalKey(tokens[t - 1].Item1 + key) != null && pairs.Count > 0)
				{
					(string, int, int, bool) previous = tokens[t - 1];
					ExtraField last = pairs[pairs.Count - 1];
					if (last.Key == previous.Item1 && last.Start == previous.Item2)
					{
						pairs.RemoveAt(pairs.Count - 1);
						continued.RemoveAt(continued.Count - 1);
					}
					else if (last.Value.EndsWith(" " + previous.Item1))
					{
						pairs[pairs.Count - 1] = last with
						{
							Value = last.Value.Substring(0, last.Value.Length - previous.Item1.Length - 1),
							Length = previous.Item2 - last.Start
						};
					}
					key = previous.Item1 + " " + key;
					start2 = previous.Item2;
				}
				string value = string.Empty;
				if (t + 1 < tokens.Count && !tokens[t + 1].Item4)
				{
					t++;
					value = tokens[t].Item1;
					end2 = tokens[t].Item3;
				}
				pairs.Add(new ExtraField(key, value, start2, end2 - start2));
				continued.Add(item: false);
			}
			else if (pairs.Count > 0 && TakesMoreWords(pairs[pairs.Count - 1]))
			{
				ExtraField last2 = pairs[pairs.Count - 1];
				pairs[pairs.Count - 1] = last2 with
				{
					Value = last2.Value + " " + word2,
					Length = end2 - last2.Start
				};
				continued[continued.Count - 1] = true;
			}
			else
			{
				pairs.Add(new ExtraField(word2, "yes", start2, end2 - start2));
				continued.Add(item: false);
			}
		}
		return pairs;
	}

	/// <summary>Only names can have spaces without quotes: 'ability=Rock Head', 'ball=Great Ball', 'nature=...'. A number, yes/no, a type or EVs can't.</summary>
	private static bool TakesMoreWords(ExtraField pair)
	{
		if (pair.Value.StartsWith("\""))
		{
			return false;
		}
		string text = CanonicalKey(pair.Key);
		int num;
		switch (text)
		{
		default:
			num = ((text != null) ? 1 : 0);
			break;
		case "ability":
		case "ball":
		case "nature":
		case "nickname":
			num = 0;
			break;
		}
		return num == 0;
	}

	/// <summary>
	/// Problems in a '*' line: unknown keys, and values that can't be used (they would be ignored). Positions are relative to the text after the '*'.
	/// </summary>
	internal static IEnumerable<ExtraField> FindExtraErrors(string text, IReadOnlyList<string> types)
	{
		foreach (ExtraField pair in ParseKeyValues(text))
		{
			string v = pair.Value.Trim().Trim('"');
			bool flag;
			int result;
			switch (CanonicalKey(pair.Key))
			{
			case null:
				flag = false;
				break;
			case "tera":
				flag = ParseType(types, v) >= 0;
				break;
			case "shiny":
			case "gmax":
			case "dynamax":
				flag = ParseBool(v) >= 0;
				break;
			case "gender":
				flag = ParseGender(v) >= 0;
				break;
			case "dmaxlevel":
			{
				flag = int.TryParse(v, out var dl) && dl.InRange(0, 11);
				break;
			}
			case "friendship":
				flag = int.TryParse(v, out result);
				break;
			case "tags":
				flag = int.TryParse(v, NumberStyles.HexNumber, null, out result);
				break;
			default:
				flag = true;
				break;
			}
			if (!flag)
			{
				yield return pair;
			}
		}
	}

	public bool DependsOn(string anchorName)
	{
		switch (anchorName)
		{
		default:
			return anchorName == "data.abilities.names";
		case "data.pokemon.stats":
		case "data.pokemon.moves.stats":
		case "data.items.stats":
			return true;
		}
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		List<AutocompleteItem> result = new List<AutocompleteItem>();
		string trimmed = line.Trim();
		if (trimmed.StartsWith("*"))
		{
			return result;
		}
		if (trimmed.StartsWith("-"))
		{
			string namePart = line.Split(new char[1] { '-' }, 2)[1].Trim();
			if (namePart == string.Empty)
			{
				return result;
			}
			return (from option in Names("data.pokemon.moves.stats")
				where option.MatchesPartial(namePart, onlyCheckLettersAndDigits: true)
				select new AutocompleteItem(option, "- " + option)).ToList();
		}
		caretCharacterIndex = caretCharacterIndex.LimitToRange(0, line.Length);
		string end = line.Substring(caretCharacterIndex).Trim();
		string start = line.Substring(0, caretCharacterIndex).Trim();
		int spaceIndex = start.IndexOf(' ');
		if (spaceIndex == -1)
		{
			return result;
		}
		int num = start.IndexOf('(');
		int atIndex = start.IndexOf('@');
		if (num == -1 && atIndex == -1)
		{
			string level = start.Substring(0, spaceIndex);
			string pokemon = start.Substring(spaceIndex + 1).Trim('"');
			return (from option in ScriptParser.SortOptions(from option in Names("data.pokemon.stats")
					where option.MatchesPartial(pokemon, onlyCheckLettersAndDigits: true)
					select option, pokemon, (string op) => op)
				select new AutocompleteItem(option, $"{level} {Quote(option)} {end}".Trim())).ToList();
		}
		if (atIndex == -1)
		{
			return result;
		}
		string item = start.Substring(atIndex + 1).Trim('"');
		start = start.Substring(0, atIndex);
		return (from option in ScriptParser.SortOptions(from option in Names("data.items.stats")
				where option.MatchesPartial(item, onlyCheckLettersAndDigits: true)
				select option, item, (string op) => op)
			select new AutocompleteItem(option, start.Trim() + " @" + Quote(option))).ToList();
	}

	/// <summary>
	/// The error marks for a trainer team text box that isn't tied to one run (the map editor's trainer panel):
	/// the expansion's when the trainer table's teams are 'tpte' runs, otherwise vanilla HMA's (level / move legality).
	/// </summary>
	public static ITextPreProcessor TeamFormatterFor(IDataModel model)
	{
		ITableRun trainers = model.GetTable("data.trainers.stats");
		if (trainers != null && trainers.ElementContent.Any((ArrayRunElementSegment segment) => segment is ArrayRunPointerSegment arrayRunPointerSegment && arrayRunPointerSegment.InnerFormat == SharedFormatString))
		{
			return new ExpansionTrainerTextFormatter(model);
		}
		return new TrainerTextFormatter(model);
	}
}
