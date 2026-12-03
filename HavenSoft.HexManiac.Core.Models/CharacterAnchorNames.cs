namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The names of the anchors that describe the character customization tables of a ROM.
/// Version 2 of the ROM's tables (with the secondary colour) lives under "graphics.characterCustomization.*".
/// The first release (no secondary colour) used "characterCustomization.*"; ROMs and metadata from then are still understood, without the secondary colour.
/// </summary>
public record CharacterAnchorNames(string SkinTones, string Clothes, string Secondary, string Roles, string SkinToneCount, string ClothesCount, string SecondaryCount, string RoleCount)
{
	public bool HasSecondaryNames
	{
		get
		{
			if (Secondary != null)
			{
				return SecondaryCount != null;
			}
			return false;
		}
	}

	public const string CurrentPrefix = "graphics.characterCustomization.";

	public const string LegacyPrefix = "characterCustomization.";

	public static readonly CharacterAnchorNames Current = new CharacterAnchorNames("graphics.characterCustomization.skinTones", "graphics.characterCustomization.clothes", "graphics.characterCustomization.secondary", "graphics.characterCustomization.roles", "graphics.characterCustomization.skinToneCount", "graphics.characterCustomization.clothesCount", "graphics.characterCustomization.secondaryCount", "graphics.characterCustomization.roleCount");

	/// <summary>The names of the first release: no secondary colour (those two names are null).</summary>
	public static readonly CharacterAnchorNames Legacy = new CharacterAnchorNames("characterCustomization.skinTones", "characterCustomization.clothes", null, "characterCustomization.roles", "characterCustomization.skinToneCount", "characterCustomization.clothesCount", null, "characterCustomization.roleCount");

	private static bool Has(IDataModel model, string name)
	{
		if (name == null)
		{
			return false;
		}
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		if (address >= 0)
		{
			return address < model.Count;
		}
		return false;
	}

	private bool AnyExist(IDataModel model)
	{
		if (!Has(model, SkinTones) && !Has(model, Clothes) && !Has(model, Roles) && !Has(model, SkinToneCount) && !Has(model, ClothesCount))
		{
			return Has(model, RoleCount);
		}
		return true;
	}

	/// <summary>The names this ROM uses: the current ones, unless only the old ones exist (a ROM made before the secondary colour). A ROM with neither gets the current names.</summary>
	public static CharacterAnchorNames For(IDataModel model)
	{
		if (model == null || Current.AnyExist(model))
		{
			return Current;
		}
		if (!Legacy.AnyExist(model))
		{
			return Current;
		}
		return Legacy;
	}
}
