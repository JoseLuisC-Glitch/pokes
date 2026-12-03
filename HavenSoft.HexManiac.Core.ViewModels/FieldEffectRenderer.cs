using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Draws the first frame of field effects for the galleries, one effect at a time and only when somebody asks for it.
/// The pictures are remembered for as long as the model's data doesn't change.
/// </summary>
public class FieldEffectRenderer
{
	private const string CacheKey = "field-effect-renderer";

	private readonly IDataModel model;

	private readonly Dictionary<int, (IPixelViewModel image, bool isPlaceholder)> rendered = new Dictionary<int, (IPixelViewModel, bool)>();

	public int RenderedCount
	{
		get
		{
			lock (rendered)
			{
				return rendered.Count;
			}
		}
	}

	private static (IPixelViewModel image, bool isPlaceholder) Placeholder => (image: new ReadonlyPixelViewModel(16, 16, new short[256], 0), isPlaceholder: true);

	private FieldEffectRenderer(IDataModel model)
	{
		this.model = model;
	}

	public static FieldEffectRenderer Get(IDataModel model)
	{
		return model.CurrentCacheScope.GetOrAdd("field-effect-renderer", () => new FieldEffectRenderer(model));
	}

	/// <summary>The first frame of an effect. An effect without pictures gets an empty square, flagged as a placeholder.</summary>
	public (IPixelViewModel image, bool isPlaceholder) Get(int index)
	{
		lock (rendered)
		{
			if (rendered.TryGetValue(index, out (IPixelViewModel, bool) existing))
			{
				return existing;
			}
			(IPixelViewModel, bool) result = Render(index) ?? Placeholder;
			rendered[index] = result;
			return result;
		}
	}

	/// <summary>Draws an effect again (its picture or palette may have been edited). Returns null, and keeps the old picture, if it can't be drawn right now.</summary>
	public (IPixelViewModel image, bool isPlaceholder)? Redraw(int index)
	{
		lock (rendered)
		{
			(IPixelViewModel, bool)? result = Render(index);
			if (!result.HasValue)
			{
				return null;
			}
			rendered[index] = result.Value;
			return result;
		}
	}

	private (IPixelViewModel image, bool isPlaceholder)? Render(int index)
	{
		try
		{
			IPixelViewModel frame = FieldEffects.RenderFirstFrame(model, index);
			return (frame == null) ? (((IPixelViewModel, bool)?)null) : new (IPixelViewModel, bool)?((frame, false));
		}
		catch (Exception)
		{
			return null;
		}
	}
}
