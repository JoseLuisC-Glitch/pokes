using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class DecapNames : IQuickEditItem
{
	public string Name => "Decapitalize Names";

	public string Description => "Decapitalize names of Pokemon, Species, Moves, Abilities, Items, Trainers, Types, and Natures";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Decapitalization-Explained";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPort)
	{
		return viewPort is ViewPort;
	}

	public async Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		if (!(viewPortInterface is ViewPort viewPort))
		{
			return ErrorInfo.NoError;
		}
		IDataModel model = viewPort.Model;
		await viewPort.UpdateProgress(0.0);
		string[] array = new string[13]
		{
			"data.abilities.names", "data.pokemon.type.contest.names", "data.decorations.stats", "data.pokedex.stats", "data.items.stats", "data.pokemon.moves.names", "data.pokemon.names", "data.trainers.classes.names", "data.trainers.stats", "data.pokemon.type.names",
			"data.items.berry.stats", "data.pokemon.contest.stats", "data.pokemon.trades"
		};
		foreach (string tableName in array)
		{
			int tableAddress = model.GetAddressFromAnchor(viewPort.CurrentChange, -1, tableName);
			if (tableAddress == -134217728)
			{
				continue;
			}
			IFormattedRun tableRun = model.GetNextRun(tableAddress);
			if (tableRun.Start != tableAddress || !(tableRun is ITableRun table))
			{
				continue;
			}
			int offset = 0;
			for (int j = 0; j < table.ElementContent.Count; j++)
			{
				if (table.ElementContent[j].Type == ElementContentType.PCS)
				{
					for (int k = 0; k < table.ElementCount; k++)
					{
						Decapitalize(model, viewPort.CurrentChange, table.Start + table.ElementLength * k + offset);
					}
				}
				offset += table.ElementContent[j].Length;
			}
		}
		await viewPort.UpdateProgress(0.1);
		array = new string[20]
		{
			"data.maps.names", "data.pokemon.natures.names", "data.abilities.descriptions", "data.battle.text", "data.maps.dungeons.stats", "data.menus.text.options", "data.menus.text.pc", "data.menus.text.pcoptions", "data.menus.text.pokemon", "data.pokedex.habitat.names",
			"data.pokemon.moves.details.fallback.names", "data.text.menu.pause", "data.text.menu.pokemon.options", "scripts.newgame.names.female", "scripts.newgame.names.male", "scripts.newgame.names.rival", "data.maps.dungeons.stats", "scripts.text.names", "scripts.text.interviews", "scripts.text.destinations"
		};
		foreach (string tableName2 in array)
		{
			int tableAddress2 = model.GetAddressFromAnchor(viewPort.CurrentChange, -1, tableName2);
			if (tableAddress2 == -134217728)
			{
				continue;
			}
			IFormattedRun tableRun2 = model.GetNextRun(tableAddress2);
			if (tableRun2.Start != tableAddress2 || !(tableRun2 is ITableRun table2))
			{
				continue;
			}
			for (int l = 0; l < table2.ElementCount; l++)
			{
				foreach (ArrayRunPointerSegment segment in table2.ElementContent.OfType<ArrayRunPointerSegment>())
				{
					if (!(segment.InnerFormat != "\"\""))
					{
						int offset2 = table2.ElementContent.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length);
						int destination = model.ReadPointer(table2.Start + table2.ElementLength * l + offset2);
						Decapitalize(model, viewPort.CurrentChange, destination);
					}
				}
			}
		}
		ITableRun parent = model.GetTable("scripts.text.multichoice");
		if (parent != null)
		{
			for (int i2 = 0; i2 < parent.ElementCount; i2++)
			{
				int destination2 = model.ReadPointer(parent.Start + parent.ElementLength * i2);
				if (model.GetNextRun(destination2) is ITableRun child)
				{
					for (int j2 = 0; j2 < child.ElementCount; j2++)
					{
						destination2 = model.ReadPointer(child.Start + child.ElementLength * j2);
						Decapitalize(model, viewPort.CurrentChange, destination2);
					}
				}
			}
		}
		foreach (string anchor in model.Anchors)
		{
			if (model.GetNextRun(model.GetAddressFromAnchor(viewPort.CurrentChange, -1, anchor)) is PCSRun pcs)
			{
				Decapitalize(model, viewPort.CurrentChange, pcs.Start);
			}
		}
		int address = model.GetGameCode() switch
		{
			"BPRE0" => 441832, 
			"BPGE0" => 441832, 
			"BPRE1" => 441852, 
			"BPGE1" => 441852, 
			_ => -1, 
		};
		if (address >= 0)
		{
			int destination3 = model.ReadPointer(address);
			Decapitalize(model, viewPort.CurrentChange, destination3, startLowercase: true);
			Decapitalize(model, viewPort.CurrentChange, destination3 + 2, startLowercase: true);
		}
		await viewPort.UpdateProgress(0.2);
		ISet<int> scriptAddresses = Flags.GetAllTopLevelScripts(model);
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, viewPort.Tools.CodeTool.ScriptParser, scriptAddresses, false, 15, 103))
		{
			int offset3 = spot.Line.LineCode[0] switch
			{
				15 => 2, 
				103 => 1, 
				_ => throw new NotImplementedException(), 
			};
			int textStart = model.ReadPointer(spot.Address + offset3);
			Decapitalize(model, viewPort.CurrentChange, textStart);
		}
		await viewPort.UpdateProgress(0.3);
		List<int> findResults = model.Find(model.TextConverter.Convert("POKéMON", out var containsBadCharacters).Take(7).ToArray()).ToList();
		for (int i3 = 0; i3 < findResults.Count; i3++)
		{
			await viewPort.UpdateProgress((double)i3 / (double)findResults.Count);
			viewPort.CurrentChange.ChangeData(model, findResults[i3], model.TextConverter.Convert("Pokémon", out containsBadCharacters).Take(7).ToList());
		}
		viewPort.Refresh();
		return ErrorInfo.NoError;
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}

	private void Decapitalize(IDataModel model, ModelDelta token, int address, bool startLowercase = false)
	{
		if (address < 0 || address >= model.Count)
		{
			return;
		}
		int textLength = PCSString.ReadString(model, address, allowCharacterRepeates: true);
		if (textLength < 3 && !startLowercase)
		{
			return;
		}
		int _A = 187;
		int _a = 213;
		PCSRun run = new PCSRun(model, address, textLength);
		PCS pcs0 = run.CreateDataFormat(model, address) as PCS;
		bool previousIsCap = false;
		bool previousIsSpecial = false;
		if (pcs0 != null)
		{
			bool flag = IsCap(pcs0.ThisCharacter);
			bool flag2 = IsSpecial(model, pcs0);
			previousIsCap = flag;
			previousIsSpecial = flag2;
		}
		int start = 1;
		if (startLowercase)
		{
			previousIsCap = false;
			previousIsSpecial = true;
			start = 0;
		}
		for (int i = start; i < textLength; i++)
		{
			IDataFormat format = run.CreateDataFormat(model, address + i);
			if (format is Anchor anchor)
			{
				format = anchor.OriginalFormat;
			}
			if (!(format is PCS pcs1))
			{
				previousIsCap = false;
				continue;
			}
			bool isCap = IsCap(pcs1.ThisCharacter);
			bool isSpecial = IsSpecial(model, pcs1);
			if ((previousIsCap | previousIsSpecial) & isCap)
			{
				token.ChangeData(model, address + i, (byte)(model[address + i] - _A + _a));
			}
			bool flag3 = isCap;
			bool flag = isSpecial;
			previousIsCap = flag3;
			previousIsSpecial = flag;
		}
	}

	private bool IsCap(string c)
	{
		if (c.StartsWith("\""))
		{
			c = c.Substring(1);
		}
		if (c.Length != 1)
		{
			return false;
		}
		if ('A' <= c[0])
		{
			return c[0] <= 'Z';
		}
		return false;
	}

	private bool IsSpecial(IDataModel model, PCS pcs)
	{
		int address = pcs.Source + pcs.Position;
		if (model[address] == 27)
		{
			return true;
		}
		if (model[address] == 180)
		{
			return true;
		}
		return false;
	}
}
