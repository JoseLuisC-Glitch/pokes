namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public interface IDataFormatVisitor
{
	void Visit(Undefined dataFormat, byte data);

	void Visit(None dataFormat, byte data);

	void Visit(UnderEdit dataFormat, byte data);

	void Visit(Pointer pointer, byte data);

	void Visit(Anchor anchor, byte data);

	void Visit(SpriteDecorator decorator, byte data);

	void Visit(StreamEndDecorator decorator, byte data);

	void Visit(PCS pcs, byte data);

	void Visit(EscapedPCS pcs, byte data);

	void Visit(ErrorPCS pcs, byte data);

	void Visit(Ascii ascii, byte data);

	void Visit(Braille braille, byte data);

	void Visit(Integer integer, byte data);

	void Visit(IntegerEnum integer, byte data);

	void Visit(IntegerHex integer, byte data);

	void Visit(EggSection section, byte data);

	void Visit(EggItem item, byte data);

	void Visit(PlmItem item, byte data);

	void Visit(BitArray array, byte data);

	void Visit(MatchedWord word, byte data);

	void Visit(EndStream stream, byte data);

	void Visit(LzMagicIdentifier lz, byte data);

	void Visit(LzGroupHeader lz, byte data);

	void Visit(LzCompressed lz, byte data);

	void Visit(LzUncompressed lz, byte data);

	void Visit(UncompressedPaletteColor color, byte data);

	void Visit(Tuple tuple, byte data);
}
