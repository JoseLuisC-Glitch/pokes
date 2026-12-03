using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunOffsetRenderSegment : ArrayRunElementSegment
{
	private ISpriteRun previousRun;

	private IPixelViewModel previousRender;

	public string Background { get; }

	public int BackgroundX { get; }

	public int BackgroundY { get; }

	public int BackgroundWidth { get; }

	public int BackgroundHeight { get; }

	public string Foreground { get; }

	public int X { get; }

	public int Y { get; }

	public string TargetFieldX { get; }

	public string TargetFieldY { get; }

	public override string SerializeFormat => $"{Name}|render={Background}|{BackgroundX}|{BackgroundY}|{BackgroundWidth}|{BackgroundHeight}|{Foreground}|{X}|{Y}|{TargetFieldX}|{TargetFieldY}";

	public ArrayRunOffsetRenderSegment(string name, string contract)
		: base(name, ElementContentType.Integer, 0)
	{
		string[] parts = contract.Split("|");
		Background = Get(parts, 0);
		BackgroundX = GetInt(parts, 1);
		BackgroundY = GetInt(parts, 2);
		BackgroundWidth = GetInt(parts, 3);
		BackgroundHeight = GetInt(parts, 4);
		Foreground = Get(parts, 5);
		X = GetInt(parts, 6);
		Y = GetInt(parts, 7);
		TargetFieldX = Get(parts, 8);
		TargetFieldY = Get(parts, 9);
	}

	public IPixelViewModel RenderBackground(IDataModel model)
	{
		if (!(model.GetNextRun(model.GetAddressFromAnchor(new ModelDelta(), -1, Background)) is ISpriteRun spriteRun))
		{
			return null;
		}
		if (spriteRun == previousRun)
		{
			return previousRender;
		}
		ReadonlyPixelViewModel readonlyPixelViewModel = ReadonlyPixelViewModel.Crop(SpriteDecorator.BuildSprite(model, spriteRun), BackgroundX, BackgroundY, BackgroundWidth, BackgroundHeight);
		ISpriteRun spriteRun2 = spriteRun;
		IPixelViewModel pixelViewModel = readonlyPixelViewModel;
		previousRun = spriteRun2;
		previousRender = pixelViewModel;
		return readonlyPixelViewModel;
	}

	private static string Get(string[] array, int index)
	{
		if (array.Length <= index)
		{
			return string.Empty;
		}
		return array[index];
	}

	private static int GetInt(string[] array, int index)
	{
		if (array.Length <= index || !int.TryParse(array[index], out var result))
		{
			return 0;
		}
		return result;
	}
}
