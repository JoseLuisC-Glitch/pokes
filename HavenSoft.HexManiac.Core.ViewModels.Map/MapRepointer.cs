using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class MapRepointer : ViewModelCore
{
	public const int MaxMapsPerBank = 127;

	public const string MapBankFullError = "Banks cannot have more than 127 maps.";

	public const string MapLayoutMissing = "Cannot create a new map when data.maps.layouts is missing.";

	private readonly Format format;

	private readonly IFileSystem fileSystem;

	private readonly IEditableViewPort viewPort;

	private readonly IDataModel model;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly int mapID;

	private readonly Action refreshHeader;

	private StubCommand repointLayout;

	private StubCommand repointBorderBlock;

	private StubCommand repointBlockMap;

	private StubCommand repointPrimaryBlockset;

	private StubCommand repointSecondaryBlockset;

	private StubCommand repointPrimaryTileset;

	private StubCommand repointSecondaryTileset;

	private StubCommand expandPrimaryTileset;

	private StubCommand expandSecondaryTileset;

	private StubCommand repointPrimaryBlocks;

	private StubCommand repointSecondaryBlocks;

	private StubCommand expandPrimaryBlocks;

	private StubCommand expandSecondaryBlocks;

	private StubCommand repointPrimaryPalette;

	private StubCommand repointSecondaryPalette;

	private StubCommand expandPrimaryPalette;

	private StubCommand expandSecondaryPalette;

	private StubCommand createPrimaryTilesetAnimations;

	private StubCommand createSecondaryTilesetAnimations;

	private StubCommand duplicateMap;

	public ICommand RepointLayout => StubCommand(ref repointLayout, ExecuteRepointLayout, CanRepointLayout);

	public ICommand RepointBorderBlock => StubCommand(ref repointBorderBlock, ExecuteRepointBorderBlock, CanRepointBorderBlock);

	public ICommand RepointBlockMap => StubCommand(ref repointBlockMap, ExecuteRepointBlockMap, CanRepointBlockMap);

	public ICommand RepointPrimaryBlockset => StubCommand(ref repointPrimaryBlockset, ExecuteRepointPrimaryBlockset, CanRepointPrimaryBlockset);

	public ICommand RepointSecondaryBlockset => StubCommand(ref repointSecondaryBlockset, ExecuteRepointSecondaryBlockset, CanRepointSecondaryBlockset);

	public ICommand RepointPrimaryTileset => StubCommand(ref repointPrimaryTileset, ExecuteRepointPrimaryTileset, CanRepointPrimaryTileset);

	public ICommand RepointSecondaryTileset => StubCommand(ref repointSecondaryTileset, ExecuteRepointSecondaryTileset, CanRepointSecondaryTileset);

	public ICommand ExpandPrimaryTileset => StubCommand(ref expandPrimaryTileset, ExecuteExpandPrimaryTileset, CanExpandPrimaryTileset);

	public ICommand ExpandSecondaryTileset => StubCommand(ref expandSecondaryTileset, ExecuteExpandSecondaryTileset, CanExpandSecondaryTileset);

	public ICommand RepointPrimaryBlocks => StubCommand(ref repointPrimaryBlocks, ExecuteRepointPrimaryBlocks, CanRepointPrimaryBlocks);

	public ICommand RepointSecondaryBlocks => StubCommand(ref repointSecondaryBlocks, ExecuteRepointSecondaryBlocks, CanRepointSecondaryBlocks);

	public ICommand ExpandPrimaryBlocks => StubCommand(ref expandPrimaryBlocks, ExecuteExpandPrimaryBlocks, CanExpandPrimaryBlocks);

	public ICommand ExpandSecondaryBlocks => StubCommand(ref expandSecondaryBlocks, ExecuteExpandSecondaryBlocks, CanExpandSecondaryBlocks);

	public ICommand RepointPrimaryPalette => StubCommand(ref repointPrimaryPalette, ExecuteRepointPrimaryPalette, CanRepointPrimaryPalette);

	public ICommand RepointSecondaryPalette => StubCommand(ref repointSecondaryPalette, ExecuteRepointSecondaryPalette, CanRepointSecondaryPalette);

	public ICommand ExpandPrimaryPalette => StubCommand(ref expandPrimaryPalette, ExecuteExpandPrimaryPalette, CanExpandPrimaryPalette);

	public ICommand ExpandSecondaryPalette => StubCommand(ref expandSecondaryPalette, ExecuteExpandSecondaryPalette, CanExpandSecondaryPalette);

	public ICommand CreatePrimaryTilesetAnimations => StubCommand(ref createPrimaryTilesetAnimations, ExecuteCreatePrimaryTilesetAnimations, CanCreatePrimaryTilesetAnimations);

	public ICommand CreateSecondaryTilesetAnimations => StubCommand(ref createSecondaryTilesetAnimations, ExecuteCreateSecondaryTilesetAnimations, CanCreateSecondaryTilesetAnimations);

	public ICommand DuplicateMap => StubCommand(ref duplicateMap, ExecuteDuplicateMap, CanDuplicateMap);

	public string RepointLayoutText
	{
		get
		{
			ModelArrayElement map = GetMapModel();
			if (map == null)
			{
				return string.Empty;
			}
			int layoutStart = map.GetAddress(Format.Layout);
			if (layoutStart < 0 || layoutStart >= model.Count)
			{
				return string.Empty;
			}
			IFormattedRun layoutRun = model.GetNextRun(layoutStart);
			if (layoutRun.PointerSources == null)
			{
				return string.Empty;
			}
			return $"This layout is used by {layoutRun.PointerSources.Count - 1} maps.";
		}
	}

	public string RepointBorderText
	{
		get
		{
			int count = CountLayoutMemberSources(Format.BorderBlock);
			return $"This border is used by {count} layout{((count != 1) ? "s" : string.Empty)}.";
		}
	}

	public string RepointBlockMapText => $"This Blockmap is used by {CountLayoutMemberSources(Format.BlockMap)} layouts.";

	public string RepointPrimaryBlocksetText => $"This primary blockset is used by {CountLayoutMemberSources(Format.PrimaryBlockset)} layouts.";

	public string RepointSecondaryBlocksetText => $"This secondary blockset is used by {CountLayoutMemberSources(Format.SecondaryBlockset)} layouts.";

	public string DuplicateMapText => "Create a new map with no connections or events, but the same layout.";

	public string RepointPrimaryBlocksText => $"These primary blocks are used by {CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Blocks)} blocksets.";

	public string RepointSecondaryBlocksText => $"These secondary blocks are used by {CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Blocks)} blocksets.";

	public string ExpandPrimaryBlocksText
	{
		get
		{
			var (currentCount, maxCount) = EstimateBlockCount(GetLayout(), primary: true);
			return $"This primary blockset contains {currentCount} of {maxCount} blocks.";
		}
	}

	public string ExpandSecondaryBlocksText
	{
		get
		{
			var (currentCount, maxCount) = EstimateBlockCount(GetLayout(), primary: false);
			return $"This secondary blockset contains {currentCount} of {maxCount} blocks.";
		}
	}

	public string RepointPrimaryTilesetText
	{
		get
		{
			int count = CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Tileset);
			return $"These primary tiles are used by {count} blocksets.";
		}
	}

	public string RepointSecondaryTilesetText
	{
		get
		{
			int count = CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Tileset);
			return $"These secondary tiles are used by {count} blocksets.";
		}
	}

	public string ExpandPrimaryTilesetText
	{
		get
		{
			ModelArrayElement layout = GetLayout();
			int currentCount = 0;
			int maxCount = 0;
			if (layout != null)
			{
				ModelTable primaryBlocksetTable = layout.GetSubTable(Format.PrimaryBlockset);
				if (primaryBlocksetTable != null)
				{
					(currentCount, maxCount) = EstimateTileCount(primaryBlocksetTable[0]);
				}
			}
			return $"This primary tileset contains {currentCount} of {maxCount} tiles.";
		}
	}

	public string ExpandSecondaryTilesetText
	{
		get
		{
			ModelArrayElement layout = GetLayout();
			int currentCount;
			int maxCount;
			if (layout != null)
			{
				(currentCount, maxCount) = EstimateTileCount(layout.GetSubTable(Format.SecondaryBlockset)[0]);
			}
			else
			{
				currentCount = 0;
				maxCount = 0;
			}
			return $"This secondary tileset contains {currentCount} of {maxCount} tiles.";
		}
	}

	public string RepointPrimaryPalettesText => $"These primary palettes are used by {CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Palette)} blocksets.";

	public string RepointSecondaryPalettesText => $"These secondary palettes are used by {CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Palette)} blocksets.";

	public string ExpandPrimaryPaletteText => string.Empty;

	public string ExpandSecondaryPaletteText => string.Empty;

	public string CreatePrimaryTilesetAnimationsText
	{
		get
		{
			if (!CanCreatePrimaryTilesetAnimations())
			{
				return "Animated tiles need the tilesetanim.* constants in the ROM's metadata.";
			}
			return "Open the Animated Tiles editor for this map's primary tileset.";
		}
	}

	public string CreateSecondaryTilesetAnimationsText
	{
		get
		{
			if (!CanCreateSecondaryTilesetAnimations())
			{
				return "Animated tiles need the tilesetanim.* constants in the ROM's metadata.";
			}
			return "Open the Animated Tiles editor for this map's secondary tileset.";
		}
	}

	public event EventHandler<DataMovedEventArgs> DataMoved;

	public event EventHandler<ChangeMapEventArgs> ChangeMap;

	public MapRepointer(Format format, IFileSystem fileSystem, IEditableViewPort viewPort, ChangeHistory<ModelDelta> history, int mapID, Action refreshHeader)
	{
		this.format = format;
		this.fileSystem = fileSystem;
		this.viewPort = viewPort;
		model = viewPort.Model;
		this.history = history;
		this.mapID = mapID;
		this.refreshHeader = refreshHeader;
	}

	public void Refresh()
	{
		StubCommand[] array = new StubCommand[20]
		{
			repointLayout, repointBorderBlock, repointBlockMap, repointPrimaryBlockset, repointSecondaryBlockset, repointPrimaryTileset, repointSecondaryTileset, expandPrimaryTileset, expandSecondaryTileset, repointPrimaryBlocks,
			repointSecondaryBlocks, expandPrimaryBlocks, expandSecondaryBlocks, repointPrimaryPalette, repointSecondaryPalette, expandPrimaryPalette, expandSecondaryPalette, createPrimaryTilesetAnimations, createSecondaryTilesetAnimations, duplicateMap
		};
		for (int i = 0; i < array.Length; i++)
		{
			array[i].RaiseCanExecuteChanged();
		}
	}

	private bool CanRepointLayout()
	{
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return false;
		}
		if (model.GetTable("data.maps.layouts") == null)
		{
			return false;
		}
		int layoutStart = map.GetAddress(Format.Layout);
		if (layoutStart < 0 || layoutStart >= model.Count)
		{
			return false;
		}
		IFormattedRun layoutRun = model.GetNextRun(layoutStart);
		if (layoutRun.PointerSources != null)
		{
			return layoutRun.PointerSources.Count > 2;
		}
		return false;
	}

	private void ExecuteRepointLayout()
	{
		ModelArrayElement mapModel = GetMapModel();
		int layoutStart = mapModel.GetAddress(Format.Layout);
		IFormattedRun layoutRun = model.GetNextRun(layoutStart);
		int newDataStart = DuplicateData(layoutRun.Start, layoutRun.Length);
		mapModel.SetAddress(Format.Layout, newDataStart);
		DataMoved.Raise(this, new DataMovedEventArgs("Layout", newDataStart));
		repointLayout.RaiseCanExecuteChanged();
		repointBorderBlock.RaiseCanExecuteChanged();
		repointBlockMap.RaiseCanExecuteChanged();
		repointPrimaryBlockset.RaiseCanExecuteChanged();
		repointSecondaryBlockset.RaiseCanExecuteChanged();
		refreshHeader();
	}

	private bool CanRepointBorderBlock()
	{
		return CountLayoutMemberSources(Format.BorderBlock) > 1;
	}

	private void ExecuteRepointBorderBlock()
	{
		ModelArrayElement layout = GetLayout();
		int count = 4;
		if (layout.HasField(Format.BorderWidth) && layout.HasField(Format.BorderHeight))
		{
			count = Math.Max(4, layout.GetValue(Format.BorderWidth) * layout.GetValue(Format.BorderHeight));
		}
		ExecuteRepointLayoutMember(Format.BorderBlock, count * 2, repointBorderBlock);
	}

	public void ImportBorderBlock()
	{
		ModelArrayElement layout = GetLayout();
		int count = 4;
		if (layout.HasField(Format.BorderWidth) && layout.HasField(Format.BorderHeight))
		{
			count = Math.Max(4, layout.GetValue(Format.BorderWidth) * layout.GetValue(Format.BorderHeight));
		}
		if (ImportBytes(layout.GetAddress(Format.BorderBlock), count * 2, -1))
		{
			DataMoved.Raise(this, null);
		}
	}

	public void ExportBorderBlock()
	{
		ModelArrayElement layout = GetLayout();
		int count = 4;
		if (layout.HasField(Format.BorderWidth) && layout.HasField(Format.BorderHeight))
		{
			count = Math.Max(4, layout.GetValue(Format.BorderWidth) * layout.GetValue(Format.BorderHeight));
		}
		ExportBytes(layout.GetAddress(Format.BorderBlock), count * 2);
	}

	private bool CanRepointBlockMap()
	{
		return CountLayoutMemberSources(Format.BlockMap) > 1;
	}

	private void ExecuteRepointBlockMap()
	{
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		ExecuteRepointLayoutMember(Format.BlockMap, width * height * 2, repointBlockMap);
	}

	public void ImportBlockMap()
	{
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int size = width * height * 2;
		int address = layout.GetAddress(Format.BlockMap);
		if (ImportBytes(address, size, -1))
		{
			DataMoved.Raise(this, null);
		}
	}

	public void ExportBlockMap()
	{
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int size = width * height * 2;
		int address = layout.GetAddress(Format.BlockMap);
		ExportBytes(address, size);
	}

	private bool CanRepointPrimaryBlockset()
	{
		return CountLayoutMemberSources(Format.PrimaryBlockset) > 1;
	}

	private void ExecuteRepointPrimaryBlockset()
	{
		ExecuteRepointLayoutMember(Format.PrimaryBlockset, 24, repointPrimaryBlockset, repointPrimaryBlocks, repointPrimaryTileset, repointPrimaryPalette, expandPrimaryBlocks, expandPrimaryTileset, expandPrimaryPalette, createPrimaryTilesetAnimations);
	}

	private bool CanRepointSecondaryBlockset()
	{
		return CountLayoutMemberSources(Format.SecondaryBlockset) > 1;
	}

	private void ExecuteRepointSecondaryBlockset()
	{
		ExecuteRepointLayoutMember(Format.SecondaryBlockset, 24, repointSecondaryBlockset, repointSecondaryBlocks, repointSecondaryTileset, repointSecondaryPalette, expandSecondaryBlocks, expandSecondaryTileset, expandSecondaryPalette, createSecondaryTilesetAnimations);
	}

	private bool CanDuplicateMap()
	{
		return true;
	}

	private void ExecuteDuplicateMap()
	{
		int option = GetMapBankForNewMap("Maps are organized into banks. The game doesn't care, so you can use the banks however you like." + Environment.NewLine + "Duplicate map into which bank?");
		if (option != -1)
		{
			ITableRun table = AddNewMapToBank(option);
			if (table == null)
			{
				viewPort.RaiseError("Banks cannot have more than 127 maps.");
				return;
			}
			MapModel newMap = CreateNewMap(history.CurrentChange);
			model.UpdateArrayPointer(history.CurrentChange, null, null, -1, table.Start + table.Length - 4, newMap.Element.Start);
			ChangeMap.Raise(this, new ChangeMapEventArgs(option, table.ElementCount - 1));
			repointLayout.RaiseCanExecuteChanged();
			refreshHeader();
		}
	}

	private int CountLayoutMemberSources(string member)
	{
		ModelArrayElement layout = GetLayout();
		if (layout == null)
		{
			return 0;
		}
		int start = layout.GetAddress(member);
		IFormattedRun run = model.GetNextRun(start);
		if (run.PointerSources != null)
		{
			return run.PointerSources.Count;
		}
		return 0;
	}

	private void ExecuteRepointLayoutMember(string member, int length, params StubCommand[] commands)
	{
		ModelArrayElement layout = GetLayout();
		int start = DuplicateData(layout.GetAddress(member), length);
		layout.SetAddress(member, start);
		refreshHeader?.Invoke();
		DataMoved.Raise(this, new DataMovedEventArgs(char.ToUpper(member[0]) + member.Substring(1), start));
		for (int i = 0; i < commands.Length; i++)
		{
			commands[i].RaiseCanExecuteChanged();
		}
	}

	private bool CanRepointPrimaryBlocks()
	{
		return CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Blocks) > 1;
	}

	private void ExecuteRepointPrimaryBlocks()
	{
		ModelArrayElement layout = GetLayout();
		int attributeSize = (model.IsFRLG() ? 4 : 2);
		int blockCount = BlockCountToCopy(layout, primary: true).count;
		RepointBlocksetMember(Format.PrimaryBlockset, Format.Blocks, blockCount * 16);
		RepointBlocksetMember(Format.PrimaryBlockset, Format.BlockAttributes, blockCount * attributeSize, repointPrimaryBlocks);
	}

	private bool CanRepointSecondaryBlocks()
	{
		return CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Blocks) > 1;
	}

	private void ExecuteRepointSecondaryBlocks()
	{
		ModelArrayElement layout = GetLayout();
		int attributeSize = (model.IsFRLG() ? 4 : 2);
		int blockCount = BlockCountToCopy(layout, primary: false).count;
		RepointBlocksetMember(Format.SecondaryBlockset, Format.Blocks, blockCount * 16);
		RepointBlocksetMember(Format.SecondaryBlockset, Format.BlockAttributes, blockCount * attributeSize, repointSecondaryBlocks);
	}

	private bool CanExpandPrimaryBlocks()
	{
		ModelArrayElement layout = GetLayout();
		var (blockCount, maxBlockCount) = EstimateBlockCount(layout, primary: true);
		return blockCount < maxBlockCount;
	}

	private void ExecuteExpandPrimaryBlocks()
	{
		ExpandBlocks(primary: true);
		expandPrimaryBlocks.RaiseCanExecuteChanged();
	}

	private bool CanExpandSecondaryBlocks()
	{
		ModelArrayElement layout = GetLayout();
		var (blockCount, maxBlockCount) = EstimateBlockCount(layout, primary: false);
		return blockCount < maxBlockCount;
	}

	private void ExecuteExpandSecondaryBlocks()
	{
		ExpandBlocks(primary: false);
		expandSecondaryBlocks.RaiseCanExecuteChanged();
	}

	private void ExpandBlocks(bool primary)
	{
		ModelDelta token = history.CurrentChange;
		ModelArrayElement layout = GetLayout();
		(int count, int maxCount) tuple = BlockCountToCopy(layout, primary);
		int blockCount = tuple.count;
		int maxBlockCount = tuple.maxCount;
		int attributeSize = (model.IsFRLG() ? 4 : 2);
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		int blockStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.Blocks);
		byte[] blockData = ReadBytes(blockStart, blockCount * 16);
		blockStart = model.RelocateForExpansion(token, model.GetNextRun(blockStart), maxBlockCount * 16).Start;
		Paste(blockStart, blockData, maxBlockCount * 16);
		int attributeStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.BlockAttributes);
		byte[] attributeData = ReadBytes(attributeStart, blockCount * attributeSize);
		attributeStart = model.RelocateForExpansion(token, model.GetNextRun(attributeStart), maxBlockCount * attributeSize).Start;
		Paste(attributeStart, attributeData, maxBlockCount * attributeSize);
		DataMoved.Raise(this, new DataMovedEventArgs("Block", blockStart));
		history.ChangeCompleted();
	}

	/// <summary>
	/// How many blocks to carry over when a blockset is copied, moved or exported.
	/// The estimate stops at anything that looks like something else, and it can be too small: but every block that some map draws certainly exists.
	/// </summary>
	private (int count, int maxCount) BlockCountToCopy(ModelArrayElement layout, bool primary)
	{
		var (count, maxCount) = EstimateBlockCount(layout, primary);
		return (count: Math.Max(count, Math.Min(maxCount, CountBlocksUsedByAnyMap(layout, primary))), maxCount: maxCount);
	}

	/// <summary>The highest block (plus one) that any map of the game draws from the blockset of this layout. Blocks of the secondary blockset are counted from its own start.</summary>
	private int CountBlocksUsedByAnyMap(ModelArrayElement layout, bool primary)
	{
		if (layout == null)
		{
			return 0;
		}
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		ModelTable blockset = layout.GetSubTable(blocksetName);
		if (blockset == null)
		{
			return 0;
		}
		int target = blockset[0].Start;
		int primaryBlocks = (model.IsFRLG() ? 640 : 512);
		ModelTable banks = model.GetTableModel("data.maps.banks");
		if (banks == null)
		{
			return 0;
		}
		HashSet<int> seen = new HashSet<int>();
		int result = 0;
		for (int i = 0; i < banks.Count; i++)
		{
			ModelTable maps = banks[i]?.GetSubTable("maps");
			if (maps == null)
			{
				continue;
			}
			for (int j = 0; j < maps.Count; j++)
			{
				ModelTable mapTable = maps[j]?.GetSubTable("map");
				if (mapTable == null)
				{
					continue;
				}
				LayoutModel mapLayout = new MapModel(mapTable[0], i, j).Layout;
				if (mapLayout.Element == null || !seen.Add(mapLayout.Element.Start))
				{
					continue;
				}
				MiniBlocksetModel mapBlockset = (primary ? mapLayout.PrimaryBlockset : mapLayout.SecondaryBlockset);
				if (mapBlockset == null || mapBlockset.Start != target)
				{
					continue;
				}
				BlockCells blockMap = mapLayout.BlockMap;
				if (blockMap.Start >= 0 && blockMap.Width > 0 && blockMap.Height > 0)
				{
					int highest = BlockmapRun.GetMaxUsedBlock(model, blockMap.Start, blockMap.Width, blockMap.Height, primary ? primaryBlocks : 1024);
					int count = (primary ? (highest + 1) : (highest - primaryBlocks + 1));
					if (count > result)
					{
						result = count;
					}
				}
			}
		}
		return result;
	}

	private byte[] ReadBytes(int start, int length)
	{
		byte[] result = new byte[length];
		for (int i = 0; i < length && start + i >= 0 && start + i < model.Count; i++)
		{
			result[i] = model[start + i];
		}
		return result;
	}

	public (int currentCount, int maxCount) EstimateBlockCount(ModelArrayElement layout, bool primary)
	{
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		if (layout == null)
		{
			return (currentCount: 0, maxCount: 0);
		}
		ModelTable blocksetTable = layout.GetSubTable(blocksetName);
		if (blocksetTable == null)
		{
			return (currentCount: 0, maxCount: 0);
		}
		ModelArrayElement modelArrayElement = blocksetTable[0];
		int blockCount = (model.IsFRLG() ? 640 : 512);
		if (!primary)
		{
			blockCount = 1024 - blockCount;
		}
		int maxBlockCount = blockCount;
		int blockStart = modelArrayElement.GetAddress(Format.Blocks);
		int attributeStart = modelArrayElement.GetAddress(Format.BlockAttributes);
		BlocksetModel.EstimateBlockCount(model, ref blockCount, blockStart, attributeStart);
		return (currentCount: blockCount, maxCount: maxBlockCount);
	}

	public void ExportPrimaryBlocks()
	{
		ExportBlocks(primary: true);
	}

	public void ImportPrimaryBlocks()
	{
		ImportBlocks(primary: true);
	}

	public void ExportSecondaryBlocks()
	{
		ExportBlocks(primary: false);
	}

	public void ImportSecondaryBlocks()
	{
		ImportBlocks(primary: false);
	}

	private void ExportBlocks(bool primary)
	{
		ModelArrayElement layout = GetLayout();
		int blockCount = BlockCountToCopy(layout, primary).count;
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		int blockStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.Blocks);
		int attributeStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.BlockAttributes);
		int attributeSize = (model.IsFRLG() ? 4 : 2);
		byte[] exportData = new byte[(16 + attributeSize) * blockCount];
		Array.Copy(model.RawData, blockStart, exportData, 0, blockCount * 16);
		Array.Copy(model.RawData, attributeStart, exportData, blockCount * 16, blockCount * attributeSize);
		ExportBytes(exportData);
	}

	private void ImportBlocks(bool primary)
	{
		ModelArrayElement layout = GetLayout();
		(int count, int maxCount) tuple = BlockCountToCopy(layout, primary);
		int blockCount = tuple.count;
		int maxBlockCount = tuple.maxCount;
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		int blockStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.Blocks);
		int attributeStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.BlockAttributes);
		int attributeSize = (model.IsFRLG() ? 4 : 2);
		LoadedFile file = fileSystem.OpenFile("Byte File", "bin");
		if (file == null)
		{
			return;
		}
		byte[] bytes = file.Contents;
		int unitLength = 16 + attributeSize;
		if (bytes.Length % unitLength != 0)
		{
			viewPort.RaiseError($"Import data should be a multiple of {unitLength} bytes, but was {bytes.Length} bytes.");
			return;
		}
		int unitCount = bytes.Length / unitLength;
		byte[] blockData = new byte[unitCount * 16];
		byte[] attributeData = new byte[attributeSize * unitCount];
		Array.Copy(bytes, blockData, blockData.Length);
		Array.Copy(bytes, blockData.Length, attributeData, 0, attributeData.Length);
		if (ImportBytes(blockStart, blockCount * 16, maxBlockCount * 16, blockData) && ImportBytes(attributeStart, blockCount * attributeSize, maxBlockCount * attributeSize, attributeData))
		{
			blockStart = layout.GetSubTable(blocksetName)[0].GetAddress(Format.Blocks);
			DataMoved.Raise(this, new DataMovedEventArgs("Blockset", blockStart));
		}
	}

	private bool CanRepointPrimaryTileset()
	{
		return CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Tileset) > 1;
	}

	private void ExecuteRepointPrimaryTileset()
	{
		RepointTileset(Format.PrimaryBlockset, repointPrimaryTileset);
	}

	private bool CanRepointSecondaryTileset()
	{
		return CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Tileset) > 1;
	}

	private void ExecuteRepointSecondaryTileset()
	{
		RepointTileset(Format.SecondaryBlockset, repointSecondaryTileset);
	}

	private void RepointTileset(string blocksetName, StubCommand command)
	{
		int maxTileCount = (model.IsFRLG() ? 640 : 512);
		if (blocksetName == Format.SecondaryBlockset)
		{
			maxTileCount = 1024 - maxTileCount;
		}
		ModelArrayElement blockset = GetLayout().GetSubTable(blocksetName)[0];
		if (blockset.GetValue("isCompressed") != 0)
		{
			int address = blockset.GetAddress(Format.Tileset);
			LZRun run = new LZRun(model, address);
			RepointBlocksetMember(blocksetName, Format.Tileset, run.Length, command);
		}
		else
		{
			int address2 = blockset.GetAddress(Format.Tileset);
			BlocksetModel.EstimateTileCount(model, ref maxTileCount, address2);
			RepointBlocksetMember(blocksetName, Format.Tileset, maxTileCount * 32, command);
		}
	}

	private bool CanExpandPrimaryTileset()
	{
		return CanExpandTileset(Format.PrimaryBlockset);
	}

	private void ExecuteExpandPrimaryTileset()
	{
		ExpandTileset(Format.PrimaryBlockset);
		expandPrimaryTileset.RaiseCanExecuteChanged();
	}

	private bool CanExpandSecondaryTileset()
	{
		return CanExpandTileset(Format.SecondaryBlockset);
	}

	private void ExecuteExpandSecondaryTileset()
	{
		ExpandTileset(Format.SecondaryBlockset);
		expandSecondaryTileset.RaiseCanExecuteChanged();
	}

	private bool CanExpandTileset(string blocksetName)
	{
		ModelArrayElement layout = GetLayout();
		if (layout == null)
		{
			return false;
		}
		ModelTable blocksetTable = layout.GetSubTable(blocksetName);
		if (blocksetTable == null)
		{
			return false;
		}
		ModelArrayElement blockset = blocksetTable[0];
		var (currentTiles, maxTiles) = EstimateTileCount(blockset);
		return currentTiles < maxTiles;
	}

	private void ExpandTileset(string blocksetName)
	{
		ModelArrayElement blockset = GetLayout().GetSubTable(blocksetName)[0];
		(int, int) tuple = EstimateTileCount(blockset);
		int currentTiles = tuple.Item1;
		int maxTiles = tuple.Item2;
		int start = blockset.GetAddress(Format.Tileset);
		if (blockset.GetValue("isCompressed") != 0)
		{
			LZRun run = new LZRun(model, start);
			byte[] compressedData = new byte[run.Length];
			Array.Copy(model.RawData, start, compressedData, 0, run.Length);
			byte[] decompressedData = LZRun.Decompress(compressedData, 0);
			byte[] newData = new byte[maxTiles * 32];
			Array.Copy(decompressedData, newData, decompressedData.Length);
			byte[] newCompressedData = LZRun.Compress(newData).ToArray();
			IFormattedRun newRun = model.RelocateForExpansion(history.CurrentChange, model.GetNextRun(start), run.Length, newCompressedData.Length);
			Paste(newRun.Start, newCompressedData, newCompressedData.Length);
			start = newRun.Start;
			model.ObserveRunWritten(history.CurrentChange, newRun.Duplicate(newRun.Start, newRun.PointerSources));
		}
		else
		{
			byte[] data = Cut(start, currentTiles * 32);
			IFormattedRun newRun2 = model.RelocateForExpansion(history.CurrentChange, model.GetNextRun(start), maxTiles * 32);
			Paste(newRun2.Start, data, maxTiles * 32);
			start = newRun2.Start;
		}
		DataMoved.Raise(this, new DataMovedEventArgs("Tileset", start));
		history.ChangeCompleted();
	}

	private (int, int) EstimateTileCount(ModelArrayElement blockset)
	{
		if (blockset == null)
		{
			return (0, 0);
		}
		int maxTiles = (model.IsFRLG() ? 640 : 512);
		if (blockset.GetValue("isSecondary") != 0)
		{
			maxTiles = 1024 - maxTiles;
		}
		int currentTiles = maxTiles;
		int tilesetAddress = blockset.GetAddress(Format.Tileset);
		if (blockset.GetValue("isCompressed") == 0)
		{
			BlocksetModel.EstimateTileCount(model, ref currentTiles, tilesetAddress);
		}
		else
		{
			currentTiles = new LZRun(model, tilesetAddress).DecompressedLength / 32;
		}
		return (currentTiles, maxTiles);
	}

	public void ExportPrimaryTileset()
	{
		ExportTileset(primary: true);
	}

	public void ImportPrimaryTileset()
	{
		ImportTileset(primary: true);
	}

	public void ExportSecondaryTileset()
	{
		ExportTileset(primary: false);
	}

	public void ImportSecondaryTileset()
	{
		ImportTileset(primary: false);
	}

	/// <summary>All the tiles of the primary tileset as one ordinary .png picture (see <see cref="T:HavenSoft.HexManiac.Core.Models.Map.TilesetPicture" />).</summary>
	public void ExportPrimaryTilesetImage()
	{
		ExportTilesetImage(primary: true);
	}

	/// <summary>New tiles for the primary tileset from a .png picture. No palette is written.</summary>
	public void ImportPrimaryTilesetImage()
	{
		ImportTilesetImage(primary: true);
	}

	public void ExportSecondaryTilesetImage()
	{
		ExportTilesetImage(primary: false);
	}

	public void ImportSecondaryTilesetImage()
	{
		ImportTilesetImage(primary: false);
	}

	private void ExportTileset(bool primary)
	{
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		ModelArrayElement blockset = GetLayout().GetSubTable(blocksetName)[0];
		int currentTiles = EstimateTileCount(blockset).Item1;
		int start = blockset.GetAddress(Format.Tileset);
		if (blockset.GetValue("isCompressed") != 0)
		{
			LZRun run = new LZRun(model, start);
			ExportBytes(start, run.Length);
		}
		else
		{
			ExportBytes(start, currentTiles * 32);
		}
	}

	/// <summary>
	/// A compressed tileset is stored as LZ data, so that is what a tileset file has to hold (it is what the Export command writes).
	/// A file of plain tile data (a whole number of 32-byte tiles) is compressed for the user.
	/// Anything else would replace the tileset with garbage, so it is refused.
	/// </summary>
	public static bool TryReadTilesetFile(byte[] file, int maxTiles, out byte[] lzData, out string error)
	{
		lzData = null;
		error = null;
		if (file == null || file.Length == 0)
		{
			error = "The file is empty, so the tileset was left as it is.";
			return false;
		}
		int maxBytes = maxTiles * 32;
		if (LZRun.IsCompressedLzData(file, 0) > 0)
		{
			byte[] decompressed = LZRun.Decompress(file, 0);
			if (decompressed != null)
			{
				if (decompressed.Length > maxBytes)
				{
					error = $"The tileset in that file has {decompressed.Length / 32} tiles, but this map can only use {maxTiles}. The tileset was left as it is.";
					return false;
				}
				lzData = file;
				return true;
			}
		}
		if (file.Length % 32 == 0)
		{
			if (file.Length > maxBytes)
			{
				error = $"The file has {file.Length / 32} tiles, but this map can only use {maxTiles}. The tileset was left as it is.";
				return false;
			}
			lzData = TilesetPictureImporter.Compress(file);
			return true;
		}
		error = "Expected a tileset file with LZ-compressed tiles (the kind the Export command writes), or plain tile data with a multiple of 32 bytes. The tileset was left as it is.";
		return false;
	}

	private void ImportTileset(bool primary)
	{
		LoadedFile file = fileSystem.OpenFile("Byte File", "bin", "png");
		if (file != null)
		{
			ImportTilesetFile(primary, file);
		}
	}

	private void ImportTilesetImage(bool primary)
	{
		LoadedFile file = fileSystem.OpenFile("Tileset Picture", "png", "bin");
		if (file != null)
		{
			ImportTilesetFile(primary, file);
		}
	}

	/// <summary>
	/// Both Import commands take either kind of file: the program looks at what is in the file, not at what the dialog was asked for.
	/// A .png picture gives new tiles (see <see cref="T:HavenSoft.HexManiac.Core.Models.Map.TilesetPicture" />), anything else is the tileset file the Export (.bin) command writes.
	/// </summary>
	private void ImportTilesetFile(bool primary, LoadedFile file)
	{
		if (PlainPng.HasPngSignature(file.Contents))
		{
			ImportTilesetPicture(primary, file.Contents);
		}
		else if (IsPictureFileName(file.Name))
		{
			viewPort.RaiseError("That file is not a PNG picture (only PNG pictures can be imported; save it as a .png file from your picture program). The tileset was left as it is.");
		}
		else
		{
			ImportTilesetBytes(primary, file.Contents);
		}
	}

	private static bool IsPictureFileName(string name)
	{
		return ((name == null) ? string.Empty : Path.GetExtension(name).ToLowerInvariant()).IsAny(".png", ".bmp", ".jpg", ".jpeg", ".gif", ".webp", ".tif", ".tiff", ".ico");
	}

	private void ImportTilesetBytes(bool primary, byte[] fileContents)
	{
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		ModelArrayElement blockset = GetLayout().GetSubTable(blocksetName)[0];
		(int, int) tuple = EstimateTileCount(blockset);
		int currentTiles = tuple.Item1;
		int maxTiles = tuple.Item2;
		int start = blockset.GetAddress(Format.Tileset);
		if (blockset.GetValue("isCompressed") != 0)
		{
			if (!TryReadTilesetFile(fileContents, maxTiles, out byte[] contents, out string error))
			{
				viewPort.RaiseError(error);
			}
			else
			{
				WriteCompressedTileset(blockset, contents);
			}
		}
		else if (fileContents == null || fileContents.Length == 0)
		{
			viewPort.RaiseError("The file is empty, so the tileset was left as it is.");
		}
		else if (fileContents.Length % 32 != 0)
		{
			viewPort.RaiseError("Expected tile data with a multiple of 32 bytes (a whole number of tiles). The tileset was left as it is.");
		}
		else if (ImportBytes(start, currentTiles * 32, maxTiles * 32, fileContents))
		{
			DataMoved.Raise(this, null);
		}
	}

	/// <summary>
	/// Puts new LZ data where the compressed tileset is. If it doesn't fit, the tileset moves (and everything that points at it follows).
	/// </summary>
	private void WriteCompressedTileset(ModelArrayElement blockset, byte[] contents)
	{
		int start = blockset.GetAddress(Format.Tileset);
		int newStart = TilesetPictureImporter.WriteCompressed(model, history.CurrentChange, blockset.Start, contents);
		DataMoved.Raise(this, (newStart != start) ? new DataMovedEventArgs("Tileset", newStart) : null);
	}

	private bool TryGetBlockset(bool primary, out ModelArrayElement blockset, out string error)
	{
		blockset = null;
		error = null;
		ModelTable table = GetLayout()?.GetSubTable(primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		if (table == null || table.Count == 0)
		{
			error = "This map has no " + (primary ? "primary" : "secondary") + " tileset.";
			return false;
		}
		blockset = table[0];
		return true;
	}

	private void ExportTilesetImage(bool primary)
	{
		if (!TryGetBlockset(primary, out ModelArrayElement blockset, out string error))
		{
			viewPort.RaiseError(error);
			return;
		}
		TilesetPictureImporter tileset = new TilesetPictureImporter(model, blockset.Start);
		if (!tileset.TryExport(out byte[] picture, out int tileCount, out error))
		{
			viewPort.RaiseError(error);
			return;
		}
		string name = fileSystem.RequestNewName(SuggestPictureName(blockset, primary), "PNG Picture", "png");
		if (!string.IsNullOrWhiteSpace(name))
		{
			if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				name += ".png";
			}
			if (fileSystem.Save(new LoadedFile(name, picture)))
			{
				string estimated = (tileset.IsCompressed ? string.Empty : " The tiles of this tileset are stored without compression, so the number of tiles is the best guess of the program.");
				viewPort.RaiseMessage($"Exported the {(primary ? "primary" : "secondary")} tileset ({tileCount} tiles) as a {128} x {TilesetPicture.RowsFor(tileCount) * 8} picture to {name}. It carries palette {tileset.PaletteNumber} of the tileset; importing it never changes a palette.{estimated}");
			}
		}
	}

	private string SuggestPictureName(ModelArrayElement blockset, bool primary)
	{
		int start = blockset.GetAddress(Format.Tileset);
		string name = ((start >= 0) ? model.GetAnchorFromAddress(-1, start) : null);
		if (string.IsNullOrEmpty(name))
		{
			name = $"{(primary ? "primary" : "secondary")} tileset {Math.Max(0, start):X6}";
		}
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		foreach (char bad in invalidFileNameChars)
		{
			name = name.Replace(bad, '_');
		}
		return name + ".png";
	}

	private void ImportTilesetPicture(bool primary, byte[] file)
	{
		if (!TryGetBlockset(primary, out ModelArrayElement blockset, out string error))
		{
			viewPort.RaiseError(error);
			return;
		}
		TilesetPictureImporter tileset = new TilesetPictureImporter(model, blockset.Start);
		if (!tileset.TryRead(file, out TilesetPictureImport picture, out error))
		{
			viewPort.RaiseError(error);
			return;
		}
		if (picture.IsSameAsBefore)
		{
			viewPort.RaiseMessage("The picture has exactly the tiles the tileset has now, so nothing was changed.");
			return;
		}
		int start = tileset.TilesStart;
		history.ChangeCompleted();
		int newStart = tileset.Write(history.CurrentChange, picture);
		DataMoved.Raise(this, (newStart != start) ? new DataMovedEventArgs("Tileset", newStart) : null);
		history.ChangeCompleted();
		StringBuilder message = new StringBuilder($"Imported the tileset picture: {picture.TileCount} tiles, {picture.ChangedTiles.Count} of them different. No palette was changed.");
		if (picture.TileCount > picture.PreviousTileCount)
		{
			StringBuilder stringBuilder = message;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(34, 2, stringBuilder);
			handler.AppendLiteral(" The tileset grew from ");
			handler.AppendFormatted(picture.PreviousTileCount);
			handler.AppendLiteral(" to ");
			handler.AppendFormatted(picture.TileCount);
			handler.AppendLiteral(" tiles.");
			stringBuilder2.Append(ref handler);
		}
		if (picture.ColorsMatched)
		{
			StringBuilder stringBuilder = message;
			StringBuilder stringBuilder3 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(70, 2, stringBuilder);
			handler.AppendLiteral(" The colours of the picture were matched with palette ");
			handler.AppendFormatted(tileset.PaletteNumber);
			handler.AppendLiteral(" of the tileset");
			handler.AppendFormatted((picture.TransparentPixels > 0) ? $" ({picture.TransparentPixels} see-through pixels became colour 0)" : string.Empty);
			handler.AppendLiteral(".");
			stringBuilder3.Append(ref handler);
		}
		else if (picture.PaletteDiffers)
		{
			StringBuilder stringBuilder = message;
			StringBuilder stringBuilder4 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(106, 1, stringBuilder);
			handler.AppendLiteral(" The picture's own colours are not the colours of palette ");
			handler.AppendFormatted(tileset.PaletteNumber);
			handler.AppendLiteral(": the colour numbers were used, not the colours.");
			stringBuilder4.Append(ref handler);
		}
		string animated = tileset.DescribeAnimatedTiles(picture.ChangedTiles, () => history.CurrentChange);
		if (animated != null)
		{
			message.Append(' ').Append(animated);
		}
		if (newStart != start)
		{
			StringBuilder stringBuilder = message;
			StringBuilder stringBuilder5 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(52, 1, stringBuilder);
			handler.AppendLiteral(" The tileset was moved to ");
			handler.AppendFormatted(newStart, "X6");
			handler.AppendLiteral(" because it no longer fit.");
			stringBuilder5.Append(ref handler);
		}
		viewPort.RaiseMessage(message.ToString());
	}

	private bool CanRepointPrimaryPalette()
	{
		return CountBlocksetMemberSources(Format.PrimaryBlockset, Format.Palette) > 1;
	}

	private void ExecuteRepointPrimaryPalette()
	{
		RepointBlocksetMember(Format.PrimaryBlockset, Format.Palette, 512, repointPrimaryPalette);
	}

	private bool CanRepointSecondaryPalette()
	{
		return CountBlocksetMemberSources(Format.SecondaryBlockset, Format.Palette) > 1;
	}

	private void ExecuteRepointSecondaryPalette()
	{
		RepointBlocksetMember(Format.SecondaryBlockset, Format.Palette, 512, repointSecondaryPalette);
	}

	private bool CanExpandPrimaryPalette()
	{
		return false;
	}

	private void ExecuteExpandPrimaryPalette()
	{
		throw new NotImplementedException();
	}

	private bool CanExpandSecondaryPalette()
	{
		return false;
	}

	private void ExecuteExpandSecondaryPalette()
	{
		throw new NotImplementedException();
	}

	public void ExportPrimaryPalette()
	{
		ExportPalette(primary: true);
	}

	public void ImportPrimaryPalette()
	{
		ImportPalette(primary: true);
	}

	public void ExportSecondaryPalette()
	{
		ExportPalette(primary: false);
	}

	public void ImportSecondaryPalette()
	{
		ImportPalette(primary: false);
	}

	private void ExportPalette(bool primary)
	{
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		int start = GetLayout().GetSubTable(blocksetName)[0].GetAddress(Format.Palette);
		string folder = fileSystem.OpenFolder();
		if (folder != null)
		{
			for (int i = 0; i < 16; i++)
			{
				ExportPal(folder, i, start + i * 32);
			}
		}
	}

	private void ExportPal(string folder, int nameIndex, int start)
	{
		StringBuilder content = new StringBuilder();
		content.AppendLine("JASC-PAL");
		content.AppendLine("0100");
		content.AppendLine("16");
		for (int i = 0; i < 16; i++)
		{
			(int r, int g, int b) tuple = UncompressedPaletteColor.ToRGB(PaletteRun.FlipColorChannels((short)model.ReadMultiByteValue(start + i * 2, 2)));
			int r = tuple.r;
			int g = tuple.g;
			int b = tuple.b;
			r = r * 255 / 31;
			g = g * 255 / 31;
			b = b * 255 / 31;
			StringBuilder stringBuilder = content;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 3, stringBuilder);
			handler.AppendFormatted(r);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(g);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(b);
			stringBuilder.AppendLine(ref handler);
		}
		fileSystem.Save(new LoadedFile(folder + "/" + nameIndex.ToString("X2") + ".pal", Encoding.ASCII.GetBytes(content.ToString())));
		viewPort.RaiseMessage("Exported palettes to " + folder);
	}

	private void ImportPalette(bool primary)
	{
		string blocksetName = (primary ? Format.PrimaryBlockset : Format.SecondaryBlockset);
		int start = GetLayout().GetSubTable(blocksetName)[0].GetAddress(Format.Palette);
		string folder = fileSystem.OpenFolder();
		if (folder != null)
		{
			for (int i = 0; i < 16; i++)
			{
				ImportPal(folder, i, start + i * 32);
			}
			DataMoved.Raise(this, null);
		}
	}

	private void ImportPal(string folder, int nameIndex, int start)
	{
		LoadedFile file = fileSystem.LoadFile(folder + "/" + nameIndex.ToString("X2") + ".pal");
		if (file == null)
		{
			return;
		}
		foreach (short color in ReadPaletteFile(Encoding.ASCII.GetString(file.Contents)))
		{
			PaletteRun.WriteColor(model, history.CurrentChange, start, color);
			start += 2;
		}
	}

	/// <summary>
	/// The colors of a JASC-PAL file ("r g b" lines), as HexManiac palettes hold them.
	/// A palette holds 16 colors: a bigger file (many programs write 256) must not spill into the data after the palette, so only its first 16 colors are used.
	/// </summary>
	public static IReadOnlyList<short> ReadPaletteFile(string text, int maxColors = 16)
	{
		List<short> result = new List<short>();
		string[] array = text.SplitLines();
		foreach (string line in array)
		{
			if (result.Count >= maxColors)
			{
				break;
			}
			string[] parts = line.Split(' ');
			if (parts.Length == 3 && parts[0].TryParseInt(out var r) && parts[1].TryParseInt(out var g) && parts[2].TryParseInt(out var b))
			{
				result.Add(UncompressedPaletteColor.Pack(Math.Clamp(r / 8, 0, 31), Math.Clamp(g / 8, 0, 31), Math.Clamp(b / 8, 0, 31)));
			}
		}
		return result;
	}

	private int CountBlocksetMemberSources(string blocksetName, string member)
	{
		ModelArrayElement layout = GetLayout();
		if (layout == null)
		{
			return 0;
		}
		ModelTable blockset = layout.GetSubTable(blocksetName);
		if (blockset == null)
		{
			return 0;
		}
		int start = blockset[0].GetAddress(member);
		IFormattedRun run = model.GetNextRun(start);
		if (run.PointerSources != null)
		{
			return run.PointerSources.Count;
		}
		return 0;
	}

	private void RepointBlocksetMember(string blocksetName, string member, int length, params StubCommand[] commands)
	{
		ModelArrayElement blockset = GetLayout().GetSubTable(blocksetName)[0];
		int start = DuplicateData(blockset.GetAddress(member), length);
		blockset.SetAddress(member, start);
		DataMoved.Raise(this, new DataMovedEventArgs(char.ToUpper(member[0]) + member.Substring(1), start));
		for (int i = 0; i < commands.Length; i++)
		{
			commands[i].RaiseCanExecuteChanged();
		}
	}

	private byte[] Cut(int start, int length)
	{
		return model.Cut(history.CurrentChange, start, length);
	}

	private void Paste(int start, byte[] data, int length)
	{
		model.Paste(history.CurrentChange, start, data, length);
	}

	private bool CanCreatePrimaryTilesetAnimations()
	{
		if (viewPort is ViewPort)
		{
			return TilesetAnimationTab.IsSupported(model);
		}
		return false;
	}

	private void ExecuteCreatePrimaryTilesetAnimations()
	{
		(viewPort as ViewPort)?.OpenTilesetAnimationTab(mapID / 1000, mapID % 1000, secondary: false);
	}

	private bool CanCreateSecondaryTilesetAnimations()
	{
		if (viewPort is ViewPort)
		{
			return TilesetAnimationTab.IsSupported(model);
		}
		return false;
	}

	private void ExecuteCreateSecondaryTilesetAnimations()
	{
		(viewPort as ViewPort)?.OpenTilesetAnimationTab(mapID / 1000, mapID % 1000, secondary: true);
	}

	public int GetMapBankForNewMap(string prompt)
	{
		Func<ModelDelta> tokenFactory = () => history.CurrentChange;
		ModelTable mapBanks = new ModelTable(model, model.GetTable("data.maps.banks").Start, tokenFactory);
		List<string> list = mapBanks.Count.Range((int i) => i.ToString()).ToList();
		list.Add("Create New Bank");
		EnumViewModel enumViewModel = new EnumViewModel(list.ToArray())
		{
			Choice = format.RecentBank.LimitToRange(0, mapBanks.Count - 1)
		};
		int option = fileSystem.ShowOptions("Pick a bank", prompt, new EnumViewModel[1][] { new EnumViewModel[1] { enumViewModel } }, new VisualOption
		{
			Index = 1,
			Option = "OK",
			ShortDescription = "Insert New Map"
		});
		if (option == -1)
		{
			return option;
		}
		format.RecentBank = enumViewModel.Choice;
		return enumViewModel.Choice;
	}

	/// <summary>
	/// Expands the chosen map bank by one, adding a new map to the end.
	/// </summary>
	/// <returns>The table that contains the new map.</returns>
	public ITableRun AddNewMapToBank(int bankIndex)
	{
		Func<ModelDelta> tokenFactory = () => history.CurrentChange;
		ModelDelta token = history.CurrentChange;
		ModelTable mapBanks = new ModelTable(model, model.GetTable("data.maps.banks").Start, tokenFactory);
		ITableRun mapTable;
		if (mapBanks.Count == bankIndex)
		{
			ITableRun newTable = model.RelocateForExpansion(token, mapBanks.Run, mapBanks.Run.Length + mapBanks.Run.ElementLength);
			newTable = newTable.Append(token, 1);
			model.ObserveRunWritten(token, newTable);
			mapBanks = new ModelTable(model, newTable.Start, tokenFactory, newTable);
			int tableStart = model.FindFreeSpace(model.FreeSpaceStart, 8);
			mapTable = new TableStreamRun(model, tableStart, SortedSpan.One(mapBanks[bankIndex].Start), "[map<" + format.MapFormat + "1>]", null, new DynamicStreamStrategy(model, null), 0);
			model.UpdateArrayPointer(token, null, null, -1, mapBanks[bankIndex].Start, tableStart);
		}
		else
		{
			mapTable = mapBanks[bankIndex].GetSubTable("maps").Run;
		}
		if (mapTable.ElementCount >= 127)
		{
			return null;
		}
		mapTable = mapTable.Append(token, 1);
		model.ObserveRunWritten(token, mapTable);
		return mapTable;
	}

	/// <summary>
	/// Inserts a new map using the current map's layout.
	/// Creates event data with 0 events, map scripts data with 0 scripts, and connection data with 0 connections.
	/// Copies all the flags/header from the current map.
	/// </summary>
	public MapModel CreateNewMap(ModelDelta token)
	{
		ModelArrayElement currentMap = GetMapModel();
		int mapStart = model.FindFreeSpace(model.FreeSpaceStart, 28);
		for (int i = 16; i < 28; i++)
		{
			token.ChangeData(model, mapStart + i, model[currentMap.Start + i]);
		}
		WritePointerAndSource(token, mapStart, model.ReadPointer(currentMap.Start));
		WritePointerAndSource(token, mapStart + 4, CreateNewEvents(token));
		WritePointerAndSource(token, mapStart + 8, CreateNewMapScripts(token));
		WritePointerAndSource(token, mapStart + 12, CreateNewConnections(token));
		TableStreamRun table = new TableStreamRun(model, mapStart, SortedSpan<int>.None, format.MapFormat, null, new FixedLengthStreamStrategy(1));
		model.ObserveRunWritten(token, table);
		DataMoved.Raise(this, new DataMovedEventArgs("Map", mapStart));
		return new MapModel(new ModelArrayElement(model, mapStart, 0, () => token, table));
	}

	/// <summary>
	/// Creates a new layout using the existing layout's borderblock, blockmap, primary blockset, and secondary blockset.
	/// Once this new layout is assigned to a map, you'll want to update that map's layout ID by calling BlockMapViewModel.UpdateLayoutID()
	/// </summary>
	public LayoutModel CreateNewLayout(ModelDelta token)
	{
		int layoutStart = model.FindFreeSpace(model.FreeSpaceStart, 28);
		ModelArrayElement myLayout = GetLayout();
		model.WriteValue(token, layoutStart, myLayout.GetValue("width"));
		model.WriteValue(token, layoutStart + 4, myLayout.GetValue("height"));
		WritePointerAndSource(token, layoutStart + 8, myLayout.GetAddress(Format.BorderBlock));
		WritePointerAndSource(token, layoutStart + 12, myLayout.GetAddress(Format.BlockMap));
		WritePointerAndSource(token, layoutStart + 16, myLayout.GetAddress(Format.PrimaryBlockset));
		WritePointerAndSource(token, layoutStart + 20, myLayout.GetAddress(Format.SecondaryBlockset));
		if (myLayout.HasField(Format.BorderWidth))
		{
			model.WriteValue(token, layoutStart + 24, myLayout.GetValue(Format.BorderWidth));
			model.WriteValue(token, layoutStart + 25, myLayout.GetValue(Format.BorderHeight));
			model.WriteMultiByteValue(layoutStart + 26, 2, token, 0);
		}
		else if (myLayout.Table.ElementLength > 24)
		{
			for (int i = 24; i < myLayout.Table.ElementLength && i < 28; i++)
			{
				token.ChangeData(model, layoutStart + i, model[myLayout.Start + i]);
			}
		}
		if (ArrayRun.TryParse(model, format.LayoutFormat, layoutStart, SortedSpan<int>.None, out ITableRun table) != ErrorInfo.NoError)
		{
			throw new NotImplementedException();
		}
		model.ObserveRunWritten(token, table);
		return new LayoutModel(new ModelArrayElement(model, table.Start, 0, () => token, table));
	}

	public int CreateNewBlockMap(ModelDelta token, int width, int height)
	{
		int blockmapLength = width * height * 2;
		int blockmapStart = model.FindFreeSpace(model.FreeSpaceStart, blockmapLength);
		token.ChangeData(model, blockmapStart, new byte[blockmapLength]);
		BlockmapRun run = new BlockmapRun(model, blockmapStart, SortedSpan<int>.None, width, height);
		model.ObserveRunWritten(token, run);
		return blockmapStart;
	}

	public int CreateNewBorderBlock(ModelDelta token)
	{
		ModelArrayElement layout = GetLayout();
		int count = 4;
		if (layout.HasField(Format.BorderWidth) && layout.HasField(Format.BorderHeight))
		{
			count = Math.Max(4, layout.GetValue(Format.BorderWidth) * layout.GetValue(Format.BorderHeight));
		}
		int myStart = layout.GetAddress(Format.BorderBlock);
		int start = model.FindFreeSpace(model.FreeSpaceStart, count * 2);
		for (int i = 0; i < count; i++)
		{
			model.WriteMultiByteValue(start + i * 2, 2, token, model.ReadMultiByteValue(myStart + i * 2, 2));
		}
		return start;
	}

	public int CreateNewEvents(ModelDelta token)
	{
		int eventStart = model.FindFreeSpace(model.FreeSpaceStart, 20);
		token.ChangeData(model, eventStart, new byte[20]);
		return eventStart;
	}

	public int CreateNewMapScripts(ModelDelta token)
	{
		int eventStart = model.FindFreeSpace(model.FreeSpaceStart, 4);
		token.ChangeData(model, eventStart, new byte[4] { 0, 255, 255, 255 });
		return eventStart;
	}

	public int CreateNewConnections(ModelDelta token)
	{
		int connectionStart = model.FindFreeSpace(model.FreeSpaceStart, 8);
		token.ChangeData(model, connectionStart, new byte[8]);
		TableStreamRun run = new TableStreamRun(model, connectionStart, SortedSpan<int>.None, "[" + ConnectionInfo.ConnectionTableContent + "]", null, new FixedLengthStreamStrategy(1));
		model.ObserveRunWritten(token, run);
		return connectionStart;
	}

	private ModelArrayElement GetMapModel()
	{
		return BlockMapViewModel.GetMapModel(model, mapID / 1000, mapID % 1000, () => history.CurrentChange);
	}

	private ModelArrayElement GetLayout(ModelArrayElement map = null)
	{
		if (map == null)
		{
			map = GetMapModel();
		}
		return map?.GetSubTable(Format.Layout)?[0];
	}

	private int DuplicateData(int start, int length)
	{
		return DuplicateData(model, history, start, length);
	}

	public static int DuplicateData(IDataModel model, ChangeHistory<ModelDelta> history, int start, int length)
	{
		int newStart = model.FindFreeSpace(model.FreeSpaceStart, length);
		ModelDelta token = history.CurrentChange;
		for (int i = 0; i < length; i++)
		{
			token.ChangeData(model, newStart + i, model[start + i]);
		}
		return newStart;
	}

	private void WritePointerAndSource(ModelDelta token, int source, int destination)
	{
		model.WritePointer(token, source, destination);
		model.ObserveRunWritten(token, NoInfoRun.FromPointer(model, source));
	}

	private bool ImportBytes(int address, int currentSize, int maxSize, byte[] bytes = null)
	{
		if (bytes == null)
		{
			LoadedFile file = fileSystem.OpenFile("Byte File", "bin");
			if (file == null)
			{
				return false;
			}
			bytes = file.Contents;
		}
		int minSize = 0;
		if (maxSize < 0)
		{
			minSize = currentSize;
			maxSize = currentSize;
		}
		if (bytes.Length > maxSize)
		{
			viewPort.RaiseError($"Expected a file with no more than {maxSize} bytes, but got {bytes.Length} instead.");
			return false;
		}
		if (bytes.Length < minSize)
		{
			viewPort.RaiseError($"Expected a file with no less than {minSize} bytes, but got {bytes.Length} instead.");
			return false;
		}
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		IFormattedRun newRun = model.RelocateForExpansion(token, model.GetNextRun(address), currentSize, bytes.Length);
		token.ChangeData(model, newRun.Start, bytes);
		for (int i = bytes.Length; i < currentSize; i++)
		{
			token.ChangeData(model, newRun.Start + i, byte.MaxValue);
		}
		return true;
	}

	private bool ExportBytes(int address, int size)
	{
		byte[] content = new byte[size];
		Array.Copy(model.RawData, address, content, 0, size);
		return ExportBytes(content);
	}

	private bool ExportBytes(byte[] content)
	{
		string newName = fileSystem.RequestNewName(string.Empty, "Byte File", "bin");
		if (newName == null)
		{
			return false;
		}
		return fileSystem.Save(new LoadedFile(newName, content));
	}
}
