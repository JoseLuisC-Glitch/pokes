using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// Pictures for a drop-down that picks an overworld sprite (the berry tree stages, a Battle Frontier brain's look, an object's graphics, ...).
/// The sprites are drawn the same way the map editor and the sprite gallery draw them: first frame, with the palette the sprite asks for.
/// </summary>
public static class OverworldComboOptions
{
	/// <summary>True for the format of a struct that holds a list of overworld frames, like the elements of graphics.overworld.sprites.</summary>
	public static bool IsOverworldSpriteTable(string innerFormat)
	{
		if (!string.IsNullOrEmpty(innerFormat) && innerFormat.StartsWith("["))
		{
			return innerFormat.Contains("`osl");
		}
		return false;
	}

	/// <summary>
	/// One option per text option. A sprite that has no graphics (an unused entry) keeps its text-only option, so the others can still show pictures.
	/// </summary>
	public static IReadOnlyList<ComboOption> Render(IDataModel model, ITableRun spriteTable, IReadOnlyList<ComboOption> textOptions)
	{
		ModelTable table = new ModelTable(model, spriteTable.Start);
		IPixelViewModel defaultOW = BlockMapViewModel.GetDefaultOW(model);
		List<ComboOption> result = new List<ComboOption>(textOptions.Count);
		foreach (ComboOption option in textOptions)
		{
			IPixelViewModel image = RenderOne(model, table, defaultOW, option.Index);
			if (image == null || image == defaultOW || image.PixelData == null || image.PixelData.Length == 0)
			{
				result.Add(option);
				continue;
			}
			short[] pixels = new short[image.PixelData.Length];
			for (int i = 0; i < pixels.Length; i++)
			{
				pixels[i] = (short)((image.PixelData[i] == image.Transparent) ? (-1) : image.PixelData[i]);
			}
			result.Add(VisualComboOption.CreateFromSprite(option.Text, pixels, image.PixelWidth, option.Index, 1.0, displayIndex: true));
		}
		return result;
	}

	private static IPixelViewModel RenderOne(IDataModel model, ModelTable table, IPixelViewModel defaultOW, int index)
	{
		try
		{
			return RenderBerryTree(model, table, index) ?? ObjectEventViewModel.Render(model, table, defaultOW, index, 0, () => -1);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>
	/// The berry tree graphics only say how big a tree is: the picture comes from the berry's own frame table (listed in the berry stats).
	/// So a sprite whose frame table belongs to a berry is drawn as that berry's tree, at a growth stage with the same size.
	/// </summary>
	private static IPixelViewModel RenderBerryTree(IDataModel model, ModelTable table, int index)
	{
		ITableRun berries = model.GetTable("data.items.berry.stats");
		if (berries == null || index < 0 || index >= table.Count)
		{
			return null;
		}
		ModelTable info = table[index].GetSubTable("data");
		if (info == null || info.Count == 0 || !info[0].HasField("sprites"))
		{
			return null;
		}
		if (!(model.GetNextRun(info[0].GetAddress("sprites")) is OverworldSpriteListRun { PointerSources: not null } frames))
		{
			return null;
		}
		int treeHeight = (info[0].HasField("height") ? info[0].GetValue("height") : 32);
		foreach (int source in frames.PointerSources)
		{
			if (source >= berries.Start && source < berries.Start + berries.Length)
			{
				return ObjectEventViewModel.RenderBerryStage(model, (source - berries.Start) / berries.ElementLength, (treeHeight <= 16) ? 1 : 4);
			}
		}
		int berry = BerryTreeGraphics.FindBerryWithPictureTable(model, frames.Start);
		if (berry >= 0)
		{
			return ObjectEventViewModel.RenderBerryStage(model, berry, (treeHeight <= 16) ? 1 : 4);
		}
		return null;
	}
}
