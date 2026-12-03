using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Character customization: the player can choose a skin tone, a clothes colour and a secondary colour (the red parts), and the game paints them over chosen slots of the
/// boy's and the girl's palettes. The ROM keeps three tables of colours (the secondary one is missing in the first release), a table that says which palette slots get painted, and a counter for each.
/// See the "graphics.characterCustomization.*" anchors.
/// </summary>
public class CharacterCustomization
{
	public const string SkinTonesAnchor = "graphics.characterCustomization.skinTones";

	public const string ClothesAnchor = "graphics.characterCustomization.clothes";

	public const string SecondaryAnchor = "graphics.characterCustomization.secondary";

	public const string RolesAnchor = "graphics.characterCustomization.roles";

	public const string SkinToneCountAnchor = "graphics.characterCustomization.skinToneCount";

	public const string ClothesCountAnchor = "graphics.characterCustomization.clothesCount";

	public const string SecondaryCountAnchor = "graphics.characterCustomization.secondaryCount";

	public const string RoleCountAnchor = "graphics.characterCustomization.roleCount";

	/// <summary>
	/// A role is 12 bytes: gender, context, four skin slots (main, shadow, highlight, outline), three clothes slots and three secondary slots (0xFF = not used).
	/// The first release's roles had only 9 bytes of content (the last three bytes were padding): they are read without secondary slots.
	/// </summary>
	public const int RoleLength = 12;

	/// <summary>
	/// A role is 12 bytes: gender, context, four skin slots (main, shadow, highlight, outline), three clothes slots and three secondary slots (0xFF = not used).
	/// The first release's roles had only 9 bytes of content (the last three bytes were padding): they are read without secondary slots.
	/// </summary>
	public const int LegacyRoleLength = 9;

	private readonly IDataModel model;

	private readonly CharacterAnchorNames names;

	public CharacterColorTable SkinTones { get; }

	public CharacterColorTable Clothes { get; }

	/// <summary>The secondary colours (the red parts of the sprites). Check <see cref="P:HavenSoft.HexManiac.Core.Models.CharacterCustomization.HasSecondary" />: a ROM from before the secondary colour has no such table.</summary>
	public CharacterColorTable Secondary { get; }

	/// <summary>The anchors this ROM's customization is described with.</summary>
	public CharacterAnchorNames Names => names;

	/// <summary>True if the ROM has the secondary colour table and its counter (and the roles name the slots of the red parts).</summary>
	public bool HasSecondary
	{
		get
		{
			if (names.HasSecondaryNames)
			{
				return Secondary.Exists;
			}
			return false;
		}
	}

	public ITableRun RoleRun
	{
		get
		{
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, names.Roles);
			if (address < 0 || address >= model.Count)
			{
				return null;
			}
			if (!(model.GetNextRun(address) is ITableRun run) || run.Start != address)
			{
				return null;
			}
			return run;
		}
	}

	public CharacterCustomization(IDataModel model, Func<ModelDelta> tokenFactory)
	{
		this.model = model;
		names = CharacterAnchorNames.For(model);
		SkinTones = new CharacterColorTable(model, tokenFactory, CharacterColorKind.SkinTone, names);
		Clothes = new CharacterColorTable(model, tokenFactory, CharacterColorKind.Clothes, names);
		Secondary = new CharacterColorTable(model, tokenFactory, CharacterColorKind.Secondary, names);
	}

	/// <summary>True if the metadata describes both colour tables, the roles and the counters (the first release's anchor names count too). The secondary colour is optional.</summary>
	public static bool IsSupported(IDataModel model)
	{
		if (model == null)
		{
			return false;
		}
		CharacterAnchorNames names = CharacterAnchorNames.For(model);
		string[] array = new string[3] { names.SkinToneCount, names.ClothesCount, names.RoleCount };
		foreach (string name in array)
		{
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
			if (address < 0 || address >= model.Count)
			{
				return false;
			}
		}
		array = new string[3] { names.SkinTones, names.Clothes, names.Roles };
		foreach (string name2 in array)
		{
			int address2 = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name2);
			if (address2 < 0 || address2 >= model.Count)
			{
				return false;
			}
			if (!(model.GetNextRun(address2) is ITableRun run) || run.Start != address2)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>The roles the ROM lists: for every kind of picture of the boy and the girl, which palette slots get the colours.</summary>
	public IReadOnlyList<CharacterRole> ReadRoles()
	{
		List<CharacterRole> roles = new List<CharacterRole>();
		ITableRun run = RoleRun;
		int countAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, names.RoleCount);
		if (run == null || run.ElementLength < 9 || countAddress < 0 || countAddress >= model.Count)
		{
			return roles;
		}
		int count = Math.Min(model[countAddress], run.ElementCount);
		bool hasSecondarySlots = HasSecondary && run.ElementLength >= 12;
		for (int i = 0; i < count; i++)
		{
			int start = run.Start + run.ElementLength * i;
			int[] secondary = (hasSecondarySlots ? new int[3]
			{
				Slot(9),
				Slot(10),
				Slot(11)
			} : null);
			roles.Add(new CharacterRole(model[start], model[start + 1], new int[4]
			{
				Slot(2),
				Slot(3),
				Slot(4),
				Slot(5)
			}, new int[3]
			{
				Slot(6),
				Slot(7),
				Slot(8)
			}, secondary));
			int Slot(int offset)
			{
				if (model[start + offset] >= 16)
				{
					return -1;
				}
				return model[start + offset];
			}
		}
		return roles;
	}

	public CharacterRole FindRole(int gender, int context)
	{
		return ReadRoles().FirstOrDefault((CharacterRole role) => role.Gender == gender && role.Context == context);
	}
}
