namespace HavenSoft.HexManiac.Core.Models.Map;

public record LayoutModel(ModelArrayElement? Element)
{
	public int Width => Element?.GetValue("width") ?? (-1);

	public int Height => Element?.GetValue("height") ?? (-1);

	public MiniBlocksetModel PrimaryBlockset
	{
		get
		{
			ModelArrayElement? element = Element;
			if (element == null || !element.TryGetSubTable(Format.PrimaryBlockset, out ModelTable table))
			{
				return null;
			}
			return new MiniBlocksetModel(table[0]);
		}
	}

	public MiniBlocksetModel SecondaryBlockset
	{
		get
		{
			ModelArrayElement? element = Element;
			if (element == null || !element.TryGetSubTable(Format.SecondaryBlockset, out ModelTable table))
			{
				return null;
			}
			return new MiniBlocksetModel(table[0]);
		}
	}

	public int BorderBlockAddress => Element?.GetAddress(Format.BorderBlock) ?? (-134217728);

	public BlockCells BlockMap
	{
		get
		{
			int start = Element?.GetAddress(Format.BlockMap) ?? (-134217728);
			return new BlockCells(Element?.Model, start, Width, Height);
		}
	}
}
