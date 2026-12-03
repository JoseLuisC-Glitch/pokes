namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// A hidden item is packed into the 4 bytes where other signposts keep a script pointer:
///   item (16 bits), flag offset from FLAG_HIDDEN_ITEMS_START (8 bits), quantity (7 bits), underfoot (1 bit).
/// pokeemerald-expansion has many more items and hidden-item flags, so it packs item into 11 bits and the flag offset into 13.
/// A ROM's metadata says so with the unmapped constants 'map.hiddenitem.itembits' and 'map.hiddenitem.flagbits'.
/// </summary>
public static class HiddenItemEncoding
{
	public const string ItemBitsName = "map.hiddenitem.itembits";

	public const string FlagBitsName = "map.hiddenitem.flagbits";

	public static (int itemBits, int flagBits) GetLayout(IDataModel model)
	{
		int item = ((model.TryGetUnmappedConstant("map.hiddenitem.itembits", out var i) && i.InRange(1, 24)) ? i : 16);
		int flagBits = ((model.TryGetUnmappedConstant("map.hiddenitem.flagbits", out var f) && f.InRange(1, 24)) ? f : 8);
		return (itemBits: item, flagBits: flagBits);
	}

	/// <param name="address">the start of the 4-byte union (offset 8 of the signpost)</param>
	public static int GetItem(IDataModel model, int address)
	{
		int itemBits = GetLayout(model).itemBits;
		return model.ReadMultiByteValue(address, 4) & ((1 << itemBits) - 1);
	}

	public static int GetFlagOffset(IDataModel model, int address)
	{
		var (itemBits, flagBits) = GetLayout(model);
		return (model.ReadMultiByteValue(address, 4) >>> itemBits) & ((1 << flagBits) - 1);
	}

	public static void SetItem(IDataModel model, ModelDelta token, int address, int item)
	{
		int itemBits = GetLayout(model).itemBits;
		uint mask = (uint)((1 << itemBits) - 1);
		uint word = (uint)model.ReadMultiByteValue(address, 4);
		word = (word & ~mask) | ((uint)item & mask);
		model.WriteMultiByteValue(address, 4, token, (int)word);
	}

	public static void SetFlagOffset(IDataModel model, ModelDelta token, int address, int flagOffset)
	{
		(int itemBits, int flagBits) layout = GetLayout(model);
		int itemBits = layout.itemBits;
		int flagBits = layout.flagBits;
		uint mask = (uint)((1 << flagBits) - 1 << itemBits);
		uint word = (uint)model.ReadMultiByteValue(address, 4);
		word = (word & ~mask) | ((uint)(flagOffset << itemBits) & mask);
		model.WriteMultiByteValue(address, 4, token, (int)word);
	}

	public static int MaxFlagOffset(IDataModel model)
	{
		return (1 << GetLayout(model).flagBits) - 1;
	}
}
