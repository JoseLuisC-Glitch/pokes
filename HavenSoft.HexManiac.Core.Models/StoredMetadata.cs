using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class StoredMetadata
{
	public const string ExpansionLayout = "expansion";

	private string currentItem;

	private string currentItemName;

	private string currentItemFormat;

	private string currentItemImage;

	private string currentItemDestination;

	private string currentItemHash;

	private List<string> currentItemChildren;

	private Dictionary<int, string> currentItemChildrenComments;

	private bool continueCurrentItemIndex;

	private int currentItemLength = -1;

	private int currentItemAddress = -1;

	private int currentItemValue = -1;

	private int currentItemOffset = int.MinValue;

	private int currentItemMultOffset = 1;

	private string currentItemNote;

	public IReadOnlyList<StoredAnchor> NamedAnchors { get; }

	public IReadOnlyList<StoredUnmappedPointer> UnmappedPointers { get; }

	public IReadOnlyList<StoredMatchedWord> MatchedWords { get; }

	public IReadOnlyList<StoredOffsetPointer> OffsetPointers { get; }

	public IReadOnlyList<StoredList> Lists { get; }

	public IReadOnlyList<StoredUnmappedConstant> UnmappedConstants { get; }

	public IReadOnlyList<StoredGotoShortcut> GotoShortcuts { get; }

	public IReadOnlyList<TableGroup> TableGroups { get; }

	public string Version { get; }

	public int NextExportID { get; }

	public int FreeSpaceSearch { get; } = -1;

	public int FreeSpaceBuffer { get; } = -1;

	public bool ShowRawIVByteForTrainer { get; }

	/// <summary>
	/// Optional '[General] MetadataLayout' marker (CUBHMA 0.7.3+). "expansion" means the TOML describes a pokeemerald-expansion build (like CUBE).
	/// Older builds ignore the line (it is neither a known key nor a numbered list entry), and TOMLs without it behave exactly as before.
	/// Unknown values are kept as they are when the TOML is saved again.
	/// </summary>
	public string MetadataLayout { get; }

	public bool IsEmpty
	{
		get
		{
			if (NamedAnchors.Count == 0 && UnmappedPointers.Count == 0 && Lists.Count == 0)
			{
				return TableGroups.Count == 0;
			}
			return false;
		}
	}

	/// <summary>
	/// True when this metadata describes a pokeemerald-expansion build (like CUBE): its trainer parties are `tpte` runs.
	/// Such a ROM still has the game code of the game it was built from, but the vanilla reference tables don't describe it:
	/// the "upgrade to the new HMA version" step must not lay the vanilla tables over it.
	/// </summary>
	public bool DescribesExpansionLayout
	{
		get
		{
			if (!string.Equals(MetadataLayout, "expansion", StringComparison.OrdinalIgnoreCase))
			{
				return NamedAnchors.Any((StoredAnchor anchor) => anchor.Format != null && anchor.Format.Contains("`tpte`"));
			}
			return true;
		}
	}

	/// <summary>
	/// When a TOML from an older HMA version is opened, HMA lays the newest vanilla metadata over it ("version upgrade").
	/// That is only safe for a TOML that describes the vanilla layout. Returns why this TOML must be kept as it is instead,
	/// or null when the (non-destructive) vanilla upgrade may run.
	/// </summary>
	/// <param name="defaultMetadatas">The vanilla default metadata for the ROM's game code (the upgrade's source).</param>
	public string ReasonToKeepAsIs(IEnumerable<StoredMetadata> defaultMetadatas)
	{
		if (DescribesExpansionLayout)
		{
			return "it describes an expansion (CUBE) layout";
		}
		if (!string.IsNullOrEmpty(MetadataLayout))
		{
			return "its MetadataLayout is '" + MetadataLayout + "'";
		}
		HashSet<string> defaultGroupNames = new HashSet<string>(from @group in (defaultMetadatas ?? Enumerable.Empty<StoredMetadata>()).SelectMany((StoredMetadata md) => md.TableGroups)
			select @group.GroupName);
		List<string> userGroups = (from @group in TableGroups
			where !defaultGroupNames.Contains(@group.GroupName) || !@group.HashMatches
			select @group.GroupName).Distinct().ToList();
		if (userGroups.Count > 0)
		{
			return "it has user-defined table groups (" + string.Join(", ", userGroups.Take(4)) + ((userGroups.Count > 4) ? ", ..." : string.Empty) + ")";
		}
		return null;
	}

	public StoredMetadata(IReadOnlyList<StoredAnchor> anchors, IReadOnlyList<StoredUnmappedPointer> unmappedPointers, IReadOnlyList<StoredMatchedWord> matchedWords, IReadOnlyList<StoredOffsetPointer> offsetPointers, IReadOnlyList<StoredList> lists, IReadOnlyList<StoredUnmappedConstant> unmappedConstants, IMetadataInfo generalInfo, int freeSpaceSearch, int freeSpaceBuffer, int nextExportID)
		: this(anchors, unmappedPointers, matchedWords, offsetPointers, lists, unmappedConstants, null, null, generalInfo, new StoredMetadataFields
		{
			FreeSpaceSearch = freeSpaceSearch,
			FreeSpaceBuffer = freeSpaceBuffer,
			NextExportID = nextExportID
		})
	{
	}

	public StoredMetadata(IReadOnlyList<StoredAnchor> anchors, IReadOnlyList<StoredUnmappedPointer> unmappedPointers, IReadOnlyList<StoredMatchedWord> matchedWords, IReadOnlyList<StoredOffsetPointer> offsetPointers, IReadOnlyList<StoredList> lists, IReadOnlyList<StoredUnmappedConstant> unmappedConstants, IReadOnlyList<StoredGotoShortcut> gotoShortcuts, IMetadataInfo generalInfo, StoredMetadataFields fields)
		: this(anchors, unmappedPointers, matchedWords, offsetPointers, lists, unmappedConstants, gotoShortcuts, null, generalInfo, fields)
	{
	}

	public StoredMetadata(IReadOnlyList<StoredAnchor> anchors = null, IReadOnlyList<StoredUnmappedPointer> unmappedPointers = null, IReadOnlyList<StoredMatchedWord> matchedWords = null, IReadOnlyList<StoredOffsetPointer> offsetPointers = null, IReadOnlyList<StoredList> lists = null, IReadOnlyList<StoredUnmappedConstant> unmappedConstants = null, IReadOnlyList<StoredGotoShortcut> gotoShortcuts = null, IReadOnlyList<TableGroup> tableGroups = null, IMetadataInfo generalInfo = null, StoredMetadataFields fields = null)
	{
		NamedAnchors = anchors ?? new List<StoredAnchor>();
		UnmappedPointers = unmappedPointers ?? new List<StoredUnmappedPointer>();
		MatchedWords = matchedWords ?? new List<StoredMatchedWord>();
		OffsetPointers = offsetPointers ?? new List<StoredOffsetPointer>();
		Lists = lists ?? new List<StoredList>();
		UnmappedConstants = unmappedConstants ?? new List<StoredUnmappedConstant>();
		GotoShortcuts = gotoShortcuts ?? new List<StoredGotoShortcut>();
		TableGroups = tableGroups ?? new List<TableGroup>();
		Version = generalInfo?.VersionNumber;
		if (fields == null)
		{
			fields = new StoredMetadataFields();
		}
		FreeSpaceSearch = fields.FreeSpaceSearch;
		FreeSpaceBuffer = fields.FreeSpaceBuffer;
		NextExportID = fields.NextExportID;
		ShowRawIVByteForTrainer = fields.ShowRawIVByteForTrainer;
		MetadataLayout = fields.MetadataLayout;
	}

	public StoredMetadata(string[] lines)
	{
		List<StoredAnchor> anchors = new List<StoredAnchor>();
		List<StoredUnmappedPointer> pointers = new List<StoredUnmappedPointer>();
		List<StoredMatchedWord> matchedWords = new List<StoredMatchedWord>();
		List<StoredOffsetPointer> offsetPointers = new List<StoredOffsetPointer>();
		List<StoredList> lists = new List<StoredList>();
		List<StoredUnmappedConstant> unmappedConstants = new List<StoredUnmappedConstant>();
		List<StoredGotoShortcut> gotoShortcuts = new List<StoredGotoShortcut>();
		List<TableGroup> tableGroups = new List<TableGroup>();
		foreach (string line in lines)
		{
			string cleanLine = line.Split('#').First().Trim();
			if (cleanLine == string.Empty)
			{
				continue;
			}
			if (cleanLine.StartsWith("["))
			{
				CloseCurrentItem(anchors, pointers, matchedWords, offsetPointers, lists, unmappedConstants, gotoShortcuts, tableGroups);
				currentItem = cleanLine;
				continue;
			}
			if (cleanLine.StartsWith("]"))
			{
				continueCurrentItemIndex = false;
				continue;
			}
			if (continueCurrentItemIndex)
			{
				if (cleanLine.EndsWith(","))
				{
					cleanLine = cleanLine.Substring(0, cleanLine.Length - 1);
				}
				currentItemChildren.Add(cleanLine.Replace("'''", string.Empty));
				string elementEnd = line.Split("'''").Last();
				if (elementEnd.Contains("#"))
				{
					if (currentItemChildrenComments == null)
					{
						currentItemChildrenComments = new Dictionary<int, string>();
					}
					currentItemChildrenComments[currentItemChildren.Count - 1] = elementEnd.Split("#")[1].Trim();
				}
				continue;
			}
			if (cleanLine.StartsWith("Address = 0x"))
			{
				int start = cleanLine.IndexOf("x") + 1;
				currentItemAddress = int.Parse(cleanLine.Substring(start), NumberStyles.HexNumber);
			}
			if (cleanLine.StartsWith("Offset = 0x"))
			{
				int start2 = cleanLine.IndexOf("x") + 1;
				currentItemOffset = int.Parse(cleanLine.Substring(start2), NumberStyles.HexNumber);
			}
			else if (cleanLine.StartsWith("Offset = "))
			{
				int start3 = cleanLine.IndexOf(" = ") + 3;
				currentItemOffset = int.Parse(cleanLine.Substring(start3));
			}
			else if (cleanLine.StartsWith("MultOffset = "))
			{
				int start4 = cleanLine.IndexOf(" = ") + 3;
				currentItemMultOffset = int.Parse(cleanLine.Substring(start4));
			}
			if (cleanLine.StartsWith("Length = "))
			{
				int start5 = cleanLine.IndexOf(" = ") + 3;
				currentItemLength = int.Parse(cleanLine.Substring(start5));
			}
			if (cleanLine.StartsWith("Name = '''"))
			{
				currentItemName = cleanLine.Split("'''")[1];
			}
			if (cleanLine.StartsWith("Value = 0x"))
			{
				int start6 = cleanLine.IndexOf("x") + 1;
				currentItemValue = int.Parse(cleanLine.Substring(start6), NumberStyles.HexNumber);
			}
			else if (cleanLine.StartsWith("Value = "))
			{
				int start7 = cleanLine.IndexOf(" = ") + 3;
				currentItemValue = int.Parse(cleanLine.Substring(start7));
			}
			if (cleanLine.StartsWith("Format = '''"))
			{
				currentItemFormat = cleanLine.Split("'''")[1];
			}
			if (cleanLine.StartsWith("DefaultHash = '''"))
			{
				currentItemHash = cleanLine.Split("'''")[1];
			}
			if (cleanLine.StartsWith("Note = '''"))
			{
				currentItemNote = cleanLine.Split("'''")[1];
			}
			else if (cleanLine.StartsWith("Image = '''"))
			{
				currentItemImage = cleanLine.Split("'''")[1];
			}
			else if (cleanLine.StartsWith("Destination ="))
			{
				currentItemDestination = cleanLine.Split("=")[1].Trim('\'', ' ');
			}
			if (cleanLine.StartsWith("ApplicationVersion = '''"))
			{
				Version = cleanLine.Split("'''")[1];
			}
			if (cleanLine.StartsWith("NextExportID = '''") && int.TryParse(cleanLine.Split("'''")[1], out var neid))
			{
				NextExportID = neid;
			}
			if (cleanLine.StartsWith("FreeSpaceSearch = '''") && int.TryParse(cleanLine.Split("'''")[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var fss))
			{
				FreeSpaceSearch = fss;
			}
			if (cleanLine.StartsWith("FreeSpaceBuffer = '''") && int.TryParse(cleanLine.Split("'''")[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var fsb))
			{
				FreeSpaceBuffer = fsb;
			}
			if (cleanLine.StartsWith("MetadataLayout = '''"))
			{
				string layout = cleanLine.Split("'''")[1].Trim();
				MetadataLayout = ((layout.Length == 0) ? null : layout);
			}
			if (cleanLine.StartsWith("ShowRawIVByteForTrainer =") && bool.TryParse(cleanLine.Split("=")[1].Trim(), out var showRawIV))
			{
				ShowRawIVByteForTrainer = showRawIV;
			}
			if (cleanLine.Contains('=') && cleanLine.Split('=')[0].Trim().TryParseInt(out var currentItemIndex))
			{
				if (currentItemChildren == null)
				{
					currentItemChildren = new List<string>();
				}
				while (currentItemChildren.Count < currentItemIndex)
				{
					currentItemChildren.Add(null);
				}
				if (!cleanLine.Split("'''")[0].Contains("["))
				{
					int elementStart = cleanLine.IndexOf("'''") + 3;
					int elementLength = cleanLine.Substring(elementStart).IndexOf("'''");
					if (elementStart > 3 && elementLength > 0)
					{
						currentItemChildren.Add(cleanLine.Substring(elementStart, elementLength));
					}
				}
				else if (cleanLine.EndsWith("]"))
				{
					string lineList = cleanLine.Substring(cleanLine.IndexOf("[") + 1);
					lineList = lineList.Substring(0, lineList.LastIndexOf("]"));
					string[] array = lineList.Split(',');
					foreach (string element in array)
					{
						currentItemChildren.Add(element.Replace("'''", string.Empty));
					}
				}
				else if (cleanLine.EndsWith("["))
				{
					continueCurrentItemIndex = true;
				}
			}
			string endOfLine = line.Split("'''").Last();
			if (endOfLine.Contains("#") && currentItemChildren != null)
			{
				if (currentItemChildrenComments == null)
				{
					currentItemChildrenComments = new Dictionary<int, string>();
				}
				currentItemChildrenComments[currentItemChildren.Count - 1] = endOfLine.Split("#")[1].Trim();
			}
		}
		CloseCurrentItem(anchors, pointers, matchedWords, offsetPointers, lists, unmappedConstants, gotoShortcuts, tableGroups);
		NamedAnchors = anchors;
		UnmappedPointers = pointers;
		MatchedWords = matchedWords;
		OffsetPointers = offsetPointers;
		UnmappedConstants = unmappedConstants;
		Lists = lists;
		GotoShortcuts = gotoShortcuts;
		TableGroups = tableGroups;
	}

	/// <summary>
	/// Compares to version strings, in the format major.minor.update.release
	/// </summary>
	/// <returns>True if the previous verison is less than the current version.</returns>
	public static bool NeedVersionUpdate(string previousVersion, string currentVersion)
	{
		if (currentVersion == null)
		{
			return false;
		}
		if (previousVersion == null)
		{
			return true;
		}
		if (previousVersion.StartsWith("v"))
		{
			previousVersion = previousVersion.Substring(1);
		}
		while (currentVersion.Contains("v"))
		{
			currentVersion = currentVersion.Substring(1);
		}
		while (previousVersion.Count((char c) => c == '.') < currentVersion.Count((char c) => c == '.'))
		{
			previousVersion += ".0";
		}
		while (currentVersion.Count((char c) => c == '.') < previousVersion.Count((char c) => c == '.'))
		{
			currentVersion += ".0";
		}
		string[] previousParts = previousVersion.Split('.');
		string[] currentParts = currentVersion.Split('.');
		for (int i = 0; i < previousParts.Length; i++)
		{
			if (!int.TryParse(previousParts[i], out var previous))
			{
				return false;
			}
			if (!int.TryParse(currentParts[i], out var current))
			{
				return false;
			}
			if (previous < current)
			{
				return true;
			}
			if (previous > current)
			{
				return false;
			}
		}
		return false;
	}

	public string[] Serialize()
	{
		List<string> lines = new List<string> { "[General]" };
		if (Version != null)
		{
			lines.Add("ApplicationVersion = '''" + Version + "'''");
		}
		lines.Add($"FreeSpaceSearch = '''{FreeSpaceSearch:X6}'''");
		lines.Add($"FreeSpaceBuffer = '''{FreeSpaceBuffer:X3}'''");
		lines.Add($"NextExportID = '''{NextExportID}'''");
		lines.Add($"ShowRawIVByteForTrainer = {ShowRawIVByteForTrainer}");
		if (!string.IsNullOrEmpty(MetadataLayout))
		{
			lines.Add("MetadataLayout = '''" + MetadataLayout + "'''");
		}
		lines.Add(string.Empty);
		lines.Add("#################################");
		foreach (StoredAnchor anchor in NamedAnchors)
		{
			lines.Add("[[NamedAnchors]]");
			lines.Add("Name = '''" + anchor.Name + "'''");
			lines.Add($"Address = 0x{anchor.Address:X6}");
			lines.Add("Format = '''" + anchor.Format + "'''");
			lines.Add($"DefaultHash = '''{anchor.Hash:X8}'''");
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (StoredUnmappedPointer pointer in UnmappedPointers)
		{
			lines.Add("[[UnmappedPointers]]");
			lines.Add("Name = '''" + pointer.Name + "'''");
			lines.Add($"Address = 0x{pointer.Address:X6}");
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (StoredMatchedWord word in MatchedWords)
		{
			lines.Add("[[MatchedWords]]");
			lines.Add("Name = '''" + word.Name + "'''");
			lines.Add($"Address = 0x{word.Address:X6}");
			lines.Add($"Length = {word.Length}");
			if (word.AddOffset != 0)
			{
				lines.Add($"Offset = {word.AddOffset}");
			}
			if (word.MultOffset != 1)
			{
				lines.Add($"MultOffset = {word.MultOffset}");
			}
			if (word.Note != null)
			{
				lines.Add("Note = '''" + word.Note + "'''");
			}
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (StoredOffsetPointer offsetPointer in OffsetPointers)
		{
			lines.Add("[[OffsetPointer]]");
			lines.Add($"Address = 0x{offsetPointer.Address:X6}");
			lines.Add($"Offset = 0x{offsetPointer.Offset:X6}");
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (StoredList list in Lists)
		{
			list.AppendContents(lines);
		}
		lines.Add("#################################");
		foreach (StoredUnmappedConstant constant in UnmappedConstants)
		{
			lines.Add("[[UnmappedConstant]]");
			lines.Add("Name = '''" + constant.Name + "'''");
			lines.Add($"Value = 0x{constant.Value:X8}");
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (StoredGotoShortcut shortcut in GotoShortcuts)
		{
			lines.Add("[[GotoShortcut]]");
			lines.Add("Name = '''" + shortcut.Display + "'''");
			lines.Add("Image = '''" + shortcut.Image + "'''");
			lines.Add("Destination = '''" + shortcut.Anchor + "'''");
			lines.Add(string.Empty);
		}
		lines.Add("#################################");
		foreach (TableGroup group in TableGroups)
		{
			lines.Add("[[TableGroup]]");
			lines.Add("Name = '''" + group.GroupName + "'''");
			lines.Add($"DefaultHash = '''{group.Hash:X8}'''");
			lines.Add("0 = [");
			foreach (string table in group.Tables)
			{
				lines.Add("   '''" + table + "''',");
			}
			lines.Add("]");
			lines.Add(string.Empty);
		}
		return lines.ToArray();
	}

	private void CloseCurrentItem(IList<StoredAnchor> anchors, IList<StoredUnmappedPointer> pointers, IList<StoredMatchedWord> matchedWords, IList<StoredOffsetPointer> offsetPointers, IList<StoredList> lists, IList<StoredUnmappedConstant> unmappedConstants, IList<StoredGotoShortcut> gotoShortcuts, IList<TableGroup> tableGroups)
	{
		if (currentItem == "[[UnmappedPointers]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has an UnmappedPointer that didn't specify a name!");
			}
			if (currentItemAddress == -1)
			{
				throw new ArgumentOutOfRangeException("The Metadata file has an UnmappedPointer that didn't specify an Address!");
			}
			pointers.Add(new StoredUnmappedPointer(currentItemAddress, currentItemName));
		}
		if (currentItem == "[[NamedAnchors]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has a NamedAnchor that didn't specify a name!");
			}
			if (currentItemAddress == -1)
			{
				throw new ArgumentOutOfRangeException("The Metadata file has a NamedAnchor that didn't specify an Address!");
			}
			anchors.Add(new StoredAnchor(currentItemAddress, currentItemName, currentItemFormat, currentItemHash));
		}
		if (currentItem == "[[MatchedWords]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has a MatchedWords that didn't specify a Name!");
			}
			if (currentItemAddress == -1)
			{
				throw new ArgumentOutOfRangeException("The Metadata file has a MatchedWord that didn't specify an Address!");
			}
			if (currentItemLength == -1)
			{
				currentItemLength = 4;
			}
			if (currentItemOffset == int.MinValue)
			{
				currentItemOffset = 0;
			}
			matchedWords.Add(new StoredMatchedWord(currentItemAddress, currentItemName, currentItemLength, currentItemOffset, currentItemMultOffset, currentItemNote));
		}
		if (currentItem == "[[OffsetPointer]]")
		{
			if (currentItemAddress == -1)
			{
				throw new ArgumentOutOfRangeException("The Metadata file has an OffsetPointer that didn't specify an Address!");
			}
			if (currentItemOffset == int.MinValue)
			{
				throw new ArgumentOutOfRangeException("The Metadata file has an OffsetPointer that didn't specify an Offset!");
			}
			offsetPointers.Add(new StoredOffsetPointer(currentItemAddress, currentItemOffset));
		}
		if (currentItem == "[[List]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has a list that didn't specify a name!");
			}
			if (currentItemChildren == null)
			{
				throw new ArgumentNullException("List " + currentItemName + " didn't specify any children!");
			}
			lists.Add(new StoredList(currentItemName, currentItemChildren, currentItemChildrenComments, currentItemHash));
		}
		if (currentItem == "[[UnmappedConstant]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has an unmapped constant that didn't specify a name!");
			}
			if (currentItemValue == -1)
			{
				throw new ArgumentNullException("Unmapped Constant " + currentItemName + " didn't specify a value!");
			}
			unmappedConstants.Add(new StoredUnmappedConstant(currentItemName, currentItemValue));
		}
		if (currentItem == "[[GotoShortcut]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has a Goto Shortcut that didn't specify a Name!");
			}
			if (currentItemImage == null)
			{
				throw new ArgumentNullException("Goto Shortcut " + currentItemName + " didn't specify an Image!");
			}
			if (currentItemDestination == null)
			{
				throw new ArgumentNullException("Goto Shortcut " + currentItemName + " didn't specify a Destination!");
			}
			gotoShortcuts.Add(new StoredGotoShortcut(currentItemName, currentItemImage, currentItemDestination));
		}
		if (currentItem == "[[TableGroup]]")
		{
			if (currentItemName == null)
			{
				throw new ArgumentNullException("The Metadata file has a TableGroup that didn't specify a name!");
			}
			if (currentItemChildren == null)
			{
				throw new ArgumentNullException("TableGroup " + currentItemName + " didn't specify any children!");
			}
			tableGroups.Add(new TableGroup(currentItemName, currentItemChildren, currentItemHash));
		}
		currentItem = null;
		currentItemName = null;
		currentItemFormat = null;
		currentItemAddress = -1;
		currentItemValue = -1;
		currentItemOffset = int.MinValue;
		currentItemMultOffset = 1;
		currentItemLength = -1;
		continueCurrentItemIndex = false;
		currentItemChildren = null;
		currentItemChildrenComments = null;
		currentItemNote = null;
		currentItemImage = null;
		currentItemDestination = null;
		currentItemHash = null;
	}
}
