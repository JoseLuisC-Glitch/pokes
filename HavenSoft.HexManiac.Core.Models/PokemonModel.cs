using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.Models.Sound;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.Models;

public class PokemonModel : BaseModel
{
	private readonly IList<IFormattedRun> runs = new List<IFormattedRun>();

	private readonly ThreadSafeDictionary<string, int> addressForAnchor = new ThreadSafeDictionary<string, int>();

	private readonly Dictionary<int, string> anchorForAddress = new Dictionary<int, string>();

	private readonly Dictionary<string, SortedSpan<int>> unmappedNameToSources = new Dictionary<string, SortedSpan<int>>();

	private readonly Dictionary<int, string> sourceToUnmappedName = new Dictionary<int, string>();

	private readonly Dictionary<string, int> unmappedConstants = new Dictionary<string, int>();

	private readonly Dictionary<string, ISet<int>> matchedWords = new Dictionary<string, ISet<int>>();

	private readonly Dictionary<int, int> pointerOffsets = new Dictionary<int, int>();

	private readonly ThreadSafeDictionary<string, ValidationList> lists = new ThreadSafeDictionary<string, ValidationList>();

	private readonly Singletons singletons;

	private readonly bool devMode;

	private string metadataLayout;

	private IDictionary<int, SortedSpan<int>> sourcesForDestinations;

	private readonly object threadlock = new object();

	/// <summary>
	/// A ROM whose script engine differs from vanilla (decomp hacks such as pokeemerald-expansion) can describe its
	/// commands in a list called 'scriptmacros'. Each entry is a line in the same syntax as scriptReference.txt
	/// (a command line such as "23 49 38 23 0A vsseeker_rematchid rematchId:" or a macro line). Those lines are
	/// placed in front of the shared reference, so they take precedence over the built-in definitions.
	/// </summary>
	public const string ScriptMacroListName = "scriptmacros";

	private IReadOnlyList<IScriptLine> romScriptLines;

	private IReadOnlyList<IScriptLine> romScriptLinesSource;

	private readonly List<TableGroup> TableGroups = new List<TableGroup>();

	public bool ShowRawIVByteForTrainer { get; protected set; }

	/// <summary>
	/// Messages about loading the metadata (anchors from the TOML that could not be placed, an upgrade that was skipped, ...).
	/// The editor shows them in the Logs tab once the model is initialized.
	/// </summary>
	public List<string> LoadingMessages { get; } = new List<string>();

	/// <summary>Anchors from the TOML that could not be placed when the file was loaded (each one is also in LoadingMessages).</summary>
	public List<StoredAnchor> MissingStoredAnchors { get; } = new List<StoredAnchor>();

	/// <summary>True when loading ran the vanilla "upgrade the metadata to the new HMA version" step.</summary>
	public bool RanMetadataUpgrade { get; private set; }

	public override byte this[int index]
	{
		get
		{
			return base[index];
		}
		set
		{
			base[index] = value;
			ClearPointerCache();
		}
	}

	public virtual int EarliestAllowedAnchor => 0;

	public override IReadOnlyList<string> ListNames => lists.Keys.ToList();

	public override IReadOnlyList<ArrayRun> Arrays
	{
		get
		{
			lock (threadlock)
			{
				List<ArrayRun> results = new List<ArrayRun>();
				foreach (int address in anchorForAddress.Keys)
				{
					int index = BinarySearch(address);
					if (index >= 0 && runs[index] is ArrayRun arrayRun)
					{
						results.Add(arrayRun);
					}
				}
				return results;
			}
		}
	}

	public override IReadOnlyList<IStreamRun> Streams => (from run in runs
		where run is IStreamRun
		select (IStreamRun)run).ToList();

	public override IReadOnlyList<string> Anchors => addressForAnchor.Keys.ToList();

	private void SetIndex(int index, IFormattedRun run)
	{
		runs[index] = run;
	}

	private void InsertIndex(int index, IFormattedRun existingRun)
	{
		lock (threadlock)
		{
			runs.Insert(index, existingRun);
		}
	}

	private void RemoveIndex(int index)
	{
		runs.RemoveAt(index);
	}

	private int BinarySearch(int start)
	{
		return ((List<IFormattedRun>)runs).BinarySearch(new CompareFormattedRun(start), FormattedRunComparer.Instance);
	}

	private int BinarySearchNext(int start)
	{
		int index = ((List<IFormattedRun>)runs).BinarySearch(new CompareFormattedRun(start), FormattedRunComparer.Instance);
		if (index < 0)
		{
			index = ~index;
		}
		return index;
	}

	private IEnumerable<IFormattedRun> RunsStartingFrom(int dataIndex)
	{
		for (int index = BinarySearchNext(dataIndex); index < runs.Count; index++)
		{
			yield return runs[index];
		}
	}

	/// <summary>
	/// setup a cache to make loading faster
	/// </summary>
	private void BuildDestinationToSourceCache(byte[] data)
	{
		Dictionary<int, List<int>> sourcesForDestinations = new Dictionary<int, List<int>>();
		for (int i = 3; i < data.Length; i++)
		{
			if (data[i] != 8 && data[i] != 9)
			{
				continue;
			}
			int source = i - 3;
			int destination = ReadPointer(source);
			if (destination >= 0 && destination < data.Length)
			{
				if (!sourcesForDestinations.ContainsKey(destination))
				{
					sourcesForDestinations.Add(destination, new List<int>());
				}
				sourcesForDestinations[destination].Add(source);
			}
		}
		this.sourcesForDestinations = new Dictionary<int, SortedSpan<int>>();
		foreach (KeyValuePair<int, List<int>> kvp in sourcesForDestinations)
		{
			this.sourcesForDestinations[kvp.Key] = new SortedSpan<int>(kvp.Value.ToArray(), kvp.Value.Count);
		}
	}

	private void ClearPointerCache()
	{
		sourcesForDestinations = null;
	}

	public override IEnumerable<T> All<T>()
	{
		foreach (IFormattedRun run in runs)
		{
			if (run is T)
			{
				yield return (T)run;
			}
		}
	}

	public PokemonModel(byte[] data, StoredMetadata metadata = null, Singletons singletons = null, bool devMode = false)
		: base(data)
	{
		PokemonModel pokemonModel = this;
		this.singletons = singletons;
		this.devMode = devMode;
		ShowRawIVByteForTrainer = metadata?.ShowRawIVByteForTrainer ?? false;
		FormatRunFactory = new FormatRunFactory(ShowRawIVByteForTrainer);
		BuildDestinationToSourceCache(data);
		if (GetType() == typeof(PokemonModel))
		{
			InitializationWorkload = (singletons?.WorkDispatcher ?? InstantDispatch.Instance).RunBackgroundWork(() =>
			{
				pokemonModel.Initialize(metadata);
			});
		}
	}

	protected void Initialize(StoredMetadata metadata)
	{
		Dictionary<int, SortedSpan<int>> pointersForDestination = new Dictionary<int, SortedSpan<int>>();
		SortedList<int, int> destinationForSource = new SortedList<int, int>();
		SearchForPointers(pointersForDestination, destinationForSource);
		WritePointerRuns(pointersForDestination, destinationForSource);
		WriteSpriteRuns(pointersForDestination);
		WriteStringRuns(pointersForDestination);
		FreeSpaceStart = EarliestAllowedAnchor;
		if (metadata == null)
		{
			return;
		}
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		foreach (StoredList list in metadata.Lists)
		{
			lists[list.Name] = new ValidationList(list.Hash, list, list.Comments);
		}
		romScriptLines = null;
		Dictionary<string, string> anchorHashes = new Dictionary<string, string>();
		foreach (StoredMatchedWord word in metadata.MatchedWords)
		{
			if (word.Address + word.Length < Count)
			{
				if (!matchedWords.ContainsKey(word.Name))
				{
					matchedWords.Add(word.Name, new HashSet<int>());
				}
				matchedWords[word.Name].Add(word.Address);
				lock (threadlock)
				{
					int index = BinarySearch(word.Address);
					WordRun newRun = ((index <= 0) ? new WordRun(word.Address, word.Name, word.Length, word.AddOffset, word.MultOffset, word.Note) : new WordRun(word.Address, word.Name, word.Length, word.AddOffset, word.MultOffset, word.Note, runs[index].PointerSources));
					ClearFormat(noChange, word.Address, word.Length);
					ObserveRunWritten(noChange, newRun);
					CompleteCellEdit.UpdateAllWords(this, newRun, noChange, this.ReadMultiByteValue(word.Address, word.Length), alsoUpdateArrays: true);
				}
			}
		}
		foreach (StoredAnchor anchor in metadata.NamedAnchors)
		{
			using (ModelCacheScope.CreateScope(this))
			{
				ApplyAnchor(this, noChange, anchor.Address, "^" + anchor.Name + anchor.Format, allowAnchorOverwrite: true);
				anchorHashes[anchor.Name] = anchor.Hash;
			}
		}
		foreach (StoredUnmappedPointer unmappedPointer in metadata.UnmappedPointers)
		{
			sourceToUnmappedName[unmappedPointer.Address] = unmappedPointer.Name;
			if (!unmappedNameToSources.ContainsKey(unmappedPointer.Name))
			{
				unmappedNameToSources[unmappedPointer.Name] = SortedSpan<int>.None;
			}
			unmappedNameToSources[unmappedPointer.Name] = unmappedNameToSources[unmappedPointer.Name].Add1(unmappedPointer.Address);
			if (GetNextRun(unmappedPointer.Address).Start >= unmappedPointer.Address + 4 && ReadPointer(unmappedPointer.Address) == -134217728)
			{
				ObserveRunWritten(noChange, new PointerRun(unmappedPointer.Address));
			}
		}
		RemoveMatchedWordsThatDoNotMatch(noChange);
		foreach (StoredOffsetPointer offsetPointer in metadata.OffsetPointers)
		{
			if (offsetPointer.Address + 4 < Count)
			{
				OffsetPointerRun newRun2 = new OffsetPointerRun(offsetPointer.Address, offsetPointer.Offset);
				ClearFormat(noChange, newRun2.Start, newRun2.Length);
				pointerOffsets[offsetPointer.Address] = offsetPointer.Offset;
				ObserveRunWritten(noChange, newRun2);
			}
		}
		foreach (StoredUnmappedConstant unmappedConstant in metadata.UnmappedConstants)
		{
			unmappedConstants.Add(unmappedConstant.Name, unmappedConstant.Value);
		}
		this.LoadMetadataProperties(metadata);
		FillGotoModels(metadata);
		TableGroups.AddRange(metadata.TableGroups);
		metadataLayout = (metadata.DescribesExpansionLayout ? "expansion" : metadata.MetadataLayout);
		Dictionary<string, string> renamedByUpgrade = new Dictionary<string, string>();
		bool ranUpdate = false;
		if (!metadata.IsEmpty && singletons?.MetadataInfo != null && StoredMetadata.NeedVersionUpdate(metadata.Version, singletons.MetadataInfo.VersionNumber))
		{
			string gameCode = this.GetGameCode();
			if (singletons.GameReferenceTables != null && gameCode.Length >= 4 && singletons.GameReferenceTables.TryGetValue(gameCode, out GameReferenceTables tables))
			{
				List<StoredMetadata> metadatas = BaseModel.GetDefaultMetadatas(gameCode.Substring(0, 4), gameCode).ToList();
				string keepReason = metadata.ReasonToKeepAsIs(metadatas);
				if (keepReason == null)
				{
					lock (threadlock)
					{
						UpdateRuns(tables, metadatas, metadata, renamedByUpgrade);
					}
					ranUpdate = true;
					RanMetadataUpgrade = true;
				}
				else
				{
					LoadingMessages.Add($"Metadata: this TOML was saved by HMA {metadata.Version ?? "(no version)"}. It was kept as it is (no vanilla {gameCode} metadata upgrade), because {keepReason}.");
				}
			}
		}
		if (!ranUpdate)
		{
			foreach (StoredAnchor anchor2 in metadata.NamedAnchors)
			{
				if (!addressForAnchor.ContainsKey(anchor2.Name))
				{
					ApplyAnchor(this, noChange, anchor2.Address, "^" + anchor2.Name + anchor2.Format, allowAnchorOverwrite: true);
				}
			}
		}
		ReportStoredAnchorsThatDidNotLoad(metadata, renamedByUpgrade);
		ReportStaleVoicegroupAnchors(metadata);
		_ = GetType() == typeof(PokemonModel);
	}

	private void RemoveMatchedWordsThatDoNotMatch(ModelDelta token)
	{
		foreach (string key in matchedWords.Keys.ToList())
		{
			bool allMatch = true;
			List<int> addresses = matchedWords[key].ToList();
			foreach (int address in addresses)
			{
				if (!(GetNextRun(address) is WordRun run))
				{
					allMatch = false;
					break;
				}
				if (address != addresses[0])
				{
					int virtualTargetValue = ((WordRun)GetNextRun(addresses[0])).Read(this);
					if (run.Read(this) != virtualTargetValue)
					{
						allMatch = false;
						break;
					}
				}
			}
			if (allMatch)
			{
				continue;
			}
			if ((GetNextRun(addresses[0]) as WordRun)?.SourceArrayName == null)
			{
				_ = $"Constant at {addresses[0]:X2}";
			}
			foreach (int address2 in addresses)
			{
				ClearFormat(token, address2, 1);
			}
		}
	}

	/// <summary>
	/// Removes the TableGroups that the vanilla upgrade replaces: a group is only replaced when the user never edited it (its hash matches),
	/// the new default metadata has a group with the same name, and that new group keeps every table of the old one (it only adds).
	/// Groups the TOML defines itself (or that the user edited) always stay.
	/// </summary>
	private void ClearNoEditTableGroups(IEnumerable<StoredMetadata> metadatas)
	{
		List<TableGroup> defaultGroups = metadatas.SelectMany((StoredMetadata md) => md.TableGroups).ToList();
		new List<TableGroup>(TableGroups.Where((TableGroup group) => group.HashMatches && defaultGroups.Any((TableGroup defaultGroup) => defaultGroup.GroupName == group.GroupName && group.Tables.All(defaultGroup.Tables.Contains)))).ForEach((TableGroup group) =>
		{
			TableGroups.Remove(group);
		});
	}

	/// <summary>
	/// The vanilla "upgrade to the newest HMA metadata" step. It adds what is missing and refreshes vanilla content the user never changed,
	/// but it never removes or replaces anything the TOML defines on its own:
	/// - anchors with a name vanilla doesn't have, vanilla anchors at another address (repointed) or with an edited format keep their name, place and format,
	/// - a table is never made shorter, a list never loses entries, table groups are only replaced by a default group that keeps all their tables,
	/// - the TOML's free space settings are kept.
	/// </summary>
	private void UpdateRuns(GameReferenceTables referenceTables, IReadOnlyList<StoredMetadata> metadatas, StoredMetadata stored, IDictionary<string, string> renamedByUpgrade)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		Dictionary<string, string> anchorHashes = new Dictionary<string, string>();
		foreach (StoredAnchor anchor in stored.NamedAnchors)
		{
			anchorHashes[anchor.Name] = anchor.Hash;
		}
		Dictionary<string, int> vanillaAddresses = new Dictionary<string, int>();
		foreach (StoredAnchor anchor2 in metadatas.SelectMany((StoredMetadata md) => md.NamedAnchors))
		{
			vanillaAddresses[anchor2.Name] = anchor2.Address;
		}
		HashSet<string> referenceNames = new HashSet<string>(referenceTables.Select((ReferenceTable referenceTable) => referenceTable.Name));
		Dictionary<string, StoredAnchor> protectedAnchors = new Dictionary<string, StoredAnchor>();
		foreach (StoredAnchor anchor3 in stored.NamedAnchors)
		{
			if (IsUserAnchor(anchor3, vanillaAddresses, referenceNames))
			{
				protectedAnchors[anchor3.Name] = anchor3;
			}
		}
		ClearNoEditTableGroups(metadatas);
		if (singletons.GameReferenceConstants != null && singletons.GameReferenceConstants.TryGetValue(this.GetGameCode(), out GameReferenceConstants referenceConstants))
		{
			StoredMetadata metadata = HardcodeTablesModel.DecodeConstantsFromReference(this, singletons.MetadataInfo, new StoredMetadata(new string[0]), referenceConstants);
			this.LoadMetadata(WithoutSettings(metadata));
		}
		foreach (StoredMetadata metadata2 in metadatas)
		{
			List<StoredAnchor> anchors = metadata2.NamedAnchors.Where((StoredAnchor storedAnchor) =>
			{
				if (protectedAnchors.ContainsKey(storedAnchor.Name))
				{
					return false;
				}
				if (IsProtectedAt(storedAnchor.Address))
				{
					return false;
				}
				IFormattedRun nextRun = GetNextRun(storedAnchor.Address);
				return (nextRun.Start >= storedAnchor.Address || nextRun.Start + nextRun.Length <= storedAnchor.Address || !IsProtectedAt(nextRun.Start)) && !WouldShortenTable(nextRun, storedAnchor.Name, storedAnchor.Format, storedAnchor.Address);
			}).ToList();
			List<StoredList> lists = metadata2.Lists.Where((StoredList list) => !TryGetList(list.Name, out ValidationList list2) || list2.Count <= list.Count).ToList();
			this.LoadMetadata(WithoutSettings(new StoredMetadata(anchors, metadata2.UnmappedPointers, metadata2.MatchedWords, metadata2.OffsetPointers, lists, metadata2.UnmappedConstants, metadata2.GotoShortcuts, metadata2.TableGroups)));
		}
		HashSet<int> changedLocations = new HashSet<int>();
		bool isCFRU = HardcodeTablesModel.GetIsCFRU(this);
		foreach (ReferenceTable reference in referenceTables)
		{
			if (reference.Address + 4 > Count || (isCFRU && HardcodeTablesModel.CfruIgnoreTables.Contains(reference.Name)))
			{
				continue;
			}
			int destination = base.ReadPointer(reference.Address) - reference.Offset;
			if (!anchorForAddress.ContainsKey(destination) && !addressForAnchor.ContainsKey(reference.Name))
			{
				if (!protectedAnchors.ContainsKey(reference.Name))
				{
					IFormattedRun containing = GetNextRun(destination);
					if (containing.Start >= destination || containing.Start + containing.Length <= destination || !IsProtectedAt(containing.Start))
					{
						ApplyAnchor(this, noChange, destination, "^" + reference.Name + reference.Format, allowAnchorOverwrite: true);
						changedLocations.Add(destination);
					}
				}
			}
			else
			{
				if (!anchorForAddress.TryGetValue(destination, out string anchor4) || protectedAnchors.ContainsKey(anchor4))
				{
					continue;
				}
				IFormattedRun existingRun = GetNextRun(destination);
				if (anchor4 == reference.Name && existingRun.Start == destination && existingRun.FormatString == reference.Format)
				{
					continue;
				}
				string formatHash = StoredList.GenerateHash(new string[1] { existingRun.FormatString });
				string formatWithoutLengthHash = StoredList.GenerateHash(new string[1] { WithoutLength(existingRun.FormatString) });
				if (!anchorHashes.TryGetValue(anchor4, out var previousReferenceHash))
				{
					previousReferenceHash = string.Empty;
				}
				if ((!string.IsNullOrEmpty(previousReferenceHash) && previousReferenceHash != formatHash && previousReferenceHash != formatWithoutLengthHash) || TryParseFormat(this, reference.Name, reference.Format, destination, out IFormattedRun replacementRun).HasError || DoNotChangeFormatOnUpdate(existingRun.FormatString) || (existingRun.Start == destination && existingRun is ITableRun oldTable && replacementRun is ITableRun newTable && newTable.ElementCount < oldTable.ElementCount))
				{
					continue;
				}
				if (anchor4 != reference.Name)
				{
					renamedByUpgrade[anchor4] = reference.Name;
				}
				anchorForAddress[destination] = reference.Name;
				addressForAnchor.Remove(anchor4);
				addressForAnchor[reference.Name] = destination;
				bool newLengthReasonable = existingRun.Length <= replacementRun.Length || AllowShorterLength(reference.Name);
				if (((existingRun.Start == replacementRun.Start) & newLengthReasonable) && existingRun.FormatString != replacementRun.FormatString)
				{
					ObserveAnchorWritten(noChange, reference.Name, replacementRun);
					changedLocations.Add(destination);
				}
				for (int i = 0; i < runs.Count; i++)
				{
					if (runs[i] is ArrayRun array)
					{
						string parentName = array.LengthFromAnchor;
						if (!anchorForAddress.TryGetValue(array.Start, out string childTableName))
						{
							childTableName = null;
						}
						if (parentName == anchor4)
						{
							string lengthModifier = array.FormatString.Split(parentName).Last();
							string newLengthToken = reference.Name + array.LengthFromAnchor.Substring(parentName.Length);
							int arrayClose = array.FormatString.LastIndexOf(']');
							string newFormat = array.FormatString.Substring(0, arrayClose + 1);
							ArrayRun.TryParse(this, newFormat + newLengthToken + lengthModifier, array.Start, array.PointerSources, out ITableRun newRun);
							ClearFormat(noChange, newRun.Start, newRun.Length);
							if (childTableName == null)
							{
								ObserveRunWritten(noChange, newRun);
							}
							else
							{
								ObserveAnchorWritten(noChange, childTableName, newRun);
							}
							i = BinarySearch(newRun.Start);
						}
						if (parentName == reference.Name)
						{
							ArrayRun.TryParse(this, array.FormatString, array.Start, array.PointerSources, out ITableRun newRun2);
							ClearFormat(noChange, newRun2.Start, newRun2.Length);
							if (childTableName == null)
							{
								ObserveRunWritten(noChange, newRun2);
							}
							else
							{
								ObserveAnchorWritten(noChange, childTableName, newRun2);
							}
							i = BinarySearch(newRun2.Start);
						}
					}
					if (changedLocations.Contains(runs[i].Start))
					{
						continue;
					}
					ITableRun table = runs[i] as ITableRun;
					if (table != null)
					{
						for (int j = 0; j < table.ElementContent.Count; j++)
						{
							if (table.ElementContent[j] is ArrayRunEnumSegment enumSegment && enumSegment.EnumName == anchor4)
							{
								List<ArrayRunElementSegment> segments = table.ElementContent.ToList();
								segments[j] = new ArrayRunEnumSegment(enumSegment.Name, enumSegment.Length, reference.Name);
								table = table.Duplicate(table.Start, table.PointerSources, segments);
								runs[i] = table;
							}
							else if (table.ElementContent[j] is ArrayRunBitArraySegment bitSegment && bitSegment.SourceArrayName == anchor4)
							{
								List<ArrayRunElementSegment> segments2 = table.ElementContent.ToList();
								segments2[j] = new ArrayRunBitArraySegment(bitSegment.Name, bitSegment.Length, reference.Name);
								table = table.Duplicate(table.Start, table.PointerSources, segments2);
								runs[i] = table;
							}
						}
					}
					if (runs[i] is ITilemapRun { Format: var format } tilemap)
					{
						if (format.MatchingTileset != anchor4)
						{
							continue;
						}
						ITilemapRun tilemap2 = tilemap.Duplicate(new TilemapFormat(format.BitsPerPixel, format.TileWidth, format.TileHeight, reference.Name, format.TilesetTableMember, format.AllowLengthErrors));
						runs[i] = tilemap2;
					}
					if (runs[i] is ISpriteRun sprite)
					{
						if (sprite is LzTilemapRun)
						{
							continue;
						}
						SpriteFormat format2 = sprite.SpriteFormat;
						if (format2.PaletteHint != anchor4)
						{
							continue;
						}
						ISpriteRun sprite2 = sprite.Duplicate(new SpriteFormat(format2.BitsPerPixel, format2.TileWidth, format2.TileHeight, reference.Name, format2.AllowLengthErrors));
						runs[i] = sprite2;
					}
					if (runs[i] is IStreamRun streamRun && streamRun.DependsOn(reference.Name))
					{
						IFormattedRun newRun3 = streamRun.Duplicate(streamRun.Start, streamRun.PointerSources);
						if (anchorForAddress.TryGetValue(streamRun.Start, out string anchorName))
						{
							ClearFormat(noChange, newRun3.Start, newRun3.Length);
							ObserveAnchorWritten(noChange, anchorName, newRun3);
						}
						else
						{
							ClearFormat(noChange, newRun3.Start, newRun3.Length);
							ObserveRunWritten(noChange, newRun3);
						}
					}
				}
			}
		}
		foreach (StoredAnchor anchor5 in protectedAnchors.Values)
		{
			if ((!addressForAnchor.TryGetValue(anchor5.Name, out var address) || address != anchor5.Address) && !ApplyAnchor(this, noChange, anchor5.Address, "^" + anchor5.Name + anchor5.Format, allowAnchorOverwrite: true).HasError)
			{
				LoadingMessages.Add($"Metadata upgrade: kept the TOML's '{anchor5.Name}' at {anchor5.Address:X6} instead of the vanilla version.");
			}
		}
		bool IsProtectedAt(int key)
		{
			if (anchorForAddress.TryGetValue(key, out string name))
			{
				return protectedAnchors.ContainsKey(name);
			}
			return false;
		}
	}

	/// <summary>
	/// A TOML anchor belongs to the user (and the vanilla upgrade must leave it alone) when vanilla doesn't know its name,
	/// when vanilla has it at another address (the user repointed it), or when its format differs from the vanilla format it was saved with.
	/// </summary>
	private static bool IsUserAnchor(StoredAnchor anchor, IReadOnlyDictionary<string, int> vanillaAddresses, ISet<string> referenceNames)
	{
		bool isDefault = vanillaAddresses.TryGetValue(anchor.Name, out var vanillaAddress);
		bool isReference = referenceNames.Contains(anchor.Name);
		if (!isDefault && !isReference)
		{
			return true;
		}
		if (isDefault && !isReference && vanillaAddress != anchor.Address)
		{
			return true;
		}
		if (isReference && !string.IsNullOrEmpty(anchor.Hash) && anchor.Format != null)
		{
			string formatHash = StoredList.GenerateHash(new string[1] { anchor.Format });
			string formatWithoutLengthHash = StoredList.GenerateHash(new string[1] { WithoutLength(anchor.Format) });
			if (anchor.Hash != formatHash && anchor.Hash != formatWithoutLengthHash)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>True if writing this format at this address would leave a shorter table than the one that is there now.</summary>
	private bool WouldShortenTable(IFormattedRun existing, string name, string format, int address)
	{
		if (existing.Start != address || !(existing is ITableRun oldTable))
		{
			return false;
		}
		if (format == null || TryParseFormat(this, name, format, address, out IFormattedRun newRun).HasError)
		{
			return false;
		}
		if (newRun is ITableRun newTable)
		{
			return newTable.ElementCount < oldTable.ElementCount;
		}
		return false;
	}

	/// <summary>The same metadata without free space / export settings, so loading it doesn't change the TOML's settings.</summary>
	private static StoredMetadata WithoutSettings(StoredMetadata metadata)
	{
		return new StoredMetadata(metadata.NamedAnchors, metadata.UnmappedPointers, metadata.MatchedWords, metadata.OffsetPointers, metadata.Lists, metadata.UnmappedConstants, metadata.GotoShortcuts, metadata.TableGroups, null, new StoredMetadataFields
		{
			FreeSpaceSearch = -1,
			FreeSpaceBuffer = -1,
			NextExportID = 0,
			ShowRawIVByteForTrainer = metadata.ShowRawIVByteForTrainer,
			MetadataLayout = metadata.MetadataLayout
		});
	}

	/// <summary>
	/// Guard rail: every named anchor the TOML defines should exist after loading (or have been renamed by the vanilla upgrade).
	/// The ones that don't are written to the Logs tab instead of disappearing silently.
	/// </summary>
	private void ReportStoredAnchorsThatDidNotLoad(StoredMetadata metadata, IReadOnlyDictionary<string, string> renamedByUpgrade)
	{
		foreach (StoredAnchor anchor in metadata.NamedAnchors)
		{
			string newName;
			if (addressForAnchor.TryGetValue(anchor.Name, out var loadedAddress))
			{
				if (!string.IsNullOrEmpty(anchor.Format) && loadedAddress == anchor.Address && GetNextRun(loadedAddress) is NoInfoRun)
				{
					LoadingMessages.Add($"Metadata: the TOML's anchor '{anchor.Name}' at {anchor.Address:X6} was loaded without its format (the data there doesn't match it). Format: {anchor.Format}");
				}
			}
			else if (!renamedByUpgrade.TryGetValue(anchor.Name, out newName) || !addressForAnchor.ContainsKey(newName))
			{
				MissingStoredAnchors.Add(anchor);
				string what = (anchorForAddress.TryGetValue(anchor.Address, out string other) ? ("the address holds '" + other + "'") : "the data there doesn't match its format");
				LoadingMessages.Add($"Metadata: the TOML's anchor '{anchor.Name}' at {anchor.Address:X6} could not be loaded ({what}). It is not available until the TOML is fixed. Format: {anchor.Format}");
			}
		}
	}

	/// <summary>
	/// Guard rail for a toml that is older than the ROM (a CUBE whose All-Instruments bank was removed moves every address behind it): a voicegroup anchor of the TOML whose data
	/// is not instruments any more is written to the Logs tab. The anchor is kept as it is (nothing is changed or written), but the Sound tab does not use it as a voicegroup.
	/// </summary>
	private void ReportStaleVoicegroupAnchors(StoredMetadata metadata)
	{
		List<string> stale = new List<string>();
		foreach (StoredAnchor anchor in metadata.NamedAnchors)
		{
			if (VoicegroupCatalog.IsVoicegroupAnchor(anchor.Name, out string _) && addressForAnchor.TryGetValue(anchor.Name, out var address) && address == anchor.Address && VoicegroupCatalog.IsDeclaredVoicegroupWithoutInstruments(this, address))
			{
				stale.Add(anchor.Name + " at " + address.ToString("X6"));
			}
		}
		if (stale.Count != 0)
		{
			LoadingMessages.Add($"Metadata: {stale.Count} voicegroup anchor(s) of the TOML hold data that is not instruments (the TOML is probably older than this ROM, for example {string.Join(", ", stale.Take(3))}). The Sound tab ignores them; nothing was changed.");
		}
	}

	private static string WithoutLength(string format)
	{
		int index = format.LastIndexOf("]");
		if (index == -1)
		{
			return format;
		}
		return format.Substring(0, index + 1);
	}

	/// <summary>
	/// Finds pointers based on Heuristics.
	/// This is definitely wrong, but it's pretty good.
	/// </summary>
	private void SearchForPointers(Dictionary<int, SortedSpan<int>> pointersForDestination, SortedList<int, int> destinationForSource)
	{
		for (int i = 0; i < RawData.Length - 3; i += 4)
		{
			if ((RawData[i + 3] != 8 && RawData[i + 3] != 9) || RawData[i] % 4 != 0)
			{
				continue;
			}
			int source = i;
			int destination = ReadPointer(i);
			if (destination >= RawData.Length || destination < EarliestAllowedAnchor)
			{
				continue;
			}
			bool pointsToManyFF = true;
			for (int j = 0; ((j < 4) & pointsToManyFF) && destination + j < RawData.Length; j++)
			{
				pointsToManyFF = RawData[destination + j] == byte.MaxValue;
			}
			if (!pointsToManyFF)
			{
				if (!pointersForDestination.ContainsKey(destination))
				{
					pointersForDestination[destination] = SortedSpan<int>.None;
				}
				pointersForDestination[destination] = pointersForDestination[destination].Add1(source);
				destinationForSource.Add(source, destination);
			}
		}
	}

	private void WritePointerRuns(Dictionary<int, SortedSpan<int>> pointersForDestination, SortedList<int, int> destinationForSource)
	{
		IEnumerator<int> destinations = pointersForDestination.Keys.OrderBy((int i) => i).GetEnumerator();
		IEnumerator<int> sources = destinationForSource.Keys.GetEnumerator();
		bool moreDestinations = destinations.MoveNext();
		bool moreSources = sources.MoveNext();
		lock (threadlock)
		{
			while (moreDestinations & moreSources)
			{
				if (destinations.Current < sources.Current)
				{
					runs.Add(new NoInfoRun(destinations.Current, pointersForDestination[destinations.Current]));
					moreDestinations = destinations.MoveNext();
				}
				else if (sources.Current < destinations.Current)
				{
					runs.Add(new PointerRun(sources.Current));
					moreSources = sources.MoveNext();
				}
				else
				{
					runs.Add(new PointerRun(sources.Current, pointersForDestination[destinations.Current]));
					moreDestinations = destinations.MoveNext();
					moreSources = sources.MoveNext();
				}
			}
			while (moreDestinations)
			{
				runs.Add(new NoInfoRun(destinations.Current, pointersForDestination[destinations.Current]));
				moreDestinations = destinations.MoveNext();
			}
			while (moreSources)
			{
				runs.Add(new PointerRun(sources.Current));
				moreSources = sources.MoveNext();
			}
		}
	}

	private void WriteSpriteRuns(Dictionary<int, SortedSpan<int>> pointersForDestination)
	{
		NoDataChangeDeltaModel noDataChange = new NoDataChangeDeltaModel();
		foreach (int destination in pointersForDestination.Keys.OrderBy((int i) => i))
		{
			lock (threadlock)
			{
				if (!(GetNextRun(destination) is NoInfoRun))
				{
					continue;
				}
				LZRun protoRun = new LZRun(this, destination);
				if (protoRun.Length >= 5 && !protoRun.IsSmol && protoRun.DecompressedLength >= 32 && protoRun.DecompressedLength % 32 == 0 && GetNextRun(destination + 1).Start >= destination + protoRun.Length)
				{
					if (protoRun.DecompressedLength == 32)
					{
						ObserveRunWritten(noDataChange, new LzPaletteRun(new PaletteFormat(4, 1), this, destination, pointersForDestination[destination]));
						continue;
					}
					int sqrt = (int)Math.Sqrt(protoRun.DecompressedLength / 32);
					SpriteFormat spriteFormat = new SpriteFormat(4, sqrt, sqrt, null);
					ObserveRunWritten(noDataChange, new LzSpriteRun(spriteFormat, this, destination, pointersForDestination[destination]));
				}
			}
		}
	}

	private void WriteStringRuns(Dictionary<int, SortedSpan<int>> pointersForDestination)
	{
		NoDataChangeDeltaModel noDataChange = new NoDataChangeDeltaModel();
		foreach (int destination in pointersForDestination.Keys.OrderBy((int i) => i).ToList())
		{
			int length = PCSString.ReadString(RawData, destination, allowCharacterRepeates: false);
			if (length < 2)
			{
				continue;
			}
			lock (threadlock)
			{
				if (GetNextRun(destination + 1).Start >= destination + length)
				{
					ObserveRunWritten(noDataChange, new PCSRun(this, destination, length, pointersForDestination[destination]));
				}
			}
		}
	}

	[Conditional("DEBUG")]
	public void ResolveConflicts()
	{
		lock (threadlock)
		{
			for (int i = 0; i < runs.Count; i++)
			{
				string pointerSourceName = (anchorForAddress.TryGetValue(runs[i].Start, out pointerSourceName) ? (" (" + pointerSourceName + ")") : string.Empty);
				if (runs[i] is PointerRun pointerRun)
				{
					int destination = ReadPointer(pointerRun.Start);
					IFormattedRun run = GetNextRun(destination);
					if (destination >= 0 && destination < Count)
					{
						if (run is ArrayRun { SupportsInnerPointers: not false } arrayRun1)
						{
							ArrayOffset offsets = arrayRun1.ConvertByteOffsetToArrayOffset(destination);
							if (offsets.SegmentOffset == 0)
							{
								_ = offsets.SegmentIndex;
							}
							if (offsets.ElementIndex != 0)
							{
							}
						}
						else if (run.Start >= destination && run.Start <= destination)
						{
							_ = NoInfoRun.NullRun;
						}
					}
				}
				_ = runs[i] is TrainerPokemonTeamRun;
				if (runs[i] is NoInfoRun || runs[i] is PointerRun)
				{
					anchorForAddress.ContainsKey(runs[i].Start);
				}
				if (runs[i].PointerSources != null)
				{
					foreach (int source in runs[i].PointerSources)
					{
						IFormattedRun run2 = GetNextRun(source);
						if (!(run2 is PointerRun) && run2 is ITableRun)
						{
							ReadPointer(source);
						}
					}
				}
				if (runs[i] is ArrayRun { SupportsInnerPointers: not false } arrayRun2)
				{
					for (int j = 0; j < arrayRun2.ElementCount; j++)
					{
						foreach (int source2 in arrayRun2.PointerSourcesForInnerElements[j])
						{
							IFormattedRun run3 = GetNextRun(source2);
							if (!(run3 is PointerRun))
							{
								_ = run3 is ITableRun;
							}
						}
					}
				}
				if (runs[i] is ITableRun tableRun)
				{
					int elementOffset = 0;
					foreach (ArrayRunElementSegment segment in tableRun.ElementContent)
					{
						if (segment.Type != ElementContentType.Pointer)
						{
							elementOffset += segment.Length;
							continue;
						}
						for (int k = 0; k < tableRun.ElementCount; k++)
						{
							int start = tableRun.Start + elementOffset + tableRun.ElementLength * k;
							int destination2 = ReadPointer(start);
							IFormattedRun run4 = GetNextRun(destination2);
							if (destination2 < 0 || destination2 >= Count)
							{
								continue;
							}
							if (run4 is ArrayRun { SupportsInnerPointers: not false } arrayRun3)
							{
								ArrayOffset offsets2 = arrayRun3.ConvertByteOffsetToArrayOffset(destination2);
								if (offsets2.SegmentOffset == 0 && offsets2.SegmentIndex == 0 && offsets2.ElementIndex != 0)
								{
								}
							}
							else if ((!(run4 is ITableRun) || run4.Start >= destination2) && run4.Start == destination2)
							{
								_ = run4.PointerSources;
							}
						}
						elementOffset += segment.Length;
					}
				}
				if (i != runs.Count - 1 && runs[i].Start + runs[i].Length > runs[i + 1].Start)
				{
					runs[i].Start.ToString("X6");
					runs[i + 1].Start.ToString("X6");
				}
			}
			NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
			foreach (ArrayRun array in Arrays)
			{
				if (string.IsNullOrEmpty(array.LengthFromAnchor))
				{
					continue;
				}
				string parentName = array.LengthFromAnchor;
				GetAnchorFromAddress(-1, array.Start);
				if (matchedWords.TryGetValue(parentName, out ISet<int> set))
				{
					foreach (int wordAddress in set)
					{
						if (GetNextRun(wordAddress) is WordRun word)
						{
							_ = (this.ReadMultiByteValue(word.Start, word.Length) - word.ValueOffset) / word.MultOffset;
						}
					}
				}
				if (GetNextRun(GetAddressFromAnchor(token, -1, array.LengthFromAnchor)) is ITableRun parent && array.ParentOffset.BeginningMargin + array.ParentOffset.EndMargin + parent.ElementCount > 0)
				{
					_ = parent.ElementCount;
					_ = array.ParentOffset.BeginningMargin;
					_ = array.ParentOffset.EndMargin;
				}
			}
		}
	}

	private bool DoNotChangeFormatOnUpdate(string format)
	{
		if (format.Contains("[effect:") && format.Contains(" pp. "))
		{
			return true;
		}
		if (format.Contains(" level:]!FFFFFFFF>]"))
		{
			return true;
		}
		return false;
	}

	private bool AllowShorterLength(string name)
	{
		if (this.IsEmerald())
		{
			return name == "graphics.overworld.sprites";
		}
		return false;
	}

	private void FillGotoModels(StoredMetadata metadata)
	{
		IList<GotoShortcutModel> shortcuts = (IList<GotoShortcutModel>)GotoShortcuts;
		foreach (StoredGotoShortcut shortcut in metadata.GotoShortcuts)
		{
			if (!shortcuts.Any((GotoShortcutModel s) => s.DisplayText == shortcut.Display))
			{
				shortcuts.Add(new GotoShortcutModel(shortcut.Image, shortcut.Anchor, shortcut.Display));
			}
		}
	}

	public static ErrorInfo ApplyAnchor(IDataModel model, ModelDelta changeToken, int dataIndex, string text)
	{
		return ApplyAnchor(model, changeToken, dataIndex, text, allowAnchorOverwrite: false);
	}

	public static ErrorInfo ApplyAnchor(IDataModel model, ModelDelta changeToken, int dataIndex, string text, bool allowAnchorOverwrite)
	{
		(string, string) tuple = SplitNameAndFormat(text);
		string name = tuple.Item1;
		string format = tuple.Item2;
		ErrorInfo errorInfo = TryParseFormat(model, name, format, dataIndex, out IFormattedRun runToWrite);
		if (errorInfo.HasError)
		{
			return errorInfo;
		}
		errorInfo = ValidateAnchorNameAndFormat(model, runToWrite, name, format, dataIndex, allowAnchorOverwrite);
		if (!errorInfo.HasError)
		{
			errorInfo = UniquifyName(model, dataIndex, ref name);
			if (runToWrite.ContainsOnlyPointerToSelf())
			{
				errorInfo = new ErrorInfo($"{name} could not be added at {dataIndex:X6} because no pointers were found.", isWarningLevel: true);
			}
			else
			{
				model.ObserveAnchorWritten(changeToken, name, runToWrite);
			}
		}
		return errorInfo;
	}

	public static ErrorInfo UniquifyName(IDataModel model, int desiredAddressForName, ref string name)
	{
		int address = model.GetAddressFromAnchor(null, -1, name);
		if (address == -134217728 || address == desiredAddressForName)
		{
			return ErrorInfo.NoError;
		}
		ErrorInfo info = new ErrorInfo("Chosen name was in use. The new anchor has been renamed to avoid collisions.", isWarningLevel: true);
		if (!name.Contains("_copy"))
		{
			name += "_copy1";
			UniquifyName(model, desiredAddressForName, ref name);
			return info;
		}
		if (char.IsDigit(name[name.Length - 1]))
		{
			int digit = 0;
			string number = "";
			int i = name.Length - 1;
			while (i >= 0 && char.IsDigit(name[i]))
			{
				number = name[i] + number;
				i--;
			}
			digit = Convert.ToInt32(number);
			name = name.Replace(number, digit.ToString());
			name = name.Remove(name.IndexOf(digit.ToString()));
			name += $"{digit + 1}";
			UniquifyName(model, desiredAddressForName, ref name);
			return info;
		}
		name += "_copy1";
		UniquifyName(model, desiredAddressForName, ref name);
		return info;
	}

	public static bool SpanContainsAnchor(IDataModel model, int start, int length)
	{
		IFormattedRun run = model.GetNextRun(start + 1);
		if (run.Start <= start)
		{
			length -= run.Length + run.Start - start;
			start = run.Start + run.Length;
			run = model.GetNextRun(start);
		}
		length -= run.Start - start;
		start = run.Start;
		while (length > 0)
		{
			if (run.PointerSources.Count > 0)
			{
				return true;
			}
			if (!string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, run.Start)))
			{
				return true;
			}
			run = model.GetNextRun(run.Start + run.Length);
			length -= run.Start - start;
			start = run.Start;
		}
		return false;
	}

	public override IReadOnlyList<int> GetMatchedWords(string name)
	{
		if (matchedWords.TryGetValue(name, out ISet<int> list))
		{
			return list.ToList();
		}
		return new int[0];
	}

	public override SortedSpan<int> GetUnmappedSourcesToAnchor(string anchor)
	{
		if (!unmappedNameToSources.TryGetValue(anchor, out SortedSpan<int> list))
		{
			return SortedSpan<int>.None;
		}
		return list;
	}

	public override void SetUnmappedConstant(ModelDelta changeToken, string name, int value)
	{
		unmappedConstants[name.ToLower()] = value;
		changeToken.AddUnmappedConstant(name.ToLower(), value);
	}

	public override bool TryGetUnmappedConstant(string name, out int value)
	{
		return unmappedConstants.TryGetValue(name.ToLower(), out value);
	}

	public override int GetAddressFromAnchor(ModelDelta changeToken, int requestSource, string anchor)
	{
		string[] nameparts = anchor.Split('/');
		anchor = nameparts.First();
		if (addressForAnchor.TryGetValueCaseInsensitive(anchor, out var address))
		{
			nameparts = nameparts.Skip(1).ToArray();
			if (nameparts.Length != 0)
			{
				return GetAddressFromAnchor(address, nameparts);
			}
			return address;
		}
		if (anchor.Contains("~"))
		{
			string[] constantParts = anchor.Split('~');
			if (constantParts.Length == 2 && int.TryParse(constantParts[1], out var constantIndex) && matchedWords.TryGetValue(constantParts[0], out ISet<int> constantAddresses) && constantAddresses.Count >= constantIndex && constantIndex > 0)
			{
				return constantAddresses.OrderBy((int i) => i).ToList()[constantIndex - 1];
			}
		}
		if (requestSource < 0)
		{
			return -134217728;
		}
		if (anchor.ToLower() == "null")
		{
			return -134217728;
		}
		if (!unmappedNameToSources.ContainsKey(anchor))
		{
			unmappedNameToSources[anchor] = SortedSpan<int>.None;
		}
		unmappedNameToSources[anchor] = unmappedNameToSources[anchor].Add1(requestSource);
		sourceToUnmappedName[requestSource] = anchor;
		changeToken.AddUnmappedPointer(requestSource, anchor);
		return -134217728;
	}

	private int GetAddressFromAnchor(int startingAddress, string[] nameparts)
	{
		IFormattedRun run = GetNextRun(startingAddress);
		if (nameparts[0] == string.Empty)
		{
			return run.Start;
		}
		if (!(run is ITableRun array))
		{
			return -134217728;
		}
		if (nameparts.Length < 1)
		{
			return -134217728;
		}
		if (!int.TryParse(nameparts[0], out var index) && !ArrayRunEnumSegment.TryMatch(nameparts[0], array.ElementNames, out index))
		{
			return -134217728;
		}
		int elementStart = array.Start + array.ElementLength * index;
		if (nameparts.Length == 1)
		{
			return elementStart;
		}
		int segmentOffset = 0;
		foreach (ArrayRunElementSegment segment in array.ElementContent)
		{
			if (segment.Name.ToLower() == nameparts[1].ToLower())
			{
				int segmentStart = elementStart + segmentOffset;
				if (nameparts.Length > 2 && segment.Type == ElementContentType.Pointer)
				{
					return GetAddressFromAnchor(ReadPointer(segmentStart), nameparts.Skip(2).ToArray());
				}
				return segmentStart;
			}
			segmentOffset += segment.Length;
		}
		return -134217728;
	}

	/// <summary>
	/// If no anchor is found, return string.Empty.
	/// Never returns null.
	/// </summary>
	public override string GetAnchorFromAddress(int requestSource, int address)
	{
		if (anchorForAddress.TryGetValue(address, out string anchor))
		{
			return anchor;
		}
		if (sourceToUnmappedName.TryGetValue(requestSource, out anchor))
		{
			return anchor;
		}
		if (address == -134217728)
		{
			return "null";
		}
		IFormattedRun containingRun = GetNextRun(address);
		if (containingRun.Start < address && containingRun is ArrayRun array)
		{
			string arrayName = GetAnchorFromAddress(-1, array.Start);
			int arrayIndex = (address - array.Start) / array.ElementLength;
			if ((address - array.Start) % array.ElementLength == 0)
			{
				return $"{arrayName}{'/'}{arrayIndex}";
			}
		}
		return string.Empty;
	}

	/// <summary>
	/// Allow clients to do arbitrary operations that need the threadlock early.
	/// </summary>
	public void ThreadlockRuns(Action action)
	{
		lock (threadlock)
		{
			action();
		}
	}

	public override IFormattedRun GetNextRun(int dataIndex)
	{
		if (dataIndex == -134217728)
		{
			return NoInfoRun.NullRun;
		}
		lock (threadlock)
		{
			int index = GetIndexForNextRun(dataIndex);
			if (index >= runs.Count)
			{
				return NoInfoRun.NullRun;
			}
			return runs[index];
		}
	}

	/// <summary>
	/// Only call this version if we're in a situation where we know the collection can't be changed by another thread because we're already in a threadlock scope
	/// </summary>
	private IFormattedRun GetNextRunUnthreaded(int dataIndex)
	{
		if (dataIndex == -134217728)
		{
			return NoInfoRun.NullRun;
		}
		int index = GetIndexForNextRun(dataIndex);
		if (index >= runs.Count)
		{
			return NoInfoRun.NullRun;
		}
		return runs[index];
	}

	private int GetIndexForNextRun(int address)
	{
		int index = BinarySearch(address);
		if (index >= 0)
		{
			return index;
		}
		index = ~index;
		if (index > 0)
		{
			IFormattedRun previous = runs[index - 1];
			if (previous.Start + previous.Length > address)
			{
				index--;
			}
		}
		return index;
	}

	public override IFormattedRun GetNextAnchor(int dataIndex)
	{
		lock (threadlock)
		{
			foreach (IFormattedRun run in RunsStartingFrom(dataIndex))
			{
				if (run.Start >= dataIndex && run.PointerSources != null)
				{
					return run;
				}
			}
		}
		return NoInfoRun.NullRun;
	}

	public override bool TryGetUsefulHeader(int address, out string header)
	{
		header = null;
		IFormattedRun run = GetNextRun(address);
		if (run.Start > address)
		{
			return false;
		}
		lock (threadlock)
		{
			ArrayRun array = run as ArrayRun;
			if (array == null)
			{
				if (run.PointerSources == null || run.PointerSources.Count <= 0 || run.Start != address)
				{
					return false;
				}
				if (!(GetNextRun(run.PointerSources[0]) is ArrayRun parentArray))
				{
					return false;
				}
				array = parentArray;
				int arrayIndex = parentArray.ConvertByteOffsetToArrayOffset(run.PointerSources[0]).ElementIndex;
				address = parentArray.Start + arrayIndex * parentArray.ElementLength;
			}
			if ((address - array.Start) % array.ElementLength != 0)
			{
				return false;
			}
			int index = (address - array.Start) / array.ElementLength;
			IReadOnlyList<string> names = array.ElementNames;
			if (names.Count <= index)
			{
				return false;
			}
			header = names[index];
			return true;
		}
	}

	public override bool IsAtEndOfArray(int dataIndex, out ITableRun arrayRun)
	{
		lock (threadlock)
		{
			int index = BinarySearch(dataIndex);
			if (index >= 0 && runs[index].Length == 0)
			{
				arrayRun = runs[index] as ITableRun;
				return arrayRun != null;
			}
			if (index < 0)
			{
				index = ~index;
			}
			index--;
			if (index < 0)
			{
				arrayRun = null;
				return false;
			}
			arrayRun = runs[index] as ITableRun;
			if (arrayRun is TableStreamRun tStream && tStream.ElementCount * tStream.ElementLength != tStream.Length)
			{
				return false;
			}
			return arrayRun != null && arrayRun.Start + arrayRun.Length == dataIndex;
		}
	}

	public override void ObserveRunWritten(ModelDelta changeToken, IFormattedRun run)
	{
		lock (threadlock)
		{
			if (run is ArrayRun array)
			{
				if (array.SupportsInnerPointers)
				{
					_ = array.ElementCount;
					_ = 0;
				}
				if (anchorForAddress.TryGetValue(run.Start, out string anchorName) && matchedWords.TryGetValue(anchorName, out ISet<int> words) && !(changeToken is NoDataChangeDeltaModel))
				{
					foreach (int address in words)
					{
						WriteValue(changeToken, address, array.ElementCount);
					}
				}
			}
			int index = BinarySearch(run.Start);
			IFormattedRun existingRun = null;
			if (index < 0)
			{
				index = ~index;
				if ((index <= 0 || run.Start >= runs[index - 1].Start + runs[index - 1].Length) && (index >= runs.Count || runs[index].Start >= run.Start + run.Length))
				{
					runs.Insert(index, run);
					changeToken.AddRun(run);
				}
				goto IL_036f;
			}
			existingRun = runs[index];
			changeToken.RemoveRun(existingRun);
			if (existingRun is WordRun oldWord && (!(run is WordRun newWord) || !(newWord.SourceArrayName == oldWord.SourceArrayName)))
			{
				changeToken.RemoveMatchedWord(oldWord.Start, oldWord.SourceArrayName);
				if (matchedWords.TryGetValue(oldWord.SourceArrayName, out ISet<int> oldWords))
				{
					oldWords.Remove(oldWord.Start);
				}
			}
			if (existingRun is PointerRun)
			{
				bool needClearPointerRun = !(run is NoInfoRun) && !(run is PointerRun);
				if (((run as OffsetPointerRun)?.Offset ?? 0) != ((existingRun as OffsetPointerRun)?.Offset ?? 0))
				{
					needClearPointerRun = true;
				}
				if (needClearPointerRun)
				{
					int destination = ReadPointer(existingRun.Start);
					ClearPointer(changeToken, existingRun.Start, destination);
					index = BinarySearch(run.Start);
				}
			}
			run = run.MergeAnchor(existingRun.PointerSources);
			if (run is NoInfoRun)
			{
				run = existingRun.MergeAnchor(run.PointerSources);
			}
			if (existingRun is ITableRun arrayRun1)
			{
				ITableRun tableRun1 = run as ITableRun;
				if (tableRun1 != null)
				{
					if (arrayRun1.ElementLength != tableRun1.ElementLength)
					{
						ModifyAnchorsFromPointerArray(changeToken, arrayRun1, null, arrayRun1.ElementCount, ClearPointerFormat);
					}
					else
					{
						ModifyAnchorsFromPointerArray(changeToken, tableRun1, arrayRun1, arrayRun1.ElementCount, ClearPointerFormat);
						if (!arrayRun1.DataFormatMatches(tableRun1))
						{
							ModifyAnchorsFromPointerArray(changeToken, arrayRun1, null, arrayRun1.ElementCount, (ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, ModelDelta token, int start) =>
							{
								if (!IsPointerCell(tableRun1, start))
								{
									ClearPointerFormat(segment, segments, parentIndex, token, start);
								}
							});
						}
					}
					index = BinarySearch(run.Start);
					goto IL_035f;
				}
			}
			if (existingRun is ITableRun replacedTable && !(run is ITableRun))
			{
				ModifyAnchorsFromPointerArray(changeToken, replacedTable, null, replacedTable.ElementCount, ClearPointerFormat);
				index = BinarySearch(run.Start);
			}
			goto IL_035f;
			IL_036f:
			if (run is WordRun word && word.Start + word.Length <= Count)
			{
				if (!matchedWords.ContainsKey(word.SourceArrayName))
				{
					matchedWords[word.SourceArrayName] = new HashSet<int>();
				}
				matchedWords[word.SourceArrayName].Add(word.Start);
				changeToken.AddMatchedWord(this, word.Start, word.SourceArrayName, word.Length);
				CompleteCellEdit.UpdateAllWords(this, word, changeToken, this.ReadMultiByteValue(word.Start, word.Length), alsoUpdateArrays: true);
			}
			else if (run is OffsetPointerRun offsetPointer)
			{
				pointerOffsets[offsetPointer.Start] = offsetPointer.Offset;
				changeToken.AddOffsetPointer(offsetPointer.Start, offsetPointer.Offset);
			}
			if (run is PointerRun)
			{
				AddPointerToAnchor(null, null, 0, changeToken, run.Start);
			}
			if (run is ITableRun tableRun2)
			{
				ModifyAnchorsFromPointerArray(changeToken, tableRun2, existingRun as ITableRun, tableRun2.ElementCount, AddPointerToAnchor);
			}
			if (run is ArrayRun arrayRun2)
			{
				UpdateDependantArrayLengths(changeToken, arrayRun2);
			}
			if (run is NoInfoRun && run.PointerSources.Count == 0 && !anchorForAddress.ContainsKey(run.Start))
			{
				changeToken.RemoveRun(runs[index]);
				RemoveIndex(index);
			}
			if (run is PointerRun && run.PointerSources != null && run.PointerSources.Count == 0 && !anchorForAddress.ContainsKey(run.Start))
			{
				run = run.Duplicate(run.Start, null);
				changeToken.AddRun(run);
				SetIndex(index, run);
			}
			if (!(existingRun is ArrayRun { SupportsInnerPointers: not false } arrayRun3) || arrayRun3.Length <= run.Length)
			{
				return;
			}
			for (int i = 0; i < arrayRun3.ElementCount; i++)
			{
				if (arrayRun3.ElementLength * i < run.Length)
				{
					continue;
				}
				SortedSpan<int> sources = arrayRun3.PointerSourcesForInnerElements[i];
				foreach (int source in sources)
				{
					if (GetNextRun(source).Start >= source + 4)
					{
						PointerRun pRun = new PointerRun(source);
						runs.Insert(~BinarySearch(source), pRun);
						changeToken.AddRun(pRun);
					}
				}
				ObserveRunWritten(changeToken, new NoInfoRun(arrayRun3.Start + arrayRun3.ElementLength * i, sources));
			}
			return;
			IL_035f:
			SetIndex(index, run);
			changeToken.AddRun(run);
			goto IL_036f;
		}
	}

	public override int ReadPointer(int index)
	{
		int destination = base.ReadPointer(index);
		if (pointerOffsets.TryGetValue(index, out var offset))
		{
			destination -= offset;
		}
		return destination;
	}

	public override bool WritePointer(ModelDelta changeToken, int address, int pointerDestination)
	{
		if (pointerOffsets.TryGetValue(address, out var offset))
		{
			pointerDestination += offset;
		}
		return base.WritePointer(changeToken, address, pointerDestination);
	}

	private static bool IsPointerCell(ITableRun table, int address)
	{
		if (address < table.Start || address >= table.Start + table.Length)
		{
			return false;
		}
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(address);
		if (offset.SegmentStart != address || offset.SegmentIndex < 0 || offset.SegmentIndex >= table.ElementContent.Count)
		{
			return false;
		}
		ArrayRunElementSegment segment = table.ElementContent[offset.SegmentIndex];
		if (segment.Type != ElementContentType.Pointer)
		{
			return segment is ArrayRunRecordSegment;
		}
		return true;
	}

	/// <summary>
	/// A new array just came in. It might have pointers.
	/// When we make a new pointer, we need to update anchors to include the new pointer.
	/// So update all the anchors based on any new pointers in this newly added array.
	/// </summary>
	private void ModifyAnchorsFromPointerArray(ModelDelta changeToken, ITableRun arrayRun, ITableRun previousTable, int elementCount, Action<ArrayRunElementSegment, IReadOnlyList<ArrayRunElementSegment>, int, ModelDelta, int> changeAnchors)
	{
		int segmentOffset = arrayRun.Start;
		bool formatMatches = previousTable != null && arrayRun.DataFormatMatches(previousTable);
		int parentOffset = 0;
		if (arrayRun is ArrayRun arrayRun2)
		{
			parentOffset = Math.Max(arrayRun2.ParentOffset.EndMargin, 0);
		}
		int shorterTable = Math.Min(arrayRun.ElementCount, previousTable?.ElementCount ?? arrayRun.ElementCount);
		for (int i = 0; i < arrayRun.ElementContent.Count; i++)
		{
			ArrayRunElementSegment segment = arrayRun.ElementContent[i];
			if (segment is ArrayRunRecordSegment recordSeg)
			{
				for (int j = 0; j < elementCount; j++)
				{
					int start = segmentOffset + arrayRun.ElementLength * j;
					segment = recordSeg.CreateConcrete(this, arrayRun, start);
					if (segment.Type == ElementContentType.Pointer && (!formatMatches || shorterTable - parentOffset <= j))
					{
						changeAnchors(segment, arrayRun.ElementContent, j, changeToken, start);
					}
				}
				segmentOffset += segment.Length;
				continue;
			}
			if (arrayRun.ElementContent[i].Type != ElementContentType.Pointer)
			{
				segmentOffset += segment.Length;
				continue;
			}
			IEnumerable<int> range = elementCount.Range();
			if (segment is ArrayRunPointerSegment pSeg && pSeg.InnerFormat.EndsWith("?"))
			{
				range = range.Reverse();
			}
			foreach (int j2 in range)
			{
				if (!formatMatches || shorterTable - parentOffset <= j2)
				{
					int start2 = segmentOffset + arrayRun.ElementLength * j2;
					changeAnchors(segment, arrayRun.ElementContent, j2, changeToken, start2);
				}
			}
			segmentOffset += segment.Length;
		}
	}

	/// <summary>
	/// An array was moved.
	/// If that array pointed to stuff, that stuff needs to know that its sources moved.
	/// Remove the sources that match the array's original location.
	/// Add new sources corresponding to the array's new location.
	/// </summary>
	private void UpdateAnchorsFromArrayMove(ModelDelta changeToken, ITableRun original, ITableRun moved)
	{
		int originalOffset = original.Start;
		int segmentOffset = moved.Start;
		if (original.ElementContent.Count != moved.ElementContent.Count)
		{
			return;
		}
		for (int i = 0; i < moved.ElementContent.Count; i++)
		{
			ArrayRunElementSegment seg = moved.ElementContent[i];
			if (seg is ArrayRunRecordSegment recordSeg)
			{
				seg = recordSeg.CreateConcrete(this, moved, segmentOffset);
			}
			if (seg.Type != ElementContentType.Pointer)
			{
				originalOffset += original.ElementContent[i].Length;
				segmentOffset += moved.ElementContent[i].Length;
				continue;
			}
			for (int j = 0; j < moved.ElementCount; j++)
			{
				int originalStart = originalOffset + original.ElementLength * j;
				int movedStart = segmentOffset + moved.ElementLength * j;
				int destination = ReadPointer(movedStart);
				if (destination >= 0 && destination < RawData.Length)
				{
					IFormattedRun destinationRun = GetNextRun(destination);
					if (destination == moved.Start)
					{
						destinationRun = moved;
					}
					changeToken.RemoveRun(destinationRun);
					if (destinationRun is ISupportInnerPointersRun { SupportsInnerPointers: not false } destinationTable)
					{
						ISupportInnerPointersRun destinationTable2 = destinationTable.RemoveInnerSource(originalStart);
						destinationRun = destinationTable2.AddSourcePointingWithinRun(movedStart);
					}
					else if (destinationRun.PointerSources != null && destinationRun.PointerSources.Contains(originalStart))
					{
						destinationRun = destinationRun.RemoveSource(originalStart);
						destinationRun = destinationRun.MergeAnchor(new SortedSpan<int>(movedStart));
					}
					changeToken.AddRun(destinationRun);
					int runIndex = BinarySearch(destinationRun.Start);
					if (runIndex >= 0)
					{
						SetIndex(runIndex, destinationRun);
					}
				}
			}
			originalOffset += original.ElementContent[i].Length;
			segmentOffset += moved.ElementContent[i].Length;
		}
	}

	/// <summary>
	/// This new array may have other arrays who's length depend on it.
	/// Update those arrays based on this new length.
	/// (Recursively, since other arrays might depend on those ones).
	/// </summary>
	private void UpdateDependantArrayLengths(ModelDelta changeToken, ArrayRun arrayRun)
	{
		if (!anchorForAddress.TryGetValue(arrayRun.Start, out string anchor))
		{
			return;
		}
		foreach (ArrayRun table in this.GetDependantArrays(anchor).ToList())
		{
			ArrayRun newTable = table;
			newTable = GetNextRun(newTable.Start) as ArrayRun;
			if (newTable == null || newTable.Start != table.Start)
			{
				newTable = table;
			}
			if (anchor.Equals(table.LengthFromAnchor))
			{
				int targetCount = arrayRun.ElementCount + table.ParentOffset.BeginningMargin + table.ParentOffset.EndMargin;
				if (newTable.ElementCount == targetCount)
				{
					continue;
				}
				if (!(changeToken is NoDataChangeDeltaModel))
				{
					newTable = RelocateForExpansion(changeToken, table, targetCount * table.ElementLength);
				}
				int originalLength = newTable.Length;
				int lengthChange = (targetCount - table.ElementCount) * newTable.ElementLength;
				if (lengthChange > 0)
				{
					ClearFormat(changeToken, newTable.Start + originalLength, lengthChange);
				}
				string tableAnchor = GetAnchorFromAddress(-1, newTable.Start);
				newTable = newTable.Append(changeToken, targetCount - table.ElementCount);
				if (newTable.Length < originalLength)
				{
					ClearFormat(changeToken, newTable.Start, originalLength);
				}
				if (string.IsNullOrEmpty(tableAnchor))
				{
					ObserveRunWritten(changeToken, newTable);
				}
				else
				{
					ObserveAnchorWritten(changeToken, tableAnchor, newTable);
				}
				this.InsertPointersToRun(changeToken, newTable);
			}
			int requiredByteLength = (int)Math.Ceiling((double)arrayRun.ElementCount / 8.0);
			for (int segmentIndex = 0; segmentIndex < newTable.ElementContent.Count; segmentIndex++)
			{
				if (newTable.ElementContent[segmentIndex] is ArrayRunBitArraySegment bitSegment && !(bitSegment.SourceArrayName != anchor) && bitSegment.Length != requiredByteLength)
				{
					int newElementWidth = newTable.ElementLength - bitSegment.Length + requiredByteLength;
					if (!(changeToken is NoDataChangeDeltaModel))
					{
						newTable = RelocateForExpansion(changeToken, table, newTable.ElementCount * newElementWidth);
						ShiftTableBytesForGrowingSegment(changeToken, newTable, requiredByteLength, segmentIndex);
					}
					else
					{
						ClearFormat(changeToken, newTable.Start + newTable.Length, newTable.ElementCount * (newElementWidth - newTable.ElementLength));
					}
					newTable = newTable.GrowBitArraySegment(segmentIndex, requiredByteLength - bitSegment.Length);
					ObserveRunWritten(changeToken, newTable);
				}
			}
		}
	}

	/// <summary>
	/// A segment within a table is growing to include an extra byte.
	/// Shift all the bytes within the table to make room within each element for the new byte at the end of the chosen segment.
	/// </summary>
	private void ShiftTableBytesForGrowingSegment(ModelDelta changeToken, ArrayRun table, int newLength, int segmentIndex)
	{
		ArrayRunElementSegment segment = table.ElementContent[segmentIndex];
		int elementLength = table.ElementLength;
		int num = table.ElementLength - segment.Length + newLength;
		int oldElementWidth = elementLength;
		int newElementWidth = num;
		for (int elementIndex = table.ElementCount - 1; elementIndex >= 0; elementIndex--)
		{
			int sourceIndex = table.Start + oldElementWidth * (elementIndex + 1) - 1;
			int destinationIndex = table.Start + newElementWidth * (elementIndex + 1) - 1;
			foreach (ArrayRunElementSegment movingSegment in table.ElementContent.Reverse())
			{
				if (movingSegment == segment)
				{
					foreach (int item in (newLength - segment.Length).Range())
					{
						_ = item;
						changeToken.ChangeData(this, destinationIndex, 0);
						destinationIndex--;
					}
				}
				foreach (int item2 in movingSegment.Length.Range())
				{
					_ = item2;
					changeToken.ChangeData(this, destinationIndex, RawData[sourceIndex]);
					sourceIndex--;
					destinationIndex--;
				}
			}
		}
	}

	/// <summary>
	/// There is a pointer at 'start' that was just added.
	/// Update anchor at destination to include that pointer.
	/// </summary>
	/// <param name="changeToken"></param>
	/// <param name="start"></param>
	private void AddPointerToAnchor(ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, ModelDelta changeToken, int start)
	{
		AddPointerToAnchor(segment, segments, parentIndex, changeToken, start, includeFormatting: true);
	}

	private void AddPointerToAnchor(ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, ModelDelta changeToken, int start, bool includeFormatting)
	{
		if (segment is ArrayRunRecordSegment recordSeg)
		{
			segment = recordSeg.CreateConcrete(this, start);
		}
		int destination = ReadPointer(start);
		if (destination < 0 || destination >= Count)
		{
			return;
		}
		int index = BinarySearch(destination);
		if (index < 0 && ~index > 0 && runs[~index - 1] is ArrayRun { SupportsInnerPointers: not false } array && array.Start + array.Length > destination && (destination - array.Start) % array.ElementLength == 0)
		{
			index = ~index - 1;
			changeToken.RemoveRun(array);
			SetIndex(index, array.AddSourcePointingWithinRun(start));
			changeToken.AddRun(runs[index]);
			return;
		}
		if (index < 0)
		{
			SortedSpan<int> sources = new SortedSpan<int>(start);
			sources = sources.Add(SearchForPointersInTables(changeToken, destination));
			IFormattedRun newRun = new NoInfoRun(destination, sources);
			if (includeFormatting)
			{
				UpdateNewRunFromPointerFormat(ref newRun, segment as ArrayRunPointerSegment, segments, parentIndex, changeToken);
			}
			if (newRun != null)
			{
				if (newRun.Start < start && newRun.Start + newRun.Length > start)
				{
					newRun = new NoInfoRun(newRun.Start, newRun.PointerSources);
				}
				else if (newRun.Length <= 0)
				{
					newRun = new NoInfoRun(newRun.Start, newRun.PointerSources);
				}
				IFormattedRun existingRun = GetNextRun(newRun.Start);
				if (existingRun.Start == newRun.Start)
				{
					newRun = newRun.MergeAnchor(existingRun.PointerSources);
				}
				if (existingRun.Start >= newRun.Start || includeFormatting)
				{
					ClearFormat(changeToken, newRun.Start, newRun.Length);
					ObserveRunWritten(changeToken, newRun);
				}
			}
			return;
		}
		if (runs[index].Start <= start && start < runs[index].Start + runs[index].Length)
		{
			IFormattedRun existingRun2 = runs[index];
			changeToken.RemoveRun(existingRun2);
			existingRun2 = existingRun2.MergeAnchor(SortedSpan.One(start));
			SetIndex(index, existingRun2);
			changeToken.AddRun(existingRun2);
			return;
		}
		IFormattedRun existingRun3 = runs[index];
		IFormattedRun previousRun = existingRun3;
		existingRun3 = existingRun3.MergeAnchor(new SortedSpan<int>(start));
		bool hasAnchor = anchorForAddress.TryGetValue(existingRun3.Start, out string existingAnchor);
		if (includeFormatting)
		{
			UpdateNewRunFromPointerFormat(ref existingRun3, segment as ArrayRunPointerSegment, segments, parentIndex, changeToken);
		}
		if (existingRun3 == null)
		{
			return;
		}
		if (segment == null)
		{
			index = BinarySearch(destination);
			if (index < 0)
			{
				InsertIndex(~index, existingRun3);
			}
			else
			{
				SetIndex(index, existingRun3);
			}
			changeToken.RemoveRun(previousRun);
			changeToken.AddRun(existingRun3);
		}
		else
		{
			if (previousRun.FormatString != existingRun3.FormatString)
			{
				ClearFormat(changeToken, existingRun3.Start, existingRun3.Length);
			}
			if (hasAnchor)
			{
				ObserveAnchorWritten(changeToken, existingAnchor, existingRun3);
			}
			else
			{
				ObserveRunWritten(changeToken, existingRun3);
			}
		}
	}

	/// <summary>
	/// If this new FormattedRun is a pointer to a known stream format,
	/// Update the model so the data we're pointing to is actually that format.
	/// </summary>
	private void UpdateNewRunFromPointerFormat(ref IFormattedRun run, ArrayRunPointerSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, ModelDelta token)
	{
		IFormattedRun nextRun = GetNextRun(run.Start);
		if (nextRun == run && nextRun is ITableRun)
		{
			return;
		}
		if (nextRun.Start <= run.Start && nextRun is ITableRun && run.GetType() != nextRun.GetType())
		{
			run = null;
			return;
		}
		if (nextRun.Start < run.Start && nextRun.PointerSources != null && nextRun.PointerSources.Any((int source) => GetNextRun(source) is ITableRun))
		{
			run = null;
			return;
		}
		if (segment == null)
		{
			if (run.Start != nextRun.Start)
			{
				ClearFormat(token, run.Start, run.Length);
			}
			return;
		}
		RunStrategy strategy = FormatRunFactory.GetStrategy(segment.InnerFormat);
		if (strategy is TableStreamRunContentStrategy tableStrategy)
		{
			if (segment.TryParseTableStream(this, run.Start, run.PointerSources, segments, validate: false, out TableStreamRun newRun))
			{
				IFormattedRun existingRun = GetNextRun(newRun.Start);
				while (existingRun.Start < newRun.Start + newRun.Length)
				{
					if (existingRun.Start > newRun.Start && existingRun is ITableRun)
					{
						return;
					}
					existingRun = GetNextRun(existingRun.Start + existingRun.Length);
				}
			}
			tableStrategy.UpdateNewRunFromPointerFormat(this, token, segment, segments, parentIndex, ref run);
		}
		else
		{
			strategy?.UpdateNewRunFromPointerFormat(this, token, segment.Name, segments, parentIndex, ref run);
		}
	}

	public override void ObserveAnchorWritten(ModelDelta changeToken, string anchorName, IFormattedRun run)
	{
		lock (threadlock)
		{
			int location = run.Start;
			int index = BinarySearch(location);
			IFormattedRun existingRun = ((index >= 0 && index < runs.Count) ? runs[index] : null);
			if (existingRun == null || existingRun.Start != run.Start)
			{
				ClearFormat(changeToken, location, run.Length);
			}
			else if (!(run is NoInfoRun))
			{
				if (existingRun.Length < run.Length)
				{
					ClearFormatAndAnchors(changeToken, existingRun.Start + existingRun.Length, run.Length - existingRun.Length);
				}
				else
				{
					_ = existingRun.Length;
					_ = run.Length;
				}
			}
			if (anchorForAddress.TryGetValue(location, out string oldAnchorName))
			{
				anchorForAddress.Remove(location);
				addressForAnchor.Remove(oldAnchorName);
				changeToken.RemoveName(location, oldAnchorName);
			}
			if (addressForAnchor.ContainsKey(anchorName))
			{
				RemoveAnchorByName(changeToken, anchorName);
			}
			if (anchorName != string.Empty)
			{
				anchorForAddress.Add(location, anchorName);
				addressForAnchor.Add(anchorName, location);
				changeToken.AddName(location, anchorName);
			}
			bool seekPointers = existingRun?.PointerSources == null || existingRun == null || existingRun.Start != location;
			bool noKnownPointers = run.PointerSources == null || run.PointerSources.Count == 0;
			seekPointers &= noKnownPointers;
			SortedSpan<int> sources = GetSourcesPointingToNewAnchor(changeToken, anchorName, run, seekPointers).Add(run.PointerSources);
			for (int i = 0; i < sources.Count; i++)
			{
				if (sources[i] > run.Start && sources[i] < run.Start + run.Length)
				{
					ClearFormat(changeToken, sources[i], 4);
					sources = sources.Remove1(sources[i]);
					i--;
				}
			}
			IFormattedRun newRun;
			if (run is ArrayRun array)
			{
				if (array.SupportsInnerPointers)
				{
					run = array.AddSourcesPointingWithinArray(changeToken);
				}
				newRun = run.MergeAnchor(sources);
			}
			else
			{
				newRun = run.Duplicate(run.Start, sources);
			}
			ObserveRunWritten(changeToken, newRun);
			ClearCacheScope();
		}
	}

	public override void MassUpdateFromDelta(IReadOnlyDictionary<int, IFormattedRun> runsToRemove, IReadOnlyDictionary<int, IFormattedRun> runsToAdd, IReadOnlyDictionary<int, string> namesToRemove, IReadOnlyDictionary<int, string> namesToAdd, IReadOnlyDictionary<int, string> unmappedPointersToRemove, IReadOnlyDictionary<int, string> unmappedPointersToAdd, IReadOnlyDictionary<int, string> matchedWordsToRemove, IReadOnlyDictionary<int, string> matchedWordsToAdd, IReadOnlyDictionary<int, int> offsetPointersToRemove, IReadOnlyDictionary<int, int> offsetPointersToAdd, IReadOnlyDictionary<string, int> unmappedConstantsToRemove, IReadOnlyDictionary<string, int> unmappedConstantsToAdd, IReadOnlyDictionary<string, ValidationList> listsToRemove, IReadOnlyDictionary<string, ValidationList> listsToAdd)
	{
		foreach (KeyValuePair<string, ValidationList> kvp in listsToRemove)
		{
			lists.Remove(kvp.Key);
		}
		foreach (KeyValuePair<string, ValidationList> kvp2 in listsToAdd)
		{
			ValidationList newList = new ValidationList(kvp2.Value.StoredHash);
			newList.AddRange(kvp2.Value);
			lists.Add(kvp2.Key, newList);
		}
		foreach (KeyValuePair<int, string> kvp3 in namesToRemove)
		{
			int key = kvp3.Key;
			string value = kvp3.Value;
			int address = key;
			string name = value;
			addressForAnchor.Remove(name);
			anchorForAddress.Remove(address);
		}
		foreach (KeyValuePair<int, string> kvp4 in namesToAdd)
		{
			int key = kvp4.Key;
			string value2 = kvp4.Value;
			int address2 = key;
			string name2 = value2;
			addressForAnchor[name2] = address2;
			anchorForAddress[address2] = name2;
		}
		foreach (KeyValuePair<int, string> kvp5 in unmappedPointersToRemove)
		{
			int key = kvp5.Key;
			string value3 = kvp5.Value;
			int address3 = key;
			string name3 = value3;
			unmappedNameToSources[name3] = unmappedNameToSources[name3].Remove1(address3);
			if (unmappedNameToSources[name3].Count == 0)
			{
				unmappedNameToSources.Remove(name3);
			}
			sourceToUnmappedName.Remove(address3);
		}
		foreach (KeyValuePair<int, string> kvp6 in unmappedPointersToAdd)
		{
			int key = kvp6.Key;
			string value4 = kvp6.Value;
			int address4 = key;
			string name4 = value4;
			if (!unmappedNameToSources.ContainsKey(name4))
			{
				unmappedNameToSources[name4] = SortedSpan<int>.None;
			}
			unmappedNameToSources[name4] = unmappedNameToSources[name4].Add1(address4);
			sourceToUnmappedName[address4] = name4;
		}
		foreach (KeyValuePair<int, string> kvp7 in matchedWordsToRemove)
		{
			int key = kvp7.Key;
			string value5 = kvp7.Value;
			int address5 = key;
			string name5 = value5;
			matchedWords[name5].Remove(address5);
			if (matchedWords[name5].Count == 0)
			{
				matchedWords.Remove(name5);
			}
		}
		foreach (KeyValuePair<int, string> kvp8 in matchedWordsToAdd)
		{
			int key = kvp8.Key;
			string value6 = kvp8.Value;
			int address6 = key;
			string name6 = value6;
			if (!matchedWords.ContainsKey(name6))
			{
				matchedWords[name6] = new HashSet<int>();
			}
			matchedWords[name6].Add(address6);
		}
		foreach (KeyValuePair<int, int> kvp9 in offsetPointersToRemove)
		{
			if (pointerOffsets.ContainsKey(kvp9.Key))
			{
				pointerOffsets.Remove(kvp9.Key);
			}
		}
		foreach (KeyValuePair<int, int> kvp10 in offsetPointersToAdd)
		{
			pointerOffsets[kvp10.Key] = kvp10.Value;
		}
		foreach (KeyValuePair<string, int> kvp11 in unmappedConstantsToRemove)
		{
			if (unmappedConstants.ContainsKey(kvp11.Key))
			{
				unmappedConstants.Remove(kvp11.Key);
			}
		}
		foreach (KeyValuePair<string, int> kvp12 in unmappedConstantsToAdd)
		{
			unmappedConstants[kvp12.Key] = kvp12.Value;
		}
		lock (threadlock)
		{
			foreach (KeyValuePair<int, IFormattedRun> item in runsToRemove)
			{
				int index = BinarySearch(item.Key);
				if (index >= 0)
				{
					runs.RemoveAt(index);
				}
			}
			foreach (KeyValuePair<int, IFormattedRun> kvp13 in runsToAdd)
			{
				int index2 = BinarySearch(kvp13.Key);
				if (index2 >= 0)
				{
					SetIndex(index2, kvp13.Value);
					continue;
				}
				index2 = ~index2;
				if (index2 < runs.Count)
				{
					InsertIndex(index2, kvp13.Value);
				}
				else
				{
					runs.Add(kvp13.Value);
				}
			}
		}
	}

	public override int GetScriptLength(IScriptStartRun run, IDictionary<int, int> destinationLengths)
	{
		int gameHash = this.GetShortGameCode();
		IReadOnlyList<IScriptLine> lines = null;
		if (run is XSERun)
		{
			lines = GetScriptLines(singletons.ScriptLines);
		}
		if (run is BSERun)
		{
			lines = singletons.BattleScriptLines;
		}
		if (run is ASERun)
		{
			lines = singletons.AnimationScriptLines;
		}
		if (run is TSERun)
		{
			lines = singletons.BattleAIScriptLines;
		}
		return Math.Max(1, lines.GetScriptSegmentLength(gameHash, this, run.Start, destinationLengths));
	}

	public override T RelocateForExpansion<T>(ModelDelta changeToken, T run, int minimumLength)
	{
		int currentLength = run.Length;
		if (run is IScriptStartRun scriptStart)
		{
			currentLength = GetScriptLength(scriptStart, new Dictionary<int, int>());
		}
		if (minimumLength <= currentLength)
		{
			return run;
		}
		if (CanSafelyUse(run.Start + currentLength, run.Start + minimumLength))
		{
			return run;
		}
		int freeSpace = FindFreeSpace(256, minimumLength);
		lock (threadlock)
		{
			if (freeSpace >= 0)
			{
				return MoveRun(changeToken, run, currentLength, freeSpace);
			}
			ExpandData(changeToken, RawData.Length + minimumLength);
			return MoveRun(changeToken, run, currentLength, RawData.Length - minimumLength - 1);
		}
	}

	public override T RelocateForExpansion<T>(ModelDelta token, T run, int currentLength, int desiredLength)
	{
		if (currentLength < 1)
		{
			currentLength = 1;
		}
		if (desiredLength <= currentLength)
		{
			return run;
		}
		if (CanSafelyUse(run.Start + currentLength, run.Start + desiredLength))
		{
			return run;
		}
		int freeSpace = FindFreeSpace(256, desiredLength);
		lock (threadlock)
		{
			if (freeSpace >= 0)
			{
				return MoveRun(token, run, currentLength, freeSpace);
			}
			ExpandData(token, RawData.Length + desiredLength);
			return MoveRun(token, run, currentLength, RawData.Length - desiredLength - 1);
		}
	}

	public override int FindFreeSpace(int start, int minimumLength)
	{
		if (FreeSpaceStart != 0)
		{
			start = FreeSpaceStart;
		}
		if (start < EarliestAllowedAnchor)
		{
			start = EarliestAllowedAnchor;
		}
		minimumLength += 64;
		int alignment;
		for (alignment = Math.Max(4, FreeSpaceBuffer); alignment % 4 != 0; alignment++)
		{
		}
		lock (threadlock)
		{
			while (start < RawData.Length - minimumLength)
			{
				IFormattedRun currentRun = GetNextRun(start);
				if (currentRun.Start <= start + minimumLength)
				{
					start = currentRun.Start + currentRun.Length + FreeSpaceBuffer;
					int modulo = start % alignment;
					if (modulo != 0)
					{
						start += alignment - modulo;
					}
					continue;
				}
				int lastConflictingData = -1;
				for (int i = start + minimumLength - 1; i >= start; i--)
				{
					if (RawData[i] != byte.MaxValue)
					{
						lastConflictingData = i;
						break;
					}
				}
				if (lastConflictingData != -1)
				{
					start = lastConflictingData + Math.Max(4, FreeSpaceBuffer);
					int modulo2 = start % alignment;
					if (modulo2 != 0)
					{
						start += alignment - modulo2;
					}
					continue;
				}
				FreeSpaceStart = start;
				return start;
			}
		}
		return -1;
	}

	public override void ClearAnchor(ModelDelta changeToken, int start, int length)
	{
		lock (threadlock)
		{
			ClearFormat(changeToken, start, length, keepInitialAnchorPointers: false, alsoClearData: false);
		}
	}

	public override void ClearFormat(ModelDelta changeToken, int originalStart, int length)
	{
		lock (threadlock)
		{
			IFormattedRun run = GetNextRun(originalStart);
			ClearFormat(changeToken, originalStart, length, run.Start == originalStart, alsoClearData: false);
		}
	}

	private void ClearFormatAndAnchors(ModelDelta changeToken, int originalStart, int length)
	{
		lock (threadlock)
		{
			ClearFormat(changeToken, originalStart, length, keepInitialAnchorPointers: false, alsoClearData: false);
		}
	}

	public override void ClearData(ModelDelta changeToken, int start, int length)
	{
		lock (threadlock)
		{
			IFormattedRun run = GetNextRun(start);
			if (run.Start <= start && run is IAppendToBuilderRun builder)
			{
				builder.Clear(this, changeToken, start, length);
			}
			else
			{
				base.ClearData(changeToken, start, length);
			}
		}
	}

	public override void ClearFormatAndData(ModelDelta changeToken, int originalStart, int length)
	{
		lock (threadlock)
		{
			ClearFormat(changeToken, originalStart, length, keepInitialAnchorPointers: false, alsoClearData: true);
		}
	}

	public override void SetList(ModelDelta changeToken, string name, IEnumerable<string> list, IReadOnlyDictionary<int, string> comments, string hash)
	{
		if (name == "scriptmacros")
		{
			romScriptLines = null;
		}
		if (!lists.TryGetValue(name, out ValidationList oldContent))
		{
			oldContent = null;
		}
		if (list == null && lists.ContainsKey(name))
		{
			lists.Remove(name);
		}
		else
		{
			lists[name] = new ValidationList(hash, list, comments);
		}
		changeToken.ChangeList(name, oldContent, new ValidationList(hash, list, new Dictionary<int, string>()));
	}

	public override bool TryGetList(string name, out ValidationList list)
	{
		return lists.TryGetValueCaseInsensitive(name, out list);
	}

	public override IReadOnlyList<IScriptLine> GetScriptLines(IReadOnlyList<IScriptLine> sharedLines)
	{
		if (romScriptLines != null && romScriptLinesSource == sharedLines)
		{
			return romScriptLines;
		}
		romScriptLinesSource = sharedLines;
		if (!TryGetList("scriptmacros", out ValidationList list) || list == null || list.Count == 0)
		{
			return sharedLines;
		}
		List<IScriptLine> extra = new List<IScriptLine>();
		foreach (string item in list)
		{
			string line = item?.Trim();
			if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
			{
				continue;
			}
			try
			{
				if (MacroScriptLine.IsMacroLine(line))
				{
					MacroScriptLine macro = new MacroScriptLine(line);
					if (macro.IsValid)
					{
						extra.Add(macro);
					}
				}
				else
				{
					extra.Add(new XSEScriptLine(line));
				}
			}
			catch (Exception)
			{
			}
		}
		if (extra.Count == 0)
		{
			return romScriptLines = sharedLines;
		}
		return romScriptLines = extra.Concat(sharedLines).ToList();
	}

	public override int ConsiderResultsAsTextRuns(Func<ModelDelta> futureChange, IReadOnlyList<int> searchResults)
	{
		int resultsRecognizedAsTextRuns = 0;
		lock (threadlock)
		{
			foreach (int result in searchResults)
			{
				PCSRun run = ConsiderAsTextStream(result, futureChange);
				if (run != null)
				{
					ClearFormat(futureChange(), run.Start, run.Length);
					ObserveAnchorWritten(futureChange(), string.Empty, run);
					resultsRecognizedAsTextRuns++;
				}
			}
			return resultsRecognizedAsTextRuns;
		}
	}

	public static bool ConsiderAsPlmStream(IDataModel model, int address, ModelDelta currentChange)
	{
		IFormattedRun nextRun = model.GetNextRun(address);
		if (nextRun.Start < address)
		{
			return false;
		}
		if (nextRun.Start == address && !(nextRun is NoInfoRun))
		{
			return false;
		}
		PLMRun run = new PLMRun(model, address);
		if (run.Length < 2)
		{
			return false;
		}
		if (address + run.Length > nextRun.Start && nextRun.Start != address)
		{
			return false;
		}
		SortedSpan<int> pointers = model.SearchForPointersToAnchor(currentChange, false, address);
		if (pointers.Count == 0)
		{
			return false;
		}
		model.ObserveAnchorWritten(currentChange, string.Empty, run.MergeAnchor(pointers));
		return true;
	}

	public PCSRun ConsiderAsTextStream(int address, Func<ModelDelta> futureCurrentChange)
	{
		lock (threadlock)
		{
			IFormattedRun nextRun = GetNextRun(address);
			if (nextRun.Start < address)
			{
				return null;
			}
			if (nextRun.Start == address && !(nextRun is NoInfoRun))
			{
				return null;
			}
			int length = PCSString.ReadString(this, address, allowCharacterRepeates: true);
			if (length < 1)
			{
				return null;
			}
			while ((nextRun.Start < address + length && nextRun.Start != address && nextRun is NoInfoRun) || nextRun is PCSRun)
			{
				nextRun = GetNextRun(nextRun.Start + nextRun.Length);
			}
			if (address + length > nextRun.Start && nextRun.Start != address)
			{
				return null;
			}
			ClearPointerCache();
			SortedSpan<int> pointers = SearchForPointersToAnchor(futureCurrentChange(), true, address);
			if (pointers.Count == 0)
			{
				return null;
			}
			return new PCSRun(this, address, length, pointers);
		}
	}

	/// <summary>
	/// Removes a pointer from the list of sources
	/// </summary>
	public override void ClearPointer(ModelDelta currentChange, int source, int destination)
	{
		lock (threadlock)
		{
			int index = BinarySearch(destination);
			if (index < 0)
			{
				index = ~index - 1;
				if (index > 0 && runs[index] is ArrayRun { SupportsInnerPointers: not false } array)
				{
					ArrayRun newArray = array.RemoveInnerSource(source);
					currentChange.RemoveRun(array);
					currentChange.AddRun(newArray);
					SetIndex(index, newArray);
				}
				return;
			}
			currentChange.RemoveRun(runs[index]);
			IFormattedRun newRun = runs[index].RemoveSource(source);
			if (newRun is NoInfoRun && newRun.PointerSources.Count == 0)
			{
				RemoveIndex(index);
			}
			else if (newRun is PointerRun && newRun.PointerSources.Count == 0)
			{
				SetIndex(index, new PointerRun(newRun.Start));
				if (newRun is OffsetPointerRun opr)
				{
					SetIndex(index, new OffsetPointerRun(newRun.Start, opr.Offset));
				}
				currentChange.AddRun(runs[index]);
			}
			else if (newRun is TrainerPokemonTeamRun && newRun.PointerSources.Count == 0)
			{
				RemoveIndex(index);
			}
			else if (newRun is IScriptStartRun && newRun.PointerSources.Count == 0 && !anchorForAddress.ContainsKey(newRun.Start))
			{
				RemoveIndex(index);
			}
			else
			{
				SetIndex(index, newRun);
				currentChange.AddRun(newRun);
			}
		}
	}

	private void ClearFormat(ModelDelta changeToken, int start, int length, bool keepInitialAnchorPointers, bool alsoClearData)
	{
		IFormattedRun run = GetNextRun(start);
		while (length > 0 && run != null)
		{
			if (alsoClearData && start < run.Start)
			{
				for (int i = 0; i < length && i < run.Start - start; i++)
				{
					if (start + i < Count)
					{
						changeToken.ChangeData(this, start + i, byte.MaxValue);
					}
				}
			}
			if (run.Start >= start + length)
			{
				break;
			}
			if (run is PointerRun)
			{
				ClearPointerFormat(null, null, 0, changeToken, run.Start);
			}
			if (run is ITableRun arrayRun)
			{
				ModifyAnchorsFromPointerArray(changeToken, arrayRun, null, arrayRun.ElementCount, ClearPointerFormat);
			}
			if (run is WordRun wordRun)
			{
				changeToken.RemoveMatchedWord(wordRun.Start, wordRun.SourceArrayName);
				matchedWords[wordRun.SourceArrayName].Remove(wordRun.Start);
			}
			else if (run is OffsetPointerRun offsetPointer)
			{
				changeToken.RemoveOffsetPointer(offsetPointer.Start, offsetPointer.Offset);
				pointerOffsets.Remove(offsetPointer.Start);
			}
			if (GetNextRun(run.Start).Start == run.Start)
			{
				if (!alsoClearData && run.Start < start && run.PointerSources != null && run.PointerSources.Count > 0)
				{
					NoInfoRun simpleRun = new NoInfoRun(run.Start, run.PointerSources);
					int index = BinarySearch(run.Start);
					changeToken.RemoveRun(run);
					SetIndex(index, simpleRun);
					changeToken.AddRun(simpleRun);
					if (run is ArrayRun { SupportsInnerPointers: not false } array)
					{
						for (int j = 1; j < array.PointerSourcesForInnerElements.Count; j++)
						{
							foreach (int source in array.PointerSourcesForInnerElements[j])
							{
								index = BinarySearch(source);
								if (index >= 0 && runs[index] is PointerRun)
								{
									changeToken.RemoveRun(runs[index]);
									RemoveIndex(index);
								}
							}
						}
					}
				}
				else
				{
					ClearAnchorFormat(changeToken, keepInitialAnchorPointers, run);
				}
			}
			if (alsoClearData)
			{
				for (int k = 0; k < run.Length; k++)
				{
					changeToken.ChangeData(this, run.Start + k, byte.MaxValue);
				}
			}
			length -= run.Length + run.Start - start;
			start = run.Start + run.Length;
			keepInitialAnchorPointers = false;
			run = GetNextRun(start);
		}
	}

	private void ClearAnchorFormat(ModelDelta changeToken, bool keepPointers, IFormattedRun run)
	{
		if (anchorForAddress.TryGetValue(run.Start, out string name))
		{
			if (!(changeToken is NoDataChangeDeltaModel))
			{
				foreach (int source in run.PointerSources)
				{
					WriteValue(changeToken, source, 0);
					changeToken.AddUnmappedPointer(source, name);
					sourceToUnmappedName[source] = name;
				}
				unmappedNameToSources[name] = run.PointerSources;
				if (run is ArrayRun { SupportsInnerPointers: not false } array)
				{
					for (int i = 0; i < array.PointerSourcesForInnerElements.Count; i++)
					{
						foreach (int source2 in array.PointerSourcesForInnerElements[i])
						{
							WriteValue(changeToken, source2, i);
							changeToken.AddUnmappedPointer(source2, name);
							sourceToUnmappedName[source2] = name;
						}
						unmappedNameToSources[name] = unmappedNameToSources[name].Add(array.PointerSourcesForInnerElements[i]);
					}
				}
			}
			else if (!keepPointers)
			{
				foreach (int source3 in run.PointerSources)
				{
					if (source3 <= run.Start || source3 >= run.Start + run.Length)
					{
						ClearPointerFormat(changeToken, source3);
					}
				}
				if (run is ArrayRun { SupportsInnerPointers: not false } table)
				{
					foreach (SortedSpan<int> pointerSourcesForInnerElement in table.PointerSourcesForInnerElements)
					{
						foreach (int source4 in pointerSourcesForInnerElement)
						{
							if (source4 <= run.Start || source4 >= run.Start + run.Length)
							{
								ClearPointerFormat(changeToken, source4);
							}
						}
					}
				}
			}
			changeToken.RemoveName(run.Start, name);
			addressForAnchor.Remove(name);
			anchorForAddress.Remove(run.Start);
			int runIndex = BinarySearch(run.Start);
			changeToken.RemoveRun(run);
			runs.RemoveAt(runIndex);
			if (keepPointers && run is ArrayRun { SupportsInnerPointers: not false } table2)
			{
				AddAnchorsForRemovedArray(table2, changeToken);
			}
		}
		else if (!keepPointers)
		{
			foreach (int source5 in run.PointerSources ?? SortedSpan<int>.None)
			{
				int sourceRunIndex = BinarySearch(source5);
				if (sourceRunIndex >= 0 && runs[sourceRunIndex] is PointerRun)
				{
					IFormattedRun pointerRun = runs[sourceRunIndex];
					changeToken.RemoveRun(pointerRun);
					if (pointerRun.PointerSources == null)
					{
						runs.RemoveAt(sourceRunIndex);
						continue;
					}
					NoInfoRun newRun = new NoInfoRun(pointerRun.Start, pointerRun.PointerSources);
					changeToken.AddRun(newRun);
					runs[sourceRunIndex] = newRun;
				}
			}
			int runIndex = BinarySearch(run.Start);
			changeToken.RemoveRun(run);
			if (runIndex >= 0)
			{
				runs.RemoveAt(runIndex);
			}
		}
		else if (!(run is WordRun) || !changeToken.DoNotClearConstants)
		{
			int runIndex = BinarySearch(run.Start);
			changeToken.RemoveRun(run);
			if (run.PointerSources != null)
			{
				runs[runIndex] = new NoInfoRun(run.Start, run.PointerSources);
				changeToken.AddRun(runs[runIndex]);
			}
			else
			{
				runs.RemoveAt(runIndex);
			}
		}
	}

	private void AddAnchorsForRemovedArray(ArrayRun table, ModelDelta token)
	{
		for (int i = 1; i < table.ElementCount; i++)
		{
			SortedSpan<int> sources = table.PointerSourcesForInnerElements[i];
			if (sources != null && sources.Count != 0)
			{
				int destination = table.Start + table.ElementLength * i;
				ObserveRunWritten(token, new NoInfoRun(destination, sources));
			}
		}
	}

	private void ClearPointerFormat(ModelDelta changeToken, int source)
	{
		IFormattedRun run = GetNextRun(source);
		if (run is PointerRun && run.Start == source)
		{
			ClearFormat(changeToken, source, 4);
		}
	}

	private void ClearPointerFormat(ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, ModelDelta changeToken, int start)
	{
		if (start < 0 || start > Count - 3)
		{
			return;
		}
		int destination = ReadPointer(start);
		string name;
		if (destination >= 0 && destination < Count)
		{
			int index = BinarySearch(destination);
			if (index >= 0)
			{
				ClearPointerFromAnchor(changeToken, start, index);
			}
			else if (index != -1 && runs[~index - 1] is ArrayRun array)
			{
				ClearPointerWithinArray(changeToken, start, array, ~index - 1);
			}
		}
		else if (sourceToUnmappedName.TryGetValue(start, out name))
		{
			changeToken.RemoveUnmappedPointer(start, name);
			sourceToUnmappedName.Remove(start);
			if (unmappedNameToSources[name].Count == 1)
			{
				unmappedNameToSources.Remove(name);
			}
			else
			{
				unmappedNameToSources[name] = unmappedNameToSources[name].Remove1(start);
			}
		}
	}

	private void ClearPointerFromAnchor(ModelDelta changeToken, int start, int index)
	{
		IFormattedRun anchorRun = runs[index];
		IFormattedRun newAnchorRun = anchorRun.RemoveSource(start);
		if (newAnchorRun.PointerSources.Count == 0 && !anchorForAddress.ContainsKey(newAnchorRun.Start) && !(newAnchorRun is PointerRun) && !(changeToken is TransientModelDelta))
		{
			if (anchorRun.Start <= start && anchorRun.Start + anchorRun.Length > start)
			{
				changeToken.RemoveRun(anchorRun);
			}
			else
			{
				ClearFormat(changeToken, anchorRun.Start, anchorRun.Length, keepInitialAnchorPointers: false, alsoClearData: false);
			}
		}
		else if (newAnchorRun.PointerSources.Count == 0 && !anchorForAddress.ContainsKey(newAnchorRun.Start) && newAnchorRun is PointerRun)
		{
			changeToken.RemoveRun(anchorRun);
			SetIndex(index, new PointerRun(newAnchorRun.Start));
		}
		else
		{
			changeToken.RemoveRun(anchorRun);
			SetIndex(index, newAnchorRun);
			changeToken.AddRun(newAnchorRun);
		}
	}

	private void ClearPointerWithinArray(ModelDelta changeToken, int start, ArrayRun array, int index)
	{
		changeToken.RemoveRun(array);
		IFormattedRun newArray = array.RemoveSource(start);
		SetIndex(index, newArray);
		changeToken.AddRun(newArray);
	}

	public override void UpdateArrayPointer(ModelDelta changeToken, ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, int source, int destination, bool writeDestinationFormat)
	{
		lock (threadlock)
		{
			ClearPointerFormat(segment, null, 0, changeToken, source);
			if (ReadPointer(source) != destination)
			{
				WritePointer(changeToken, source, destination);
			}
			AddPointerToAnchor(segment, segments, parentIndex, changeToken, source, writeDestinationFormat);
		}
	}

	public override string Copy(Func<ModelDelta> changeToken, int start, int length, bool deep = false)
	{
		StringBuilder text = new StringBuilder();
		IFormattedRun run = GetNextRun(start);
		lock (threadlock)
		{
			while (length > 0)
			{
				run = GetNextRun(start);
				if (run.Start > start)
				{
					int len = Math.Min(length, run.Start - start);
					IEnumerable<string> bytes = from num in Enumerable.Range(start, len)
						select RawData[num].ToHexString();
					text.Append(string.Join(" ", bytes) + " ");
					length -= len;
					start += len;
					continue;
				}
				if (run.Start == start && run.Length <= length)
				{
					if (run is LZRun lzRun)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder2 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder);
						handler.AppendLiteral("@!lz(");
						handler.AppendFormatted(lzRun.DecompressedLength);
						handler.AppendLiteral(") ");
						stringBuilder2.Append(ref handler);
					}
					else if (run is ITableRun tableRun)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder3 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder);
						handler.AppendLiteral("@!00(");
						handler.AppendFormatted(tableRun.Length);
						handler.AppendLiteral(") ");
						stringBuilder3.Append(ref handler);
						if (tableRun is TableStreamRun tableStream)
						{
							string defaultStream = (from b in tableStream.CreateDefault()
								select b.ToString("X2")).Aggregate(string.Empty, string.Concat);
							if (defaultStream.Length > 0)
							{
								defaultStream = new string('0', 2 * tableStream.ElementLength) + defaultStream;
								stringBuilder = text;
								StringBuilder stringBuilder4 = stringBuilder;
								handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder);
								handler.AppendLiteral("@!put(");
								handler.AppendFormatted(defaultStream);
								handler.AppendLiteral(") ");
								stringBuilder4.Append(ref handler);
							}
						}
					}
					if (!anchorForAddress.TryGetValue(start, out string anchor))
					{
						if ((run.PointerSources?.Count ?? 0) > 0)
						{
							anchor = GenerateDefaultAnchorName(run);
							ModelDelta token = changeToken();
							if (token != null)
							{
								ObserveAnchorWritten(token, anchor, run);
							}
							StringBuilder stringBuilder = text;
							StringBuilder stringBuilder5 = stringBuilder;
							StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, stringBuilder);
							handler.AppendLiteral("^");
							handler.AppendFormatted(anchor);
							handler.AppendFormatted(run.FormatString);
							handler.AppendLiteral(" ");
							stringBuilder5.Append(ref handler);
						}
					}
					else
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder6 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, stringBuilder);
						handler.AppendLiteral("^");
						handler.AppendFormatted(anchor);
						handler.AppendFormatted(run.FormatString);
						handler.AppendLiteral(" ");
						stringBuilder6.Append(ref handler);
					}
				}
				if (run is PointerRun pointerRun)
				{
					int destination = ReadPointer(pointerRun.Start);
					string anchorName = GetAnchorFromAddress(run.Start, destination);
					if (string.IsNullOrEmpty(anchorName))
					{
						anchorName = destination.ToString("X6");
					}
					string offset = string.Empty;
					if (pointerRun is OffsetPointerRun offsetPointerRun)
					{
						if (offsetPointerRun.Offset > 0)
						{
							offset = "+" + offsetPointerRun.Offset.ToString("X6");
						}
						if (offsetPointerRun.Offset < 0)
						{
							offset = "-" + (-offsetPointerRun.Offset).ToString("X6");
						}
					}
					if (deep && GetNextRun(destination) is IAppendToBuilderRun child)
					{
						text.Append("@{ ");
						child.AppendTo(this, text, destination, child.Length, deep ? 10 : 0);
						text.Append("@} ");
					}
					else
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder7 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder);
						handler.AppendLiteral("<");
						handler.AppendFormatted(anchorName);
						handler.AppendFormatted(offset);
						handler.AppendLiteral("> ");
						stringBuilder7.Append(ref handler);
					}
					start += 4;
					length -= 4;
				}
				else if (run is NoInfoRun || run is IScriptStartRun)
				{
					text.Append(RawData[run.Start].ToHexString() + " ");
					start++;
					length--;
				}
				else if (run is IAppendToBuilderRun atbRun)
				{
					atbRun.AppendTo(this, text, start, length, deep ? 10 : 0);
					text.Append(" ");
					length -= run.Start + run.Length - start;
					start = run.Start + run.Length;
				}
				else
				{
					if (!(run is AsciiRun ascii))
					{
						throw new NotImplementedException();
					}
					int textLength = Math.Min(ascii.Length, length);
					for (int i = 0; i < textLength; i++)
					{
						text.Append((char)RawData[start + i]);
					}
					start += textLength;
					length -= textLength;
					text.Append(" ");
				}
			}
		}
		text.Remove(text.Length - 1, 1);
		return text.ToString();
	}

	private string GenerateDefaultAnchorName(IFormattedRun run)
	{
		string gameCodeText = ReadGameCode(this);
		string textSample = GetSampleText(run);
		string initialAddress = run.Start.ToString("X6");
		string defaultName = $"misc.temp.{gameCodeText}_{initialAddress}{textSample}";
		if (!addressForAnchor.ContainsKey(defaultName))
		{
			return defaultName;
		}
		int counter = 0;
		do
		{
			counter++;
		}
		while (addressForAnchor.ContainsKey(defaultName + "_" + counter));
		return defaultName + "_" + counter;
	}

	/// <summary>
	/// If this model recognizes a GameCode AsciiRun, return that code formatted as a name.
	/// </summary>
	public static string ReadGameCode(IDataModel model)
	{
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.header.gamecode");
		if (address == -134217728)
		{
			return string.Empty;
		}
		IFormattedRun nextRun = model.GetNextRun(address);
		AsciiRun gameCode = nextRun as AsciiRun;
		if (gameCode == null || gameCode.Start != address)
		{
			return string.Empty;
		}
		return new string((from i in gameCode.Length.Range()
			select (char)model[gameCode.Start + i]).ToArray());
	}

	/// <summary>
	/// If the run is text, grab the first 3 words and return it formatted as a name.
	/// </summary>
	private string GetSampleText(IFormattedRun run)
	{
		if (!(run is PCSRun))
		{
			return string.Empty;
		}
		string text = TextConverter.Convert(this, run.Start, run.Length);
		string[] words = text.Split(' ');
		if (words.Length > 3)
		{
			words = words.Take(3).ToArray();
		}
		text = string.Concat(words);
		return "." + new string(text.Where(char.IsLetterOrDigit).ToArray());
	}

	public override void Load(byte[] newData, StoredMetadata metadata)
	{
		base.Load(newData, metadata);
		lock (threadlock)
		{
			unmappedNameToSources.Clear();
			sourceToUnmappedName.Clear();
			addressForAnchor.Clear();
			anchorForAddress.Clear();
			runs.Clear();
			lists.Clear();
			pointerOffsets.Clear();
			unmappedConstants.Clear();
			TableGroups.Clear();
			matchedWords.Clear();
		}
		InitializationWorkload = (singletons?.WorkDispatcher ?? InstantDispatch.Instance).RunBackgroundWork(() =>
		{
			BuildDestinationToSourceCache(newData);
			Initialize(metadata);
		});
	}

	public override IEnumerable<string> GetAutoCompleteAnchorNameOptions(string partial, int maxResults = 30)
	{
		lock (threadlock)
		{
			partial = partial.ToLower();
			List<string> mappedNames = addressForAnchor.Keys.ToList();
			int resultsCount = 0;
			if (!partial.Contains('/'))
			{
				foreach (int index in partial.FindMatches(mappedNames))
				{
					yield return mappedNames[index];
					resultsCount++;
					if (resultsCount == maxResults)
					{
						break;
					}
				}
				yield break;
			}
			string[] nameParts = partial.Split('/');
			uint seekBits = nameParts[0].BitLetters();
			foreach (string name in mappedNames)
			{
				int address = addressForAnchor[name];
				if (!(GetNextRun(address) is ArrayRun run))
				{
					continue;
				}
				string sanitizedName = name.Replace("é", "e");
				uint includedBits = sanitizedName.BitLetters();
				if ((seekBits & ~includedBits) != 0 || !sanitizedName.MatchesPartialWithReordering(nameParts[0]))
				{
					continue;
				}
				foreach (string autoCompleteOption in GetAutoCompleteOptions(name + "/", run, nameParts.Skip(1).ToArray()))
				{
					yield return autoCompleteOption;
					resultsCount++;
					if (resultsCount >= maxResults)
					{
						yield break;
					}
				}
			}
		}
	}

	public override IEnumerable<string> GetAutoCompleteByteNameOptions(string text)
	{
		uint seekBits = text.BitLetters();
		List<string> matchedWordsCopy = matchedWords.Keys.ToList();
		foreach (string key in matchedWordsCopy)
		{
			uint includedBits = key.BitLetters();
			if ((seekBits & ~includedBits) == 0 && key.MatchesPartialWithReordering(text))
			{
				yield return key;
			}
		}
	}

	/// <summary>
	/// This recursively looks through parts[], alternating looking for two things:
	/// (1) Find which index of an array we're looking at.
	/// (2) Find which segment of that element we're looking at.
	/// (3) Follow a pointer and go back to (1).
	///
	/// Since there are multiple cases for what an 'index' can look like, we have to check each case for each index. 2 loops.
	/// Since there can be multiple returns from a pointer, we have to return each recursive result for each segment name. 2 loops.
	///
	/// ... So this function has 4 nested for-loops, each with multiple conditionals.
	/// </summary>
	private IEnumerable<string> GetAutoCompleteOptions(string prefix, ITableRun run, string[] parts)
	{
		IReadOnlyList<string> childNames = run.ElementNames;
		for (int i = 0; i < run.ElementCount; i++)
		{
			List<string> options = new List<string> { i.ToString() };
			if (childNames != null && childNames.Count > i && !string.IsNullOrEmpty(childNames[i]))
			{
				options.Add(childNames[i]);
			}
			foreach (string option in options)
			{
				if (!option.MatchesPartial(parts[0]))
				{
					continue;
				}
				if (parts.Length == 1)
				{
					yield return prefix + option;
					continue;
				}
				int segmentOffset = 0;
				foreach (ArrayRunElementSegment segment in run.ElementContent)
				{
					if (!segment.Name.MatchesPartial(parts[1]))
					{
						segmentOffset += segment.Length;
						continue;
					}
					if (parts.Length == 2)
					{
						yield return prefix + option + "/" + segment.Name;
					}
					else
					{
						int childRunStart = ReadPointer(run.Start + run.ElementLength * i + segmentOffset);
						if (segment.Type != ElementContentType.Pointer)
						{
							segmentOffset += segment.Length;
							continue;
						}
						IFormattedRun childRun = GetNextRun(childRunStart);
						if (parts[2] == string.Empty)
						{
							yield return prefix + option + "/" + segment.Name + "/";
						}
						else if (childRun is ITableRun tableRun)
						{
							foreach (string autoCompleteOption in GetAutoCompleteOptions(prefix + option + "/" + segment.Name + "/", tableRun, parts.Skip(2).ToArray()))
							{
								yield return autoCompleteOption;
							}
						}
					}
					segmentOffset += segment.Length;
				}
			}
		}
	}

	public override StoredMetadata ExportMetadata(GameReferenceTables references, IMetadataInfo metadataInfo)
	{
		List<StoredAnchor> anchors = new List<StoredAnchor>();
		lock (threadlock)
		{
			foreach (KeyValuePair<int, string> kvp in anchorForAddress)
			{
				int key = kvp.Key;
				string value = kvp.Value;
				int address = key;
				string name = value;
				if (!name.StartsWith("misc.temp."))
				{
					int index = BinarySearch(address);
					if (index >= 0)
					{
						string format = runs[index].FormatString;
						ReferenceTable refTable = references?[name];
						string hash = ((refTable != null) ? StoredList.GenerateHash(new string[1] { refTable.Format }) : StoredList.GenerateHash(new string[1] { format }));
						anchors.Add(new StoredAnchor(address, name, format, hash));
					}
				}
			}
		}
		List<StoredUnmappedPointer> unmappedPointers = new List<StoredUnmappedPointer>();
		foreach (KeyValuePair<int, string> kvp2 in sourceToUnmappedName)
		{
			int key = kvp2.Key;
			string value2 = kvp2.Value;
			int address2 = key;
			string name2 = value2;
			unmappedPointers.Add(new StoredUnmappedPointer(address2, name2));
		}
		List<StoredMatchedWord> matchedWords = new List<StoredMatchedWord>();
		foreach (KeyValuePair<string, ISet<int>> kvp3 in this.matchedWords)
		{
			string name3 = kvp3.Key;
			foreach (int address3 in kvp3.Value)
			{
				WordRun run = GetNextRun(address3) as WordRun;
				matchedWords.Add(new StoredMatchedWord(address3, name3, run?.Length ?? 4, run?.ValueOffset ?? 0, run?.MultOffset ?? 1, run?.Note));
			}
		}
		List<StoredOffsetPointer> offsetPointers = pointerOffsets.Select((KeyValuePair<int, int> keyValuePair) => new StoredOffsetPointer(keyValuePair.Key, keyValuePair.Value)).ToList();
		List<StoredList> lists = new List<StoredList>();
		foreach (KeyValuePair<string, ValidationList> kvp4 in this.lists)
		{
			string name4 = kvp4.Key;
			IEnumerable<string> members = kvp4.Value.Select((string text, int i) => (!(i.ToString() == text)) ? text : null);
			IReadOnlyDictionary<int, string> comments = kvp4.Value.Comments;
			lists.Add(new StoredList(name4, members.ToList(), comments, kvp4.Value.StoredHash));
		}
		List<StoredUnmappedConstant> unmappedConstants = new List<StoredUnmappedConstant>();
		foreach (KeyValuePair<string, int> kvp5 in this.unmappedConstants)
		{
			string name5 = kvp5.Key;
			int value3 = kvp5.Value;
			unmappedConstants.Add(new StoredUnmappedConstant(name5, value3));
		}
		List<StoredGotoShortcut> gotoShortcuts = new List<StoredGotoShortcut>();
		foreach (GotoShortcutModel shortcut in GotoShortcuts)
		{
			gotoShortcuts.Add(new StoredGotoShortcut(shortcut.DisplayText, shortcut.ImageAnchor, shortcut.GotoAnchor));
		}
		return new StoredMetadata(anchors, unmappedPointers, matchedWords, offsetPointers, lists, unmappedConstants, gotoShortcuts, TableGroups.ToList(), metadataInfo, new StoredMetadataFields
		{
			FreeSpaceSearch = FreeSpaceStart,
			FreeSpaceBuffer = FreeSpaceBuffer,
			NextExportID = NextExportID,
			ShowRawIVByteForTrainer = ShowRawIVByteForTrainer,
			MetadataLayout = (metadataLayout ?? (anchors.Any((StoredAnchor anchor) => anchor.Format != null && anchor.Format.Contains("`tpte`")) ? "expansion" : null))
		});
	}

	/// <summary>
	/// This method might be called in parallel with the same changeToken
	/// </summary>
	public override SortedSpan<int> SearchForPointersToAnchor(ModelDelta changeToken, bool ignoreNoInfoPointers, params int[] addresses)
	{
		lock (threadlock)
		{
			if (sourcesForDestinations != null)
			{
				return SpanFromCache(changeToken, addresses);
			}
		}
		object lockObj = new object();
		SortedSpan<int> results = SortedSpan<int>.None;
		List<PointerRun> runsToAdd = new List<PointerRun>();
		int chunkLength = 65536;
		int groups = (int)Math.Ceiling((double)RawData.Length / (double)chunkLength);
		lock (threadlock)
		{
			Parallel.For(0, groups, (int group) =>
			{
				byte[] rawData = RawData;
				int val = chunkLength * (group + 1);
				val = Math.Min(val, rawData.Length);
				for (int i = chunkLength * group + 3; i < val; i++)
				{
					if (rawData[i] == 8 || rawData[i] == 9)
					{
						int value = ReadPointer(i - 3);
						if (Enumerable.Contains(addresses, value) && TryMakePointerAtAddress(changeToken, i - 3, ignoreNoInfoPointers, out PointerRun runToAdd))
						{
							lock (lockObj)
							{
								results = results.Add1(i - 3);
								if (runToAdd != null)
								{
									runsToAdd.Add(runToAdd);
								}
							}
						}
					}
				}
			});
		}
		lock (threadlock)
		{
			foreach (PointerRun newRun in runsToAdd)
			{
				if (ignoreNoInfoPointers)
				{
					ClearFormat(changeToken, newRun.Start, newRun.Length);
					ObserveRunWritten(changeToken, newRun);
				}
				else
				{
					int index = ~BinarySearch(newRun.Start);
					runs.Insert(index, newRun);
					changeToken.AddRun(newRun);
				}
			}
		}
		return results;
	}

	private SortedSpan<int> SearchForPointersInTables(ModelDelta changeToken, int address)
	{
		if (sourcesForDestinations != null || changeToken is TransientModelDelta)
		{
			return SortedSpan<int>.None;
		}
		List<int> results = new List<int>();
		lock (threadlock)
		{
			foreach (ITableRun run in All<ITableRun>())
			{
				int offset = 0;
				foreach (ArrayRunElementSegment seg in run.ElementContent)
				{
					if (seg.Type == ElementContentType.Pointer)
					{
						for (int i = 0; i < run.ElementCount; i++)
						{
							int source = run.Start + i * run.ElementLength + offset;
							if (ReadPointer(source) == address)
							{
								results.Add(source);
							}
						}
					}
					offset += seg.Length;
				}
			}
		}
		return new SortedSpan<int>(results);
	}

	private SortedSpan<int> SpanFromCache(ModelDelta token, params int[] destinations)
	{
		SortedSpan<int> results = SortedSpan<int>.None;
		foreach (int destination in destinations)
		{
			if (sourcesForDestinations.TryGetValue(destination, out SortedSpan<int> sources))
			{
				results = results.Add(sources);
			}
		}
		for (int j = 0; j < results.Count; j++)
		{
			if (!TryMakePointerAtAddress(token, results[j], ignoreNoInfoPointers: false, out PointerRun newRun))
			{
				results = results.Remove1(results[j]);
				j--;
			}
			else if (newRun != null)
			{
				int index = BinarySearch(newRun.Start);
				if (index >= 0)
				{
					token.RemoveRun(runs[index]);
					runs[index] = newRun;
				}
				else
				{
					index = ~index;
					InsertIndex(index, newRun);
				}
				token.AddRun(newRun);
			}
		}
		return results;
	}

	/// <summary>
	/// Returns true if the model is able to detect a valid pointer at that address.
	/// Returns a new pointer run to add if the valid pointer doesn't have a matching run yet.
	///
	/// This method can be called from a parellel context, so it doesn't make any changes to the runs collection.
	/// Instead, it returns a new pointer run if one needs to be added.
	///
	/// The read-only nature of the method means that it shouln't lock and can be called in parallel,
	/// but the caller is in charge of making sure the run collection doesn't change while this is working.
	/// </summary>
	private bool TryMakePointerAtAddress(ModelDelta changeToken, int address, bool ignoreNoInfoPointers, out PointerRun runToAdd)
	{
		runToAdd = null;
		int index = BinarySearch(address);
		if (index >= 0)
		{
			if (runs[index] is PointerRun)
			{
				return true;
			}
			if (runs[index] is ArrayRun arrayRun && arrayRun.ElementContent[0].Type == ElementContentType.Pointer)
			{
				return true;
			}
			if (runs[index] is NoInfoRun)
			{
				runToAdd = new PointerRun(address, runs[index].PointerSources);
				return true;
			}
			return false;
		}
		index = ~index;
		if (ignoreNoInfoPointers)
		{
			for (; index < runs.Count && runs[index] is PointerRun && GetNextRunUnthreaded(ReadPointer(runs[index].Start)) is NoInfoRun; index++)
			{
			}
		}
		if (index < runs.Count && runs[index].Start <= address + 3)
		{
			return false;
		}
		index--;
		if (ignoreNoInfoPointers)
		{
			while (index >= 0 && runs[index] is PointerRun && GetNextRunUnthreaded(ReadPointer(runs[index].Start)) is NoInfoRun)
			{
				index--;
			}
		}
		if (index >= 0 && runs[index].Start + runs[index].Length > address)
		{
			if (runs[index] is ArrayRun array)
			{
				ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(address);
				if (offsets.SegmentOffset == 0 && array.ElementContent[offsets.SegmentIndex].Type == ElementContentType.Pointer)
				{
					return true;
				}
			}
			return false;
		}
		runToAdd = new PointerRun(address);
		return true;
	}

	private static (string, string) SplitNameAndFormat(string text)
	{
		string name = text.Substring(1).Trim();
		string format = string.Empty;
		int split = -1;
		if (name.Contains('^' + "["))
		{
			split = name.IndexOf('^');
		}
		else if (name.Contains('['))
		{
			split = name.IndexOf('[');
		}
		else if (name.Contains('"'))
		{
			split = name.IndexOf('"');
		}
		else if (name.Contains('`'))
		{
			split = name.IndexOf('`');
		}
		if (split != -1)
		{
			format = name.Substring(split);
			name = name.Substring(0, split);
		}
		return (name, format);
	}

	private static ErrorInfo TryParseFormat(IDataModel model, string name, string format, int dataIndex, out IFormattedRun run)
	{
		run = new NoInfoRun(dataIndex);
		IFormattedRun existingRun = model.GetNextRun(dataIndex);
		if (existingRun.Start == run.Start)
		{
			run = run.MergeAnchor(existingRun.PointerSources);
		}
		if (dataIndex >= model.Count || dataIndex < 0)
		{
			return new ErrorInfo($"{name} cannot start at 0x{dataIndex:X6}, which is outside the file size ({model.Count:X6}).");
		}
		if (format == string.Empty)
		{
			return ErrorInfo.NoError;
		}
		if (model is PokemonModel pModel)
		{
			lock (pModel.threadlock)
			{
				return model.FormatRunFactory.GetStrategy(format)?.TryParseData(model, name, dataIndex, ref run) ?? new ErrorInfo("Format " + format + " was not understood.");
			}
		}
		return model.FormatRunFactory.GetStrategy(format)?.TryParseData(model, name, dataIndex, ref run) ?? new ErrorInfo("Format " + format + " was not understood.");
	}

	private static ErrorInfo ValidateAnchorNameAndFormat(IDataModel model, IFormattedRun runToWrite, string name, string format, int dataIndex, bool allowAnchorOverwrite = false)
	{
		IFormattedRun existingRun = model.GetNextRun(dataIndex);
		IFormattedRun nextAnchor = model.GetNextAnchor(dataIndex + 1);
		if (name.ToLower() == "null")
		{
			return new ErrorInfo("'null' is a reserved word and cannot be used as an anchor name.");
		}
		if (name == string.Empty && existingRun.Start != dataIndex)
		{
			return new ErrorInfo("An anchor with nothing pointing to it must have a name.");
		}
		if (name == string.Empty)
		{
			SortedSpan<int> pointerSources = existingRun.PointerSources;
			if ((pointerSources == null || pointerSources.Count == 0) && format != string.Empty)
			{
				return new ErrorInfo("An anchor with nothing pointing to it must have a name.");
			}
		}
		if (!allowAnchorOverwrite && nextAnchor.Start < runToWrite.Start + runToWrite.Length)
		{
			return new ErrorInfo("An existing anchor starts at " + nextAnchor.Start.ToAddress() + ", before the new one ends.");
		}
		if (!Enumerable.All(name, (char c) => char.IsLetterOrDigit(c) || "._".Contains(c)))
		{
			return new ErrorInfo("Anchor names must contain only letters, numbers, dots, and underscores.");
		}
		if (runToWrite.Start + runToWrite.Length > model.Count)
		{
			return new ErrorInfo("Anchor format must not go past the end of the file.");
		}
		return ErrorInfo.NoError;
	}

	private void RemoveAnchorByName(ModelDelta changeToken, string anchorName)
	{
		int index = BinarySearch(addressForAnchor[anchorName]);
		IFormattedRun oldAnchor = runs[index];
		changeToken.RemoveRun(oldAnchor);
		runs.RemoveAt(index);
		string oldAnchorName = anchorForAddress[oldAnchor.Start];
		foreach (int source in oldAnchor.PointerSources ?? SortedSpan<int>.None)
		{
			WriteValue(changeToken, source, 0);
			sourceToUnmappedName[source] = oldAnchorName;
			changeToken.AddUnmappedPointer(source, oldAnchorName);
		}
		unmappedNameToSources[oldAnchorName] = oldAnchor.PointerSources;
		string nameToRemove = anchorForAddress[oldAnchor.Start];
		addressForAnchor.Remove(nameToRemove);
		anchorForAddress.Remove(oldAnchor.Start);
		changeToken.RemoveName(oldAnchor.Start, nameToRemove);
	}

	/// <summary>
	/// if there are unmapped sources trying to point to this name, point them at the new anchor
	/// </summary>
	/// <returns>
	/// The list of sources that point at the new anchor
	/// </returns>
	private SortedSpan<int> GetSourcesPointingToNewAnchor(ModelDelta changeToken, string anchorName, IFormattedRun run, bool seekPointers)
	{
		if (!addressForAnchor.TryGetValue(anchorName, out var location))
		{
			return SortedSpan<int>.None;
		}
		if (!unmappedNameToSources.TryGetValue(anchorName, out SortedSpan<int> sources))
		{
			if (seekPointers)
			{
				return SearchForPointersToAnchor(changeToken, false, location);
			}
			return SortedSpan<int>.None;
		}
		SortedSpan<int> sourcesDirectlyToThis = sources;
		foreach (int source in sources)
		{
			int index = BinarySearch(source);
			if ((index < 0 || !(runs[index] is ITableRun)) && index < 0 && runs[~index - 1] is ITableRun array2)
			{
				array2.ConvertByteOffsetToArrayOffset(source);
			}
			changeToken.RemoveUnmappedPointer(source, anchorName);
			sourceToUnmappedName.Remove(source);
			int offset = 0;
			if (run is ArrayRun { SupportsInnerPointers: not false } array3)
			{
				offset = (ReadValue(source) * array3.ElementLength).LimitToRange(0, array3.Length);
				if (offset != 0)
				{
					sourcesDirectlyToThis = sourcesDirectlyToThis.Remove1(source);
				}
			}
			if (changeToken is NoDataChangeDeltaModel)
			{
				WritePointer(new ModelDelta(), source, location + offset);
			}
			else
			{
				WritePointer(changeToken, source, location + offset);
			}
		}
		unmappedNameToSources.Remove(anchorName);
		return sourcesDirectlyToThis;
	}

	private T MoveRun<T>(ModelDelta changeToken, T run, int length, int newStart) where T : IFormattedRun
	{
		return MoveRun(changeToken, run, length, newStart, run.Start, length);
	}

	/// <param name="bodyStart">The start of all the data that is moving (a script moves all of its sections at once, and each section is moved as its own run).</param>
	/// <param name="bodyLength">The length of all the data that is moving.</param>
	private T MoveRun<T>(ModelDelta changeToken, T run, int length, int newStart, int bodyStart, int bodyLength) where T : IFormattedRun
	{
		string logName = run.Start.ToAddress();
		if (anchorForAddress.TryGetValue(run.Start, out string existingAnchorName))
		{
			logName = existingAnchorName;
		}
		RaiseLogMessage($"Moving {run.GetType().Name} {logName} to {newStart.ToAddress()}");
		foreach (int source in run.PointerSources?.ToList() ?? new List<int>())
		{
			if (run.Start < source && source < run.Start + run.Length)
			{
				run = (T)run.RemoveSource(source);
				int start = run.Start;
				SortedSpan<int> pointerSources = run.PointerSources.Add1(source + newStart - run.Start);
				run = (T)run.Duplicate(start, pointerSources);
			}
			WritePointer(changeToken, source, newStart);
		}
		if (run is ArrayRun { SupportsInnerPointers: not false } tableRun)
		{
			for (int i = 1; i < tableRun.ElementCount; i++)
			{
				foreach (int source2 in tableRun.PointerSourcesForInnerElements[i])
				{
					WritePointer(changeToken, source2, newStart + i * tableRun.ElementLength);
				}
			}
		}
		if (run is IScriptStartRun)
		{
			while (true)
			{
				IFormattedRun nextRun = GetNextRun(run.Start + 1);
				if (nextRun.Start >= run.Start + length)
				{
					break;
				}
				if (nextRun is IScriptStartRun sRun)
				{
					MoveRun(changeToken, sRun, 1, newStart + sRun.Start - run.Start, bodyStart, bodyLength);
				}
				else
				{
					ClearFormatAndAnchors(changeToken, nextRun.Start, nextRun.Length);
				}
			}
			foreach (int source3 in run.PointerSources?.ToList() ?? new List<int>())
			{
				if (bodyStart <= source3 && source3 < bodyStart + bodyLength)
				{
					run = (T)run.RemoveSource(source3);
				}
			}
		}
		for (int j = 0; j < length; j++)
		{
			changeToken.ChangeData(this, newStart + j, RawData[run.Start + j]);
			changeToken.ChangeData(this, run.Start + j, byte.MaxValue);
		}
		SortedSpan<int> pointerSources2 = run.PointerSources;
		T newRun = (T)run.Duplicate(newStart, pointerSources2);
		if (newRun is ITableRun array)
		{
			UpdateAnchorsFromArrayMove(changeToken, (ITableRun)(object)run, array);
		}
		int index = BinarySearch(run.Start);
		if (index >= 0)
		{
			changeToken.RemoveRun(runs[index]);
			RemoveIndex(index);
		}
		int newIndex = BinarySearch(newStart);
		InsertIndex(~newIndex, newRun);
		changeToken.AddRun(newRun);
		if (~newIndex < index)
		{
			index++;
		}
		if (anchorForAddress.TryGetValue(run.Start, out string name))
		{
			addressForAnchor[name] = newRun.Start;
			anchorForAddress.Remove(run.Start);
			anchorForAddress[newRun.Start] = name;
			changeToken.RemoveName(run.Start, name);
			changeToken.AddName(newRun.Start, name);
		}
		return newRun;
	}

	private bool CanSafelyUse(int rangeStart, int rangeEnd)
	{
		IFormattedRun nextRun = GetNextRun(rangeStart);
		if (nextRun.Start == rangeStart && nextRun.Length == 0)
		{
			nextRun = GetNextRun(rangeStart + 1);
		}
		if (nextRun.Start < rangeEnd)
		{
			return false;
		}
		if (rangeEnd >= RawData.Length)
		{
			return false;
		}
		for (int i = rangeStart; i < rangeEnd; i++)
		{
			if (RawData[i] != byte.MaxValue && RawData[i] != 0)
			{
				return false;
			}
		}
		return true;
	}

	public override void AppendTableGroup(ModelDelta token, string groupName, IReadOnlyList<string> tableNames, string hash)
	{
		if (!TableGroups.Any((TableGroup group) => tableNames.Any(group.Tables.Contains)))
		{
			TableGroups.Add(new TableGroup(groupName, tableNames, hash));
		}
	}

	public override IReadOnlyList<TableGroup> GetTableGroups(string tableName)
	{
		if (!addressForAnchor.TryGetValue(tableName, out var address))
		{
			if (!lists.TryGetValue(tableName, out ValidationList _))
			{
				return null;
			}
			ArrayRun firstTable = Arrays.FirstOrDefault((ArrayRun array) => array.LengthFromAnchor == tableName);
			if (firstTable == null)
			{
				return null;
			}
			address = firstTable.Start;
		}
		if (!(GetNextRun(address) is ArrayRun run) || run.Start != address)
		{
			return null;
		}
		List<ArrayRun> list2 = this.GetRelatedArrays(run).Distinct().ToList();
		List<string> others = new List<string>();
		List<TableGroup> groups = new List<TableGroup>();
		foreach (ArrayRun arrayRun in list2)
		{
			if (!anchorForAddress.TryGetValue(arrayRun.Start, out string arrayName))
			{
				continue;
			}
			List<TableGroup> matchingGroups = TableGroups.Where((TableGroup group) => group.Tables.Any((string table) => table.Split("|")[0] == arrayName)).ToList();
			foreach (TableGroup matchingGroup in matchingGroups)
			{
				if (!groups.Contains(matchingGroup))
				{
					groups.Add(matchingGroup);
				}
			}
			if (matchingGroups.Count == 0)
			{
				others.Add(arrayName);
			}
		}
		if (others.Count > 0)
		{
			others.Sort();
			groups.Add(new TableGroup("Other", others));
		}
		return groups;
	}
}
