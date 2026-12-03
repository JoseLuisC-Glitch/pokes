using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TableGroupViewModel : ViewModelCore
{
	public const string DefaultName = "Other";

	private bool isOpen;

	private int currentMember;

	private string groupName;

	private readonly ViewPort viewPort;

	private Selection selection;

	private bool useMultiFieldFeature;

	private MultiFieldArrayElementViewModel multiInProgress;

	private readonly List<IArrayElementViewModel> pending = new List<IArrayElementViewModel>();

	private const int MaxPairingWork = 1000000;

	private const int MaxElementsAsFields = 6;

	public bool DisplayHeader => GroupName != "Other";

	public string GroupName
	{
		get
		{
			return groupName;
		}
		set
		{
			Set(ref groupName, value, (string old) =>
			{
				NotifyPropertyChanged("DisplayHeader");
			}, "GroupName");
		}
	}

	public ObservableCollection<IArrayElementViewModel> Members { get; } = new ObservableCollection<IArrayElementViewModel>();

	public Action<IStreamArrayElementViewModel> ForwardModelChanged { get; init; }

	public Action<IStreamArrayElementViewModel> ForwardModelDataMoved { get; init; }

	public bool IsOpen => isOpen;

	public bool UseMultiFieldFeature
	{
		get
		{
			return useMultiFieldFeature;
		}
		set
		{
			Set(ref useMultiFieldFeature, value, "UseMultiFieldFeature");
		}
	}

	public TableGroupViewModel(ViewPort viewPort)
	{
		GroupName = "Other";
		this.viewPort = viewPort;
	}

	public void Open()
	{
		if (!isOpen)
		{
			currentMember = 0;
			pending.Clear();
			isOpen = true;
		}
	}

	public void Add(IArrayElementViewModel child)
	{
		if (UseMultiFieldFeature && child is IMultiEnabledArrayElementViewModel newField)
		{
			if (multiInProgress == null)
			{
				multiInProgress = new MultiFieldArrayElementViewModel(viewPort);
			}
			multiInProgress.Add(newField);
			return;
		}
		if (multiInProgress != null)
		{
			Commit(multiInProgress);
			multiInProgress = null;
		}
		Commit(child);
	}

	private void Commit(IArrayElementViewModel member)
	{
		if (isOpen)
		{
			pending.Add(member);
		}
		else
		{
			Members.Add(member);
		}
		currentMember++;
	}

	public void Close()
	{
		if (!isOpen)
		{
			return;
		}
		if (multiInProgress != null)
		{
			Commit(multiInProgress);
			multiInProgress = null;
		}
		try
		{
			Reconcile(pending);
		}
		finally
		{
			pending.Clear();
			isOpen = false;
		}
	}

	/// <summary>Two members are of the same kind if a member can be updated to show what the other one shows (see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.IArrayElementViewModel.TryCopy(HavenSoft.HexManiac.Core.ViewModels.Tools.IArrayElementViewModel)" />) instead of being thrown away.</summary>
	private static bool SameKind(IArrayElementViewModel existing, IArrayElementViewModel replacement)
	{
		if (existing.GetType() != replacement.GetType())
		{
			return false;
		}
		if (existing is FieldArrayElementViewModel field && replacement is FieldArrayElementViewModel other)
		{
			return field.Type == other.Type;
		}
		return true;
	}

	/// <summary>The name a member goes by, to prefer pairing members that have the same name when a choice has to be made. Null if it has none.</summary>
	private static string NameOf(IArrayElementViewModel member)
	{
		if (!(member is IMultiEnabledArrayElementViewModel field))
		{
			if (!(member is StreamElementViewModel stream))
			{
				if (!(member is BitListArrayElementViewModel bits))
				{
					if (!(member is TupleArrayElementViewModel tuple))
					{
						if (!(member is ButtonArrayElementViewModel button))
						{
							if (member is SplitterArrayElementViewModel splitter)
							{
								return splitter.SectionName;
							}
							return null;
						}
						return button.Text;
					}
					return tuple.Name;
				}
				return bits.Name;
			}
			return stream.ParentName;
		}
		return field.Name;
	}

	/// <summary>
	/// For every new member, the index of the existing member that will be updated to become it, or -1 if there is none (a new view model is needed).
	/// The pairs are in order: the existing members that are not paired are removed, the new members that are not paired are inserted.
	/// </summary>
	public static int[] PairUp(IReadOnlyList<IArrayElementViewModel> existing, IReadOnlyList<IArrayElementViewModel> replacements)
	{
		int[] pairs = new int[replacements.Count];
		Array.Fill(pairs, -1);
		int head;
		for (head = 0; head < existing.Count && head < replacements.Count && SameKind(existing[head], replacements[head]); head++)
		{
			pairs[head] = head;
		}
		if (head == existing.Count && head == replacements.Count)
		{
			return pairs;
		}
		int oldEnd = existing.Count;
		int newEnd = replacements.Count;
		while (oldEnd > head && newEnd > head && SameKind(existing[oldEnd - 1], replacements[newEnd - 1]))
		{
			oldEnd--;
			newEnd--;
			pairs[newEnd] = oldEnd;
		}
		int oldCount = oldEnd - head;
		int newCount = newEnd - head;
		if (oldCount == 0 || newCount == 0)
		{
			return pairs;
		}
		if ((long)oldCount * (long)newCount > 1000000)
		{
			for (int i = 0; i < Math.Min(oldCount, newCount); i++)
			{
				if (SameKind(existing[head + i], replacements[head + i]))
				{
					pairs[head + i] = head + i;
				}
			}
			return pairs;
		}
		string[] oldNames = new string[oldCount];
		string[] newNames = new string[newCount];
		for (int j = 0; j < oldCount; j++)
		{
			oldNames[j] = NameOf(existing[head + j]);
		}
		for (int k = 0; k < newCount; k++)
		{
			newNames[k] = NameOf(replacements[head + k]);
		}
		int[,] best = new int[oldCount + 1, newCount + 1];
		for (int l = 1; l <= oldCount; l++)
		{
			for (int m = 1; m <= newCount; m++)
			{
				int value = Math.Max(best[l - 1, m], best[l, m - 1]);
				int weight = Weight(l - 1, m - 1);
				if (weight > 0)
				{
					value = Math.Max(value, best[l - 1, m - 1] + weight);
				}
				best[l, m] = value;
			}
		}
		int i2 = oldCount;
		int j2 = newCount;
		while (i2 > 0 && j2 > 0)
		{
			int weight2 = Weight(i2 - 1, j2 - 1);
			if (weight2 > 0 && best[i2, j2] == best[i2 - 1, j2 - 1] + weight2)
			{
				pairs[head + j2 - 1] = head + i2 - 1;
				i2--;
				j2--;
			}
			else if (best[i2 - 1, j2] >= best[i2, j2 - 1])
			{
				i2--;
			}
			else
			{
				j2--;
			}
		}
		return pairs;
		int Weight(int num, int num2)
		{
			if (!SameKind(existing[head + num], replacements[head + num2]))
			{
				return 0;
			}
			if (oldNames[num] == null || !(oldNames[num] == newNames[num2]))
			{
				return 2;
			}
			return 3;
		}
	}

	/// <summary>
	/// Makes <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.TableGroupViewModel.Members" /> show the new members. An existing member that is paired with a new one is updated with it (so the view keeps the controls it has built),
	/// a new one without a partner is inserted, and an existing one without a partner is removed.
	/// Next to each other, an unpaired existing and an unpaired new member are swapped in one step.
	/// </summary>
	private void Reconcile(List<IArrayElementViewModel> replacements)
	{
		int[] pairs = PairUp(Members, replacements);
		int[] nextPartner = new int[replacements.Count];
		int j = replacements.Count - 1;
		int next = Members.Count;
		while (j >= 0)
		{
			nextPartner[j] = next;
			if (pairs[j] >= 0)
			{
				next = pairs[j];
			}
			j--;
		}
		int existingIndex = 0;
		int position = 0;
		for (int i = 0; i < replacements.Count; i++)
		{
			IArrayElementViewModel replacement = replacements[i];
			if (pairs[i] >= 0)
			{
				for (; existingIndex < pairs[i]; existingIndex++)
				{
					Members.RemoveAt(position);
				}
				if (!Members[position].TryCopy(replacement))
				{
					Members[position] = replacement;
				}
				existingIndex++;
			}
			else if (existingIndex < nextPartner[i])
			{
				Members[position] = replacement;
				existingIndex++;
			}
			else
			{
				Members.Insert(position, replacement);
			}
			position++;
		}
		while (Members.Count > position)
		{
			Members.RemoveAt(Members.Count - 1);
		}
	}

	/// <param name="splitPortion">Only add the fields of this partition (partitions are separated by '|' in the table's format). -1 adds every field.</param>
	/// <param name="fields">If not empty, add just these fields (names, or partition numbers) in this order, instead of the partition: this is how a group re-orders a table.</param>
	public void AddChildrenFromTable(ViewPort viewPort, Selection selection, ITableRun table, int index, SplitterArrayElementViewModel header, TableGroupViewModel helperGroup, int splitPortion = -1, IReadOnlyList<string> fields = null)
	{
		this.selection = selection;
		helperGroup.selection = selection;
		int itemAddress = table.Start + table.ElementLength * index;
		int originalItemAddress = itemAddress;
		foreach (var item2 in SelectFields(viewPort, table, itemAddress, splitPortion, fields))
		{
			ArrayRunElementSegment item = item2.item;
			itemAddress = item2.address;
			IArrayElementViewModel viewModel = null;
			if (item.Type == ElementContentType.Unknown)
			{
				viewModel = new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, HexFieldStrategy.Instance);
			}
			else if (item.Type == ElementContentType.PCS)
			{
				viewModel = new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, new TextFieldStrategy());
			}
			else if (item.Type == ElementContentType.Pointer)
			{
				viewModel = new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, new AddressFieldStrategy());
			}
			else if (item.Type == ElementContentType.BitArray)
			{
				viewModel = new BitListArrayElementViewModel(viewPort, item.Name, itemAddress);
			}
			else
			{
				if (item.Type != ElementContentType.Integer)
				{
					throw new NotImplementedException();
				}
				if (item is ArrayRunEnumSegment enumSegment)
				{
					viewModel = new ComboBoxArrayElementViewModel(viewPort, selection, item.Name, itemAddress, item.Length);
					string anchor = viewPort.Model.GetAnchorFromAddress(-1, table.Start);
					int enumSourceTableStart = viewPort.Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, enumSegment.EnumName);
					if (!string.IsNullOrEmpty(anchor))
					{
						List<ArrayRun> dependentArrays = viewPort.Model.GetDependantArrays(anchor).ToList();
						if (dependentArrays.Count == 1 && enumSourceTableStart >= 0 && dependentArrays[0].ElementContent[0] is ArrayRunBitArraySegment)
						{
							Add(viewModel);
							viewModel = new BitListArrayElementViewModel(viewPort, item.Name, itemAddress);
						}
					}
				}
				else if (item is ArrayRunTupleSegment tupleItem)
				{
					viewModel = new TupleArrayElementViewModel(viewPort, tupleItem, itemAddress);
				}
				else if (item is ArrayRunHexSegment)
				{
					viewModel = new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, HexFieldStrategy.Instance);
				}
				else if (item is ArrayRunColorSegment)
				{
					viewModel = new ColorFieldArrayElementViewModel(viewPort, item.Name, itemAddress);
				}
				else if (item is ArrayRunCalculatedSegment calcSeg)
				{
					viewModel = new CalculatedElementViewModel(viewPort, calcSeg, originalItemAddress);
				}
				else if (item is ArrayRunPythonButtonSegment pythonButton)
				{
					viewModel = new PythonButtonElementViewModel(viewPort, pythonButton, originalItemAddress);
				}
				else if (item is ArrayRunOffsetRenderSegment renderSeg)
				{
					viewModel = new OffsetRenderViewModel(viewPort, renderSeg, itemAddress);
				}
				else
				{
					viewModel = ((!(item is ArrayRunSignedSegment)) ? new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, new NumericFieldStrategy()) : new FieldArrayElementViewModel(viewPort, item.Name, itemAddress, item.Length, SignedFieldStrategy.Instance));
				}
			}
			if (!item.IsUnused() && viewModel != null)
			{
				Add(viewModel);
				helperGroup.AddChildrenFromPointerSegment(viewPort, itemAddress, item, viewModel, header, 0);
				if (PokemonAnimationPreviewViewModel.IsFramesField(viewPort.Model, table, item))
				{
					Add(PokemonAnimationPreviewViewModel.Create(viewPort, table, index, itemAddress));
				}
			}
		}
		AddAdhocSpecialElementsToGroup(viewPort, table);
		if (splitPortion <= 0)
		{
			AddTmMoveElement(viewPort, selection, table, index);
		}
	}

	/// <summary>
	/// A TM or HM item shows the move it teaches (<see cref="T:HavenSoft.HexManiac.Core.Models.TmMoveTables" />), and changing it changes every list of the game that has it. Other items show nothing extra.
	/// </summary>
	private void AddTmMoveElement(ViewPort viewPort, Selection selection, ITableRun table, int index)
	{
		IDataModel model = viewPort.Model;
		try
		{
			if (model.GetAnchorFromAddress(-1, table.Start) != "data.items.stats" || index < 1)
			{
				return;
			}
			string kind = TmOrHmName(model, table, index);
			if (kind == null)
			{
				return;
			}
			IReadOnlyList<ITableRun> tables = TmMoveTables.Find(model);
			int place = TmMoveTables.IndexOf(model, index);
			if (tables.Count == 0 || place < 0 || place >= tables[0].ElementCount)
			{
				return;
			}
			ComboBoxArrayElementViewModel combo = new ComboBoxArrayElementViewModel(viewPort, selection, "Move taught by " + kind, tables[0].Start + place * 2, 2);
			combo.DataChanged += (object? sender, EventArgs e) =>
			{
				int num = model.ReadMultiByteValue(tables[0].Start + place * 2, 2);
				ModelDelta currentChange = viewPort.CurrentChange;
				foreach (ITableRun current in tables.Skip(1))
				{
					if (place < current.ElementCount && model.ReadMultiByteValue(current.Start + place * 2, 2) != num)
					{
						model.WriteMultiByteValue(current.Start + place * 2, 2, currentChange, num);
					}
				}
			};
			Add(combo);
		}
		catch (Exception)
		{
		}
	}

	/// <summary>"TM27" or "HM03" if the item has a name like that, otherwise null.</summary>
	public static string TmOrHmName(IDataModel model, ITableRun items, int index)
	{
		if (!items.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == "name"))
		{
			return null;
		}
		string name = new ModelArrayElement(model, items.Start, index, () => new NoDataChangeDeltaModel(), items).GetStringValue("name")?.Trim();
		if (string.IsNullOrEmpty(name) || name.Length < 3)
		{
			return null;
		}
		string prefix = name.Substring(0, 2).ToUpperInvariant();
		if (prefix != "TM" && prefix != "HM")
		{
			return null;
		}
		if (!name.Substring(2).Trim().All(char.IsDigit) || name.Length <= 2)
		{
			return null;
		}
		return prefix + name.Substring(2).Trim();
	}

	/// <summary>
	/// Works out which fields of one table element to show, with the address of each, in the order to show them.
	/// By default that is memory order, limited to one partition of the table. With a field list, it is the order of the list.
	/// </summary>
	public static IReadOnlyList<(ArrayRunElementSegment item, int address)> SelectFields(ViewPort viewPort, ITableRun table, int elementAddress, int splitPortion, IReadOnlyList<string> fields)
	{
		List<(ArrayRunElementSegment, int, int)> layout = new List<(ArrayRunElementSegment, int, int)>();
		int itemAddress = elementAddress;
		int currentPartition = 0;
		foreach (ArrayRunElementSegment item2 in table.ElementContent)
		{
			ArrayRunElementSegment item;
			ArrayRunElementSegment arrayRunElementSegment = (item = item2);
			if (item is ArrayRunRecordSegment recordItem)
			{
				item = recordItem.CreateConcrete(viewPort.Model, table, itemAddress);
			}
			if (arrayRunElementSegment is ArrayRunSplitterSegment)
			{
				currentPartition++;
				continue;
			}
			layout.Add((item, itemAddress, currentPartition));
			itemAddress += item.Length;
		}
		List<(ArrayRunElementSegment, int)> result = new List<(ArrayRunElementSegment, int)>();
		if (fields == null || fields.Count == 0)
		{
			foreach (var entry in layout)
			{
				if (splitPortion == -1 || splitPortion == entry.Item3)
				{
					result.Add((entry.Item1, entry.Item2));
				}
			}
			return result;
		}
		HashSet<int> used = new HashSet<int>();
		foreach (string field in fields)
		{
			bool isPartition = int.TryParse(field, out var partition);
			for (int i = 0; i < layout.Count; i++)
			{
				if ((isPartition ? (layout[i].Item3 == partition) : layout[i].Item1.Name.Equals(field, StringComparison.OrdinalIgnoreCase)) && used.Add(i))
				{
					result.Add((layout[i].Item1, layout[i].Item2));
				}
			}
		}
		return result;
	}

	private void AddAdhocSpecialElementsToGroup(IViewPort viewPort, ITableRun table)
	{
		if (!viewPort.Model.IsEmerald() && table.ElementContent.Count == 14 && table.ElementCount == 1 && Enumerable.SequenceEqual(table.ElementContent.Select((ArrayRunElementSegment seg) => seg.Type).ToArray(), new ElementContentType[14]
		{
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer
		}))
		{
			AddAdhocMapElementsToGroup(viewPort, table);
		}
		if (viewPort.Model.IsEmerald() && table.ElementContent.Count == 13 && table.ElementCount == 1 && Enumerable.SequenceEqual(table.ElementContent.Select((ArrayRunElementSegment seg) => seg.Type).ToArray(), new ElementContentType[13]
		{
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Pointer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer,
			ElementContentType.Integer
		}))
		{
			AddAdhocMapElementsToGroup(viewPort, table);
		}
	}

	private void AddAdhocMapElementsToGroup(IViewPort viewPort, ITableRun table)
	{
		IDataModel model = viewPort.Model;
		if (table.PointerSources == null || table.PointerSources.Count != 1)
		{
			return;
		}
		int addressInBankTable = table.PointerSources[0];
		if (!(model.GetNextRun(addressInBankTable) is ITableRun { PointerSources: not null } bankTable) || bankTable.PointerSources.Count != 1 || !(model.GetNextRun(bankTable.PointerSources[0]) is ITableRun topTable))
		{
			return;
		}
		ArrayOffset bankOffset = topTable.ConvertByteOffsetToArrayOffset(bankTable.PointerSources[0]);
		ArrayOffset arrayOffset = bankTable.ConvertByteOffsetToArrayOffset(addressInBankTable);
		int elementIndex = bankOffset.ElementIndex;
		int elementIndex2 = arrayOffset.ElementIndex;
		int bank = elementIndex;
		int map = elementIndex2;
		string name = "maps.bank" + bank + BlockMapViewModel.MapIDToText(model, bank, map);
		if (model.GetMatchingMaps(name).Count == 1)
		{
			MapModel mapModel = new MapModel(new ModelArrayElement(model, table.Start, 0, () => viewPort.ChangeHistory.CurrentChange, table));
			if (model.GetNextRun(mapModel.Layout.BlockMap.Start) is BlockmapRun blockmapRun)
			{
				CanvasPixelViewModel image = (CanvasPixelViewModel)model.CurrentCacheScope.GetImage(blockmapRun);
				image.SpriteScale = 128.0 / (double)Math.Max(image.PixelWidth, image.PixelHeight);
				Add(new SpriteIndicatorElementViewModel(image));
			}
			Add(new ButtonArrayElementViewModel("Edit Map", () =>
			{
				viewPort.Goto.Execute(name);
			}));
		}
	}

	/// <summary>
	/// Most streams are edited as text. A list of encounters (min level, max level, species) gets a row of boxes per element instead.
	/// </summary>
	private static TextStreamElementViewModel CreateTextStream(ViewPort viewPort, IFormattedRun streamRun, string name, int address, string format, string areaName = null)
	{
		if (streamRun is ITableRun table && TableRowsStreamElementViewModel.Supports(table))
		{
			return new TableRowsStreamElementViewModel(viewPort, name, address, format, areaName);
		}
		return new TextStreamElementViewModel(viewPort, name, address, format);
	}

	/// <summary>
	/// A list of encounters is reached through a field of the map's table ("morningGrass", "dayFish", ...): that name says what kind of encounters the list holds.
	/// </summary>
	private static string GetAreaName(IArrayElementViewModel parent)
	{
		if (parent is StreamElementViewModel stream)
		{
			return stream.ParentName;
		}
		if (parent is IMultiEnabledArrayElementViewModel field)
		{
			return field.Name;
		}
		return string.Empty;
	}

	private void AddChildrenFromPointerSegment(ViewPort viewPort, int itemAddress, ArrayRunElementSegment item, IArrayElementViewModel parent, SplitterArrayElementViewModel header, int recursionLevel)
	{
		ArrayRunPointerSegment pointerSegment = item as ArrayRunPointerSegment;
		if (pointerSegment == null || pointerSegment.InnerFormat == string.Empty)
		{
			return;
		}
		int destination = viewPort.Model.ReadPointer(itemAddress);
		IFormattedRun streamRun = null;
		if (destination != -134217728)
		{
			streamRun = viewPort.Model.GetNextRun(destination);
			if (!pointerSegment.DestinationDataMatchesPointerFormat(viewPort.Model, new NoDataChangeDeltaModel(), itemAddress, destination, null, -1))
			{
				streamRun = null;
			}
			if (streamRun != null && streamRun.Start != destination)
			{
				viewPort.Model.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat).TryParseData(viewPort.Model, string.Empty, destination, ref streamRun);
			}
		}
		if (streamRun is TableStreamRun fieldsRun && destination != -134217728 && fieldsRun.Start == destination && ShowsAsFields(fieldsRun) && selection != null && !(parent is TextStreamElementViewModel))
		{
			AddStreamAsFields(viewPort, destination, fieldsRun, item, header);
			return;
		}
		IStreamArrayElementViewModel streamElement = null;
		if (parent is StreamElementViewModel streamParent)
		{
			_ = streamParent.Start;
		}
		if (streamRun is ITrainerTeamRun tptRun)
		{
			streamElement = new TrainerPokemonTeamElementViewModel(viewPort, tptRun, item.Name, itemAddress);
		}
		else if (streamRun is IPaletteRun paletteRun)
		{
			streamElement = new PaletteElementViewModel(viewPort, viewPort.ChangeHistory, item.Name, paletteRun.FormatString, paletteRun.PaletteFormat, itemAddress);
		}
		else if (streamRun is ISpriteRun spriteRun)
		{
			streamElement = new SpriteElementViewModel(viewPort, item.Name, spriteRun.FormatString, spriteRun.SpriteFormat, itemAddress);
		}
		else if (streamRun == null || streamRun is IStreamRun || streamRun is ITableRun)
		{
			streamElement = CreateTextStream(viewPort, streamRun, item.Name, itemAddress, pointerSegment.InnerFormat, GetAreaName(parent));
		}
		if (streamElement == null)
		{
			return;
		}
		streamElement.Parent = header;
		int streamAddress = itemAddress;
		int myIndex = currentMember;
		parent.DataChanged += (object? sender, EventArgs e) =>
		{
			int dataIndex = viewPort.Model.ReadPointer(streamAddress);
			IStreamRun streamRun2 = viewPort.Model.GetNextRun(dataIndex) as IStreamRun;
			IStreamArrayElementViewModel streamArrayElementViewModel = null;
			if (parent is StreamElementViewModel streamElementViewModel)
			{
				_ = streamElementViewModel.Start;
			}
			if (streamRun2 is IPaletteRun paletteRun2)
			{
				streamArrayElementViewModel = new PaletteElementViewModel(viewPort, viewPort.ChangeHistory, item.Name, paletteRun2.FormatString, paletteRun2.PaletteFormat, streamAddress);
			}
			else if (streamRun2 is ISpriteRun spriteRun2)
			{
				streamArrayElementViewModel = new SpriteElementViewModel(viewPort, item.Name, spriteRun2.FormatString, spriteRun2.SpriteFormat, streamAddress);
			}
			else if (streamRun2 == null || streamRun2 != null)
			{
				streamArrayElementViewModel = CreateTextStream(viewPort, streamRun2, item.Name, streamAddress, pointerSegment.InnerFormat, GetAreaName(parent));
			}
			ForwardModelChanged(streamArrayElementViewModel);
			ForwardModelDataMoved(streamArrayElementViewModel);
			if (myIndex < Members.Count && !Members[myIndex].TryCopy(streamArrayElementViewModel))
			{
				Members[myIndex] = streamArrayElementViewModel;
			}
		};
		ForwardModelDataMoved(streamElement);
		Add(streamElement);
		if (!(streamRun is ITableRun tableRun) || recursionLevel >= 1)
		{
			return;
		}
		int segmentOffset = 0;
		for (int i = 0; i < tableRun.ElementContent.Count; i++)
		{
			if (!(tableRun.ElementContent[i] is ArrayRunPointerSegment))
			{
				segmentOffset += tableRun.ElementContent[i].Length;
				continue;
			}
			for (int j = 0; j < tableRun.ElementCount; j++)
			{
				itemAddress = tableRun.Start + segmentOffset + j * tableRun.ElementLength;
				AddChildrenFromPointerSegment(viewPort, itemAddress, tableRun.ElementContent[i], streamElement, header, recursionLevel + 1);
			}
			segmentOffset += tableRun.ElementContent[i].Length;
		}
	}

	private static bool HasField(ITableRun table, string name)
	{
		return table.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// One struct (a fixed list of one element with several fields), the evolution list of a Pokemon (an element has a method and a species) or the conditions of an evolution.
	/// Their lines of text were hard to edit: each key stroke wrote the data again, a typo made the value 0, and nothing stopped any text.
	/// </summary>
	public static bool ShowsAsFields(TableStreamRun table)
	{
		if (table.ElementCount > 6 || table.ElementContent.Any((ArrayRunElementSegment segment) => segment.Type == ElementContentType.PCS))
		{
			return false;
		}
		List<ArrayRunElementSegment> fields = table.ElementContent.Where((ArrayRunElementSegment segment) => segment.Length > 0 && !segment.IsUnused()).ToList();
		if (fields.Count < 2)
		{
			return false;
		}
		bool num = ((table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name.Equals("method", StringComparison.OrdinalIgnoreCase)) is ArrayRunEnumSegment method && method.EnumName.Contains("evolution", StringComparison.OrdinalIgnoreCase) && HasField(table, "species")) || HasField(table, "condition")) && (table.CanAppend || table.AllowsZeroElements);
		bool isOneStruct = table.ElementCount == 1 && !table.CanAppend && !table.AllowsZeroElements && fields.Count >= 4;
		bool isAdditionalEffects = HasField(table, "effect") && HasField(table, "chance") && table.CanAppend;
		return num | isOneStruct | isAdditionalEffects;
	}

	private void AddStreamAsFields(ViewPort viewPort, int destination, TableStreamRun table, ArrayRunElementSegment item, SplitterArrayElementViewModel header)
	{
		IList<IArrayElementViewModel> list;
		if (!isOpen)
		{
			IList<IArrayElementViewModel> members = Members;
			list = members;
		}
		else
		{
			IList<IArrayElementViewModel> members = pending;
			list = members;
		}
		IList<IArrayElementViewModel> members2 = list;
		for (int i = 0; i < table.ElementCount; i++)
		{
			int before = members2.Count;
			AddChildrenFromTable(viewPort, selection, table, i, header, this);
			if ((!table.CanAppend && !table.AllowsZeroElements) || UseMultiFieldFeature)
			{
				continue;
			}
			for (int j = before; j < members2.Count; j++)
			{
				if (members2[j] is FieldArrayElementViewModel field)
				{
					field.Name += i + 1;
				}
				else if (members2[j] is ComboBoxArrayElementViewModel combo)
				{
					combo.Name += i + 1;
				}
				else if (members2[j] is TupleArrayElementViewModel tuple)
				{
					tuple.Name += i + 1;
				}
			}
		}
		if (!table.CanAppend && !table.AllowsZeroElements)
		{
			return;
		}
		string what = item.Name.TrimEnd('s');
		if (table.ElementCount < table.MaxElementCount)
		{
			Add(new ButtonArrayElementViewModel("Add " + what, () =>
			{
				ChangeStreamLength(viewPort, destination, 1);
			}));
		}
		if (table.ElementCount > 0)
		{
			Add(new ButtonArrayElementViewModel("Remove the last " + what, () =>
			{
				ChangeStreamLength(viewPort, destination, -1);
			}));
		}
	}

	private static void ChangeStreamLength(ViewPort viewPort, int destination, int delta)
	{
		IDataModel model = viewPort.Model;
		if (!(model.GetNextRun(destination) is TableStreamRun run) || run.Start != destination || (delta < 0 && run.ElementCount < 1))
		{
			return;
		}
		viewPort.ChangeHistory.ChangeCompleted();
		ModelDelta token = viewPort.CurrentChange;
		TableStreamRun grown = (TableStreamRun)run.Append(token, delta);
		if (delta > 0)
		{
			int start = grown.Start + grown.ElementLength * (grown.ElementCount - 1);
			for (int i = 0; i < grown.ElementLength; i++)
			{
				token.ChangeData(model, start + i, 0);
			}
		}
		model.ObserveRunWritten(token, grown);
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Tools.TableTool.DataForCurrentRunChanged();
	}
}
