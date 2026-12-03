using HavenSoft.HexManiac.Core.ViewModels.Map;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record MiniBlocksetModel(ModelArrayElement? Element)
{
	public int Start => Element?.Start ?? (-134217728);

	public int BlocksAddress => Element?.GetAddress(Format.Blocks) ?? (-134217728);

	public int TilesetAddress => Element?.GetAddress(Format.Tileset) ?? (-134217728);

	public int PaletteAddress => Element?.GetAddress(Format.Palette) ?? (-134217728);

	public int AttributeAddress => Element?.GetAddress(Format.BlockAttributes) ?? (-134217728);

	public BlocksetModel FullBlocksetModel => new BlocksetModel(Element.Model, Element.Start);

	public TileAttribute Attribute(int index)
	{
		int start = AttributeAddress;
		if (start == -134217728)
		{
			return null;
		}
		int length = (Element.Model.IsFRLG() ? 4 : 2);
		return TileAttribute.Create(Element.Model.RawData, start + length * index, length);
	}
}
