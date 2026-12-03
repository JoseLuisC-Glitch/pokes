using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class MapAnimationTilesRun : BaseRun, ITableRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload, IUpdateFromParentRun
{
	public const string ParentTileCountField = "tiles";

	public const string ParentFrameCountField = "frames";

	public static readonly string SharedFormatString = "`mat`";

	private readonly IDataModel model;

	public bool CanAppend => true;

	public override int Length => ElementCount * ElementLength;

	public override string FormatString => SharedFormatString;

	public int ElementCount { get; }

	public int ElementLength => 4;

	public IReadOnlyList<string> ElementNames { get; } = new List<string>();

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	string IUpdateFromParentRun.RepointContentShortName => "Tiles";

	/// <summary>The palette anchor the frames use, or null if there isn't one.</summary>
	public string PaletteHint { get; }

	public MapAnimationTilesRun(IDataModel model, int start, SortedSpan<int> sources)
		: base(start, sources)
	{
		this.model = model;
		int primarySource = sources[0];
		ElementCount = model.ReadMultiByteValue(primarySource + 4, 2);
		int tileCount = model[primarySource + 7];
		PaletteHint = FindPaletteHint(model, primarySource);
		string hint = ((PaletteHint == null) ? string.Empty : ("|" + PaletteHint));
		ElementContent = new ArrayRunPointerSegment[1]
		{
			new ArrayRunPointerSegment(model.FormatRunFactory, "frame", $"`uct4x{tileCount}{hint}`")
		};
	}

	public static string FindPaletteHint(IDataModel model, int entryAddress)
	{
		if (model.GetNextRun(entryAddress) is ITableRun owner && owner.Start <= entryAddress)
		{
			string anchor = model.GetAnchorFromAddress(-1, owner.Start);
			if (!string.IsNullOrEmpty(anchor) && anchor.EndsWith(".table"))
			{
				string paletteAnchor = anchor.Substring(0, anchor.Length - ".table".Length) + ".palette";
				if (model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, paletteAnchor) >= 0)
				{
					return paletteAnchor;
				}
			}
		}
		return null;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return this.CreateSegmentDataFormat(data, index);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new MapAnimationTilesRun(model, Start, newPointerSources);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		return new MapAnimationTilesRun(model, start, pointerSources);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		int parent = PointerSources[0];
		model.WriteMultiByteValue(parent + 4, 2, token, ElementCount + length);
		return UpdateFromParent(token, 1, parent);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		throw new NotImplementedException();
	}

	IUpdateFromParentRun IUpdateFromParentRun.UpdateFromParent(ModelDelta token, int segmentIndex, int pointerSource)
	{
		return UpdateFromParent(token, segmentIndex, pointerSource);
	}

	public MapAnimationTilesRun UpdateFromParent(ModelDelta token, int segmentIndex, int pointerSource)
	{
		switch (segmentIndex)
		{
		case 1:
		{
			int newTableCount = model.ReadMultiByteValue(pointerSource + 4, 2);
			MapAnimationTilesRun self = model.RelocateForExpansion(token, this, newTableCount * 4);
			for (int j = ElementCount; j < newTableCount; j++)
			{
				model.WritePointer(token, self.Start + 4 * j, -134217728);
			}
			return new MapAnimationTilesRun(model, self.Start, self.PointerSources);
		}
		case 3:
		{
			byte newTileCount = model[pointerSource + 7];
			TilesetFormat tilesetFormat = new TilesetFormat(4, newTileCount, -1, PaletteHint);
			for (int i = 0; i < ElementCount; i++)
			{
				int destination = model.ReadPointer(Start + ElementLength * i);
				if (destination != -134217728)
				{
					ISpriteRun child = (ISpriteRun)model.GetNextRun(destination);
					ISpriteRun newChild = model.RelocateForExpansion(token, child, newTileCount * 32);
					model.ObserveRunWritten(token, new TilesetRun(tilesetFormat, model, newChild.Start, newChild.PointerSources));
				}
			}
			return this;
		}
		default:
			return this;
		}
	}
}
