using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class TrainerPokemonTeamRun : BaseRun, ITrainerTeamRun, IStreamRun, IFormattedRun, ISearchTreePayload, ITableRun, IAppendToBuilderRun, IUpdateFromParentRun
{
	private class TeamData
	{
		private readonly List<int> levels = new List<int>();

		private readonly List<int> pokemons = new List<int>();

		private readonly List<int> ivs = new List<int>();

		private readonly List<int> items = new List<int>();

		private readonly List<int> moves = new List<int>();

		private readonly IDataModel model;

		private readonly bool showFullIVByteRange;

		public bool ItemsIncluded { get; private set; }

		public bool MovesIncluded { get; private set; }

		public IReadOnlyList<int> Levels => levels;

		public IReadOnlyList<int> Pokemon => pokemons;

		public IReadOnlyList<int> IVs => ivs;

		public IReadOnlyList<int> Items => items;

		public IReadOnlyList<int> Moves => moves;

		public TeamData(IDataModel model, string[] lines, bool showFullIVByteRange)
		{
			this.model = model;
			this.showFullIVByteRange = showFullIVByteRange;
			int currentPokemonMoveCount = 0;
			IReadOnlyList<string> moveNames = model.GetOptions("data.pokemon.moves.names");
			IReadOnlyList<string> itemNames = model.GetOptions("data.items.stats");
			IReadOnlyList<string> pokemonNames = model.GetOptions("data.pokemon.names");
			foreach (string line in lines)
			{
				if (line.Trim() == "")
				{
					continue;
				}
				if (line.Trim().StartsWith("-"))
				{
					if (pokemons.Count != 0 && currentPokemonMoveCount <= 3)
					{
						MovesIncluded = true;
						string move = line.Trim().Substring(1).Trim(' ', '"');
						int moveIndex = moveNames.IndexOfPartial(move);
						if (moveIndex < 0)
						{
							moveIndex = 0;
						}
						moves[(pokemons.Count - 1) * 4 + currentPokemonMoveCount] = moveIndex;
						currentPokemonMoveCount++;
					}
				}
				else
				{
					if (pokemons.Count == 6)
					{
						continue;
					}
					string[] levelTokenized = line.Split(new char[1] { ' ' }, 2);
					if (levelTokenized.Length == 2 && int.TryParse(levelTokenized[0], out var level))
					{
						levels.Add(level);
						string[] itemTokenized = levelTokenized[1].Split(new char[1] { '@' }, 2);
						AddItem(itemNames, items, itemTokenized);
						string[] ivTokenized = itemTokenized[0].Split(new char[1] { '(' }, 2);
						AddIV(ivs, ivTokenized);
						string pokemon = ivTokenized[0].Trim();
						int pokemonIndex = pokemonNames.IndexOfPartial(pokemon);
						if (pokemonIndex < 0)
						{
							pokemonIndex = 0;
						}
						pokemons.Add(pokemonIndex);
						moves.AddRange(new int[4]);
						currentPokemonMoveCount = 0;
					}
				}
			}
			if (pokemons.Count == 0)
			{
				pokemons.Add(0);
				ivs.Add(0);
				levels.Add(0);
				moves.AddRange(new int[4]);
			}
		}

		public TeamData(IDataModel model, int start, int structType, int count)
		{
			this.model = model;
			ItemsIncluded = (2 & structType) != 0;
			MovesIncluded = (1 & structType) != 0;
			for (int i = 0; i < count; i++)
			{
				ivs.Add(model.ReadMultiByteValue(start, 2));
				levels.Add(model.ReadMultiByteValue(start + 2, 2));
				pokemons.Add(model.ReadMultiByteValue(start + 4, 2));
				start += 6;
				if (ItemsIncluded)
				{
					items.Add(model.ReadMultiByteValue(start, 2));
					start += 2;
				}
				if (MovesIncluded)
				{
					for (int j = 0; j < 4; j++)
					{
						moves.Add(model.ReadMultiByteValue(start + j * 2, 2));
					}
					start += 8;
				}
				else
				{
					moves.AddRange(new int[4]);
				}
				if (!ItemsIncluded)
				{
					start += 2;
				}
			}
		}

		public void SetDefaultMoves(TrainerPokemonTeamRun parent)
		{
			MovesIncluded = true;
			moves.Clear();
			for (int i = 0; i < pokemons.Count; i++)
			{
				moves.AddRange(parent.GetDefaultMoves(pokemons[i], levels[i]));
			}
		}

		public void RemoveMoves()
		{
			MovesIncluded = false;
		}

		public void SetDefaultItems()
		{
			ItemsIncluded = true;
			items.Clear();
			ITableRun pokemonTable = model.GetTable("data.pokemon.stats");
			items.AddRange(pokemons.Select((int p) => pokemonTable?.ReadValue(model, p, "item1") ?? 0));
		}

		public void RemoveItems()
		{
			ItemsIncluded = false;
		}

		private void AddIV(List<int> ivs, string[] ivTokenized)
		{
			if (ivTokenized.Length == 2)
			{
				ivTokenized[1] = ivTokenized[1].Replace(")", "").Trim();
				ivTokenized[1] = ivTokenized[1].Split('=').Last();
				if (int.TryParse(ivTokenized[1], out var fixedIV))
				{
					if (!showFullIVByteRange)
					{
						fixedIV = (int)Math.Round((double)fixedIV * 255.0 / 31.0);
					}
					ivs.Add(fixedIV);
				}
				else
				{
					ivs.Add(0);
				}
			}
			else
			{
				ivs.Add(0);
			}
		}

		private void AddItem(IReadOnlyList<string> itemNames, List<int> items, string[] itemTokenized)
		{
			if (itemTokenized.Length == 2)
			{
				ItemsIncluded = true;
				int itemIndex = itemNames.IndexOfPartial(itemTokenized[1]);
				if (itemIndex < 0)
				{
					itemIndex = 0;
				}
				items.Add(itemIndex);
			}
			else
			{
				items.Add(0);
			}
		}
	}

	public const int IV_Cap = 31;

	public const int TrainerFormat_StructTypeOffset = 0;

	public const int TrainerFormat_PokemonCountOffset = 32;

	public const int TrainerFormat_PointerOffset = 36;

	public const int TrainerFormat_Width = 40;

	public const byte INCLUDE_MOVES = 1;

	public const byte INCLUDE_ITEM = 2;

	public const int PokemonFormat_FixedIVStart = 0;

	public const int PokemonFormat_LevelStart = 2;

	public const int PokemonFormat_PokemonStart = 4;

	public const int PokemonFormat_ItemStart = 6;

	public const int PokemonFormat_MoveStart = 6;

	public static readonly string SharedFormatString = "`tpt`";

	private readonly IDataModel model;

	private readonly int primarySource;

	private readonly bool showFullIVByteRange;

	private object minimumLevels;

	public byte StructType { get; }

	public bool CanAppend => ElementCount < 6;

	string IUpdateFromParentRun.RepointContentShortName => "Team";

	public override int Length => ElementLength * ElementCount;

	public override string FormatString => SharedFormatString;

	public int ElementCount { get; }

	public int ElementLength { get; }

	public IReadOnlyList<string> ElementNames { get; } = new List<string>();

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public IReadOnlyList<IPixelViewModel> Visualizations
	{
		get
		{
			List<IPixelViewModel> list = new List<IPixelViewModel>();
			int monOffset = ElementContent.Take(3).Sum((ArrayRunElementSegment seg) => seg.Length);
			ArrayRunElementSegment monSeg = ElementContent[3];
			ITableRun sprites = model.GetTable("graphics.pokemon.sprites.front");
			if (sprites == null)
			{
				return list;
			}
			for (int i = 0; i < ElementCount; i++)
			{
				int index = model.ReadMultiByteValue(Start + ElementLength * i + monOffset, monSeg.Length);
				int spriteAddress = model.ReadPointer(sprites.Start + sprites.ElementLength * index);
				if (!(model.GetNextRun(spriteAddress) is ISpriteRun sprite))
				{
					return new List<IPixelViewModel>();
				}
				ReadonlyPixelViewModel pixels = SpriteDecorator.BuildSprite(model, sprite, useTransparency: true);
				if (pixels == null)
				{
					return new List<IPixelViewModel>();
				}
				list.Add(pixels);
			}
			return list;
		}
	}

	public ITextPreProcessor PreFormatter => new TrainerTextFormatter(model);

	public TrainerPokemonTeamRun(IDataModel model, int start, bool showFullIVByteRange, SortedSpan<int> sources)
		: base(start, sources)
	{
		this.model = model;
		this.showFullIVByteRange = showFullIVByteRange;
		StructType = 0;
		ElementCount = 1;
		foreach (int source in sources)
		{
			if (model.GetNextRun(source) is ITableRun)
			{
				StructType = model[source - 36];
				ElementCount = model.ReadMultiByteValue(source - 36 + 32, 4);
				primarySource = source;
				break;
			}
		}
		ElementCount = Math.Min(ElementCount, 1000);
		IReadOnlyList<ArrayRunElementSegment> segments = Initialize();
		ElementContent = segments;
		ElementLength = ElementContent.Sum((ArrayRunElementSegment segment) => segment.Length);
	}

	private TrainerPokemonTeamRun(IDataModel model, int start, bool showFullIVByteRange, SortedSpan<int> sources, int primarySource)
		: base(start, sources)
	{
		this.model = model;
		this.showFullIVByteRange = showFullIVByteRange;
		this.primarySource = primarySource;
		StructType = model[primarySource - 36];
		ElementCount = model.ReadMultiByteValue(primarySource - 36 + 32, 4);
		IReadOnlyList<ArrayRunElementSegment> segments = Initialize();
		ElementContent = segments;
		ElementLength = ElementContent.Sum((ArrayRunElementSegment segment) => segment.Length);
	}

	private IReadOnlyList<ArrayRunElementSegment> Initialize()
	{
		List<ArrayRunElementSegment> segments = new List<ArrayRunElementSegment>
		{
			new ArrayRunElementSegment("ivSpread", ElementContentType.Integer, 2),
			new ArrayRunCalculatedSegment(model, "scaledIV", "ivSpread*.12156"),
			new ArrayRunElementSegment("level", ElementContentType.Integer, 2),
			new ArrayRunEnumSegment("mon", 2, "data.pokemon.names")
		};
		if ((StructType & 2) != 0)
		{
			segments.Add(new ArrayRunEnumSegment("item", 2, "data.items.stats"));
		}
		if ((StructType & 1) != 0)
		{
			segments.Add(new ArrayRunEnumSegment("move1", 2, "data.pokemon.moves.names"));
			segments.Add(new ArrayRunEnumSegment("move2", 2, "data.pokemon.moves.names"));
			segments.Add(new ArrayRunEnumSegment("move3", 2, "data.pokemon.moves.names"));
			segments.Add(new ArrayRunEnumSegment("move4", 2, "data.pokemon.moves.names"));
		}
		if ((StructType & 2) == 0)
		{
			segments.Add(new ArrayRunElementSegment("padding", ElementContentType.Integer, 2));
		}
		return segments;
	}

	public IEnumerable<int> Search(string parentArrayName, int id)
	{
		for (int i = 0; i < ElementCount; i++)
		{
			int start = Start + i * ElementLength;
			if (parentArrayName == "data.pokemon.moves.names" && (StructType & 1) != 0)
			{
				for (int j = 0; j < 4; j++)
				{
					int index = start + 6 + j * 2;
					if ((StructType & 2) != 0)
					{
						index += 2;
					}
					if (model.ReadMultiByteValue(index, 2) == id)
					{
						yield return index;
					}
				}
			}
			else if (parentArrayName == "data.pokemon.names")
			{
				int index2 = start + 4;
				if (model.ReadMultiByteValue(index2, 2) == id)
				{
					yield return index2;
				}
			}
			else if (parentArrayName == "data.items.stats" && (StructType & 2) != 0)
			{
				int index3 = start + 6;
				if (model.ReadMultiByteValue(index3, 2) == id)
				{
					yield return index3;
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
		return new TrainerPokemonTeamRun(model, Start, showFullIVByteRange, newPointerSources, primarySource);
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		int totalLength = ElementLength * (ElementCount + length);
		TrainerPokemonTeamRun workingRun = this;
		if (totalLength > workingRun.Length)
		{
			workingRun = model.RelocateForExpansion(token, workingRun, totalLength);
		}
		for (int i = -1; i >= length; i--)
		{
			int start = workingRun.Start + Length + i * ElementLength;
			for (int j = 0; j < ElementLength; j++)
			{
				token.ChangeData(model, start + j, byte.MaxValue);
			}
		}
		for (int k = 0; k < length; k++)
		{
			int start2 = workingRun.Start + Length + k * ElementLength;
			for (int l = 0; l < ElementLength; l++)
			{
				if (ElementCount > 0)
				{
					byte previousMemberValue = model[start2 + l - ElementLength];
					token.ChangeData(model, start2 + l, previousMemberValue);
				}
				else
				{
					token.ChangeData(model, start2 + l, 0);
				}
			}
		}
		int parent = workingRun.PointerSources[0] - 36;
		model.WriteMultiByteValue(parent + 32, 4, token, ElementCount + length);
		return new TrainerPokemonTeamRun(model, workingRun.Start, showFullIVByteRange, workingRun.PointerSources);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		return new TrainerPokemonTeamRun(model, start, showFullIVByteRange, pointerSources);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		ITableRunExtensions.Clear(this, model, changeToken, start, length);
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		changedRuns = new List<int>();
		return DeserializeRun(content, token, setDefaultMoves: false, setDefaultItems: false, out changedOffsets);
	}

	ITrainerTeamRun ITrainerTeamRun.DeserializeRun(string content, ModelDelta token, bool setDefaultMoves, bool setDefaultItems, out IReadOnlyList<int> changedOffsets)
	{
		return DeserializeRun(content, token, setDefaultMoves, setDefaultItems, out changedOffsets);
	}

	public TrainerPokemonTeamRun DeserializeRun(string content, ModelDelta token, bool setDefaultMoves, bool setDefaultItems, out IReadOnlyList<int> changedOffsets)
	{
		HashSet<int> changedAddresses = new HashSet<int>();
		string[] lines = (from line in content.Split(Environment.NewLine)
			select line.Trim()).ToArray();
		TeamData data = new TeamData(model, lines, showFullIVByteRange);
		if (setDefaultMoves)
		{
			data.SetDefaultMoves(this);
		}
		if (setDefaultItems)
		{
			data.SetDefaultItems();
		}
		int totalLength = (data.MovesIncluded ? 16 : 8) * data.Pokemon.Count;
		TrainerPokemonTeamRun workingRun = this;
		if (totalLength > workingRun.Length)
		{
			workingRun = model.RelocateForExpansion(token, workingRun, totalLength);
		}
		WriteData(token, workingRun.Start, data);
		int structType = (data.ItemsIncluded ? 2 : 0) ^ (data.MovesIncluded ? 1 : 0);
		UpdateParents(token, structType, data.Pokemon.Count, workingRun.PointerSources);
		changedOffsets = new List<int>(changedAddresses);
		return new TrainerPokemonTeamRun(model, workingRun.Start, showFullIVByteRange, workingRun.PointerSources);
	}

	private void WriteData(ModelDelta token, int runStart, TeamData data)
	{
		int elementLength = (data.MovesIncluded ? 16 : 8);
		for (int i = 0; i < data.Pokemon.Count; i++)
		{
			int start = runStart + elementLength * i;
			model.WriteMultiByteValue(start, 2, token, data.IVs[i]);
			model.WriteMultiByteValue(start + 2, 2, token, data.Levels[i]);
			model.WriteMultiByteValue(start + 4, 2, token, data.Pokemon[i]);
			start += 6;
			if (data.ItemsIncluded)
			{
				model.WriteMultiByteValue(start, 2, token, data.Items[i]);
				start += 2;
			}
			if (data.MovesIncluded)
			{
				for (int j = 0; j < 4; j++)
				{
					model.WriteMultiByteValue(start + j * 2, 2, token, data.Moves[i * 4 + j]);
				}
				start += 8;
			}
			if (!data.ItemsIncluded)
			{
				model.WriteMultiByteValue(start, 2, token, 0);
			}
		}
		for (int k = elementLength * data.Pokemon.Count; k < Length; k++)
		{
			token.ChangeData(model, runStart + k, byte.MaxValue);
		}
	}

	private void UpdateParents(ModelDelta token, int structType, int pokemonCount, IReadOnlyList<int> pointerSources)
	{
		foreach (int source in pointerSources)
		{
			if (model.GetNextRun(source) is ITableRun)
			{
				int parent = source - 36;
				if (model[parent] != structType)
				{
					token.ChangeData(model, parent, (byte)structType);
				}
				if (model[parent + 32] != pokemonCount)
				{
					model.WriteMultiByteValue(parent + 32, 4, token, pokemonCount);
				}
			}
		}
	}

	public string SerializeRun()
	{
		ModelCacheScope cache = ModelCacheScope.GetCache(model);
		StringBuilder buffer = new StringBuilder();
		for (int i = 0; i < ElementCount; i++)
		{
			int start = Start + ElementLength * i;
			int ivSpread = model.ReadMultiByteValue(start, 2);
			if (!showFullIVByteRange)
			{
				ivSpread = (int)Math.Round((double)(ivSpread * 31) / 255.0);
			}
			int level = model.ReadMultiByteValue(start + 2, 2);
			int pokeID = model.ReadMultiByteValue(start + 4, 2);
			IReadOnlyList<string> pokemonNames = cache.GetOptions("data.pokemon.names");
			string pokemon = ((pokemonNames.Count > pokeID) ? pokemonNames[pokeID] : pokeID.ToString());
			start += 6;
			string item = string.Empty;
			if ((StructType & 2) != 0)
			{
				int itemID = model.ReadMultiByteValue(start, 2);
				IReadOnlyList<string> itemNames = cache.GetOptions("data.items.stats");
				item = ((itemNames.Count > itemID) ? itemNames[itemID] : itemID.ToString());
				item = "@" + item;
				start += 2;
			}
			StringBuilder stringBuilder = buffer;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 4, stringBuilder);
			handler.AppendFormatted(level);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(pokemon);
			handler.AppendLiteral(" (IVs=");
			handler.AppendFormatted(ivSpread);
			handler.AppendLiteral(")");
			handler.AppendFormatted(item);
			stringBuilder2.AppendLine(ref handler);
			if ((StructType & 1) != 0)
			{
				IReadOnlyList<string> moveNames = cache.GetOptions("data.pokemon.moves.names");
				for (int j = 0; j < 4; j++)
				{
					int moveID = model.ReadMultiByteValue(start + j * 2, 2);
					string move = ((moveNames.Count > moveID) ? moveNames[moveID] : moveID.ToString());
					stringBuilder = buffer;
					StringBuilder stringBuilder3 = stringBuilder;
					handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
					handler.AppendLiteral("- ");
					handler.AppendFormatted(move);
					stringBuilder3.AppendLine(ref handler);
				}
			}
			else
			{
				buffer.AppendLine();
			}
			if (i + 1 < ElementCount)
			{
				buffer.AppendLine();
			}
		}
		return buffer.ToString();
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		List<AutocompleteItem> result = new List<AutocompleteItem>();
		if (line.Trim().StartsWith("-"))
		{
			result.AddRange(GetAutocompleteMoveOptions(line, caretCharacterIndex));
		}
		else
		{
			result.AddRange(GetAutocompletePokemonOptions(line, caretCharacterIndex));
		}
		return result;
	}

	private IEnumerable<AutocompleteItem> GetAutocompletePokemonOptions(string line, int caretIndex)
	{
		List<AutocompleteItem> result = new List<AutocompleteItem>();
		string end = line.Substring(caretIndex).Trim();
		string start = line.Substring(0, caretIndex).Trim();
		int spaceIndex = start.IndexOf(" ");
		int parenIndex = start.IndexOf("(");
		int endParenIndex = start.IndexOf(")");
		int atIndex = start.IndexOf("@");
		if (spaceIndex == -1)
		{
			return result;
		}
		if (parenIndex == -1 && atIndex == -1)
		{
			string level = start.Substring(0, spaceIndex);
			string pokemon = start.Substring(spaceIndex + 1);
			return from option in ScriptParser.SortOptions(from option in ArrayRunEnumSegment.GetOptions(model, "data.pokemon.names")
					where option.MatchesPartial(pokemon, onlyCheckLettersAndDigits: true)
					where option.Contains("-") || !pokemon.Contains("-")
					where option.Contains("'") || !pokemon.Contains("'")
					where option.Contains(".") || !pokemon.Contains(".")
					select option, pokemon, (string op) => op)
				select new AutocompleteItem(option, $"{level} {option} {end}");
		}
		if (parenIndex >= 0 && endParenIndex == -1)
		{
			return result;
		}
		if (atIndex == -1)
		{
			return result;
		}
		string item = start.Substring(atIndex + 1);
		start = start.Substring(0, atIndex);
		return from option in ScriptParser.SortOptions(from option in ArrayRunEnumSegment.GetOptions(model, "data.items.stats").ToList()
				where option.MatchesPartial(item, onlyCheckLettersAndDigits: true)
				where option.Contains("-") || !item.Contains("-")
				where option.Contains("'") || !item.Contains("'")
				select option, item, (string op) => op)
			select new AutocompleteItem(option, start.Trim() + " @" + option);
	}

	private IEnumerable<AutocompleteItem> GetAutocompleteMoveOptions(string line, int caretIndex)
	{
		string namePart = line.Split(new char[1] { '-' }, 2)[1].Trim();
		if (namePart == string.Empty)
		{
			return Enumerable.Empty<AutocompleteItem>();
		}
		return from option in ArrayRunEnumSegment.GetOptions(model, "data.pokemon.moves.names")
			where option.MatchesPartial(namePart, onlyCheckLettersAndDigits: true)
			where option.Contains("-") || !namePart.Contains("-")
			select new AutocompleteItem(option, "- " + option);
	}

	public bool DependsOn(string anchorName)
	{
		if (!(anchorName == "data.items.stats") && !(anchorName == "data.pokemon.moves.names"))
		{
			return anchorName == "data.pokemon.names";
		}
		return true;
	}

	IUpdateFromParentRun IUpdateFromParentRun.UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		return UpdateFromParent(token, parentSegmentChange, pointerSource);
	}

	public TrainerPokemonTeamRun UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		if (!(model.GetNextRun(pointerSource) is ITableRun sourceTable))
		{
			return this;
		}
		if (sourceTable.ElementContent.Count <= parentSegmentChange)
		{
			return this;
		}
		if (parentSegmentChange != 0 && sourceTable.ElementContent[parentSegmentChange].Name != "pokemonCount")
		{
			return this;
		}
		byte newStructType = model[pointerSource - 36];
		int newElementCount = model.ReadMultiByteValue(pointerSource - 36 + 32, 4);
		newElementCount = newElementCount.LimitToRange(0, 100);
		TrainerPokemonTeamRun newRun = this;
		if (newElementCount == 0)
		{
			ArrayOffset offsets = sourceTable.ConvertByteOffsetToArrayOffset(pointerSource);
			model.ClearFormatAndData(token, newRun.Start, newRun.Length);
			model.UpdateArrayPointer(token, sourceTable.ElementContent[offsets.SegmentIndex], sourceTable.ElementContent, offsets.ElementIndex, pointerSource, -134217728);
			return null;
		}
		if (newElementCount != ElementCount)
		{
			newRun = (TrainerPokemonTeamRun)newRun.Append(token, newElementCount - ElementCount);
		}
		if (newStructType != StructType)
		{
			TeamData data = new TeamData(model, newRun.Start, StructType, newElementCount);
			if ((newStructType & 1) != 0 && !data.MovesIncluded)
			{
				data.SetDefaultMoves(this);
				_ = newRun.Start;
				newRun = model.RelocateForExpansion(token, newRun, newRun.Length * 2);
			}
			else if ((newStructType & 1) == 0 && data.MovesIncluded)
			{
				data.RemoveMoves();
			}
			if ((newStructType & 2) != 0 && !data.ItemsIncluded)
			{
				data.SetDefaultItems();
			}
			else if ((newStructType & 2) == 0 && data.ItemsIncluded)
			{
				data.RemoveItems();
			}
			WriteData(token, newRun.Start, data);
		}
		if (newElementCount != ElementCount || newStructType != StructType)
		{
			UpdateParents(token, newStructType, newElementCount, newRun.PointerSources);
		}
		return new TrainerPokemonTeamRun(model, newRun.Start, showFullIVByteRange, PointerSources, pointerSource);
	}

	/// <summary>
	/// Finds what 4 moves a pokemon would have by default, based on lvlmoves and the given level
	/// </summary>
	private IReadOnlyList<int> GetDefaultMoves(int pokemon, int currentLevel)
	{
		List<int> results = new List<int>();
		int levelMovesAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.moves.levelup");
		if (model.GetNextRun(levelMovesAddress) is ArrayRun lvlMoves)
		{
			int movesStart = model.ReadPointer(lvlMoves.Start + lvlMoves.ElementLength * pokemon);
			if (model.GetNextRun(movesStart) is ITableRun run)
			{
				for (int i = 0; i < run.ElementCount; i++)
				{
					int level = 0;
					int move = 0;
					if (run.ElementContent.Count == 1)
					{
						(level, move) = PLMRun.SplitToken(model.ReadMultiByteValue(run.Start + i * run.ElementLength, run.ElementLength));
					}
					else if (run.ElementContent.Count == 2)
					{
						move = model.ReadMultiByteValue(run.Start + i * run.ElementLength, run.ElementContent[0].Length);
						level = model.ReadMultiByteValue(run.Start + i * run.ElementLength + run.ElementContent[0].Length, run.ElementContent[1].Length);
					}
					else
					{
						level = int.MaxValue;
					}
					if (currentLevel < level)
					{
						break;
					}
					results.Add(move);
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
}
