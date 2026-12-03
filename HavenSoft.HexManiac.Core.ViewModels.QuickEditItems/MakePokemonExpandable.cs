using System;
using System.Linq;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class MakePokemonExpandable : IQuickEditItem
{
	private const string PokemonCountConstant = "data.pokemon.count";

	private const string PokedexCountConstant = "data.pokedex.count";

	public string Name => "Make Pokemon Expandable";

	public string Description => "Make it possible to expand the number of pokemon in the game." + Environment.NewLine + "Change the game's code to make the Egg/Unown pokemon IDs update as new pokemon are added." + Environment.NewLine + "Add additional bits for pokedex seen/caught flags for the new pokemon." + Environment.NewLine + "TODO Update Hall-of-Fame data to allow 16 bits per pokemon." + Environment.NewLine;

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Pokemon-Expansion-Explained";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPort)
	{
		if (!(viewPort is ViewPort))
		{
			return false;
		}
		if (viewPort.Model.GetGameCode() != "BPRE0")
		{
			return false;
		}
		ITableRun table = viewPort.Model.GetTable("data.pokemon.names");
		if (table == null || table.ElementCount != 412)
		{
			return false;
		}
		if ((viewPort.Model.GetMatchedWords("data.pokemon.count")?.Count ?? 0) > 0)
		{
			return false;
		}
		return true;
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		IEditableViewPort viewPort = (IEditableViewPort)viewPortInterface;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		int freespace = UpdatePokedexFlagsCode(viewPort, token);
		int pokecount = UpdateConstants(viewPort, token);
		int loadPokeCountFunctions = AddPokemonThumbConstantCode(viewPort, token, pokecount, freespace);
		UpdatePokemonThumbConstants(viewPort, token, loadPokeCountFunctions);
		int dexCount = viewPort.Model.GetTable("data.pokedex.stats").ElementCount;
		int loadDexCountFunctions = AddPokedexThumbConstantCode(viewPort, token, dexCount);
		UpdatePokedexThumbConstants(viewPort, token, dexCount, loadDexCountFunctions);
		UpdatePlayCryInternal(viewPort, token);
		UpdateOriginalTablesToMatchLengthToConstants(viewPort, token);
		return Task.FromResult(ErrorInfo.NoError);
	}

	private int UpdateConstants(IEditableViewPort viewPort, ModelDelta token)
	{
		IDataModel model = viewPort.Model;
		int pokecount = model.GetTable("data.pokemon.names").ElementCount;
		int[] pokeCount0 = new int[2] { 1478153, 1487548 };
		int[] pokeCount1 = new int[4] { 275008, 831840, 831852, 1327628 };
		int[] pokeCount2 = new int[1] { 1239728 };
		int[] array = pokeCount0;
		foreach (int address in array)
		{
			model.WriteMultiByteValue(address, 2, token, pokecount);
		}
		array = pokeCount1;
		foreach (int address2 in array)
		{
			model.WriteMultiByteValue(address2, 2, token, pokecount - 1);
		}
		array = pokeCount2;
		foreach (int address3 in array)
		{
			model.WriteMultiByteValue(address3, 2, token, pokecount + 1);
		}
		array = pokeCount0;
		foreach (int address4 in array)
		{
			model.ObserveRunWritten(token, new WordRun(address4, "data.pokemon.count", 2, 0, 1));
		}
		array = pokeCount1;
		foreach (int address5 in array)
		{
			model.ObserveRunWritten(token, new WordRun(address5, "data.pokemon.count", 2, -1, 1));
		}
		array = pokeCount2;
		foreach (int address6 in array)
		{
			model.ObserveRunWritten(token, new WordRun(address6, "data.pokemon.count", 2, 1, 1));
		}
		return pokecount;
	}

	private int AddPokemonThumbConstantCode(IEditableViewPort viewPort, ModelDelta token, int pokecount, int freespace)
	{
		IDataModel model = viewPort.Model;
		byte[] newCode = viewPort.Tools.CodeTool.Parser.Compile(token, model, freespace, "ldr r0, [pc, <pokecount>]", "bx  lr", "ldr r1, [pc, <pokecount>]", "bx  lr", "ldr r2, [pc, <pokecount>]", "bx  lr", "ldr r3, [pc, <pokecount>]", "bx  lr", "ldr r4, [pc, <pokecount>]", "bx  lr", "ldr r5, [pc, <pokecount>]", "bx  lr", "ldr r6, [pc, <pokecount>]", "bx  lr", "ldr r7, [pc, <pokecount>]", "bx  lr", "ldr r0, [pc, <pokecountMinusTwo>]", "bx  lr", "ldr r1, [pc, <pokecountMinusTwoShiftToHighBits>]", "bx  lr", "ldr r4, [pc, <pokecount>]", "add r4, r4, r0", "sub r4, 161", "bx  lr", "pokecount: .word 0", "pokecountMinusTwo: .word 0", "pokecountMinusTwoShiftToHighBits: .word 0").ToArray();
		token.ChangeData(model, freespace, newCode);
		int wordOffset = 48;
		model.WriteMultiByteValue(freespace + wordOffset, 4, token, pokecount);
		model.WriteMultiByteValue(freespace + wordOffset + 4, 4, token, pokecount - 2);
		model.WriteMultiByteValue(freespace + wordOffset + 8, 4, token, pokecount - 2 << 16);
		model.ObserveRunWritten(token, new WordRun(freespace + wordOffset, "data.pokemon.count", 2, 0, 1));
		model.ObserveRunWritten(token, new WordRun(freespace + wordOffset + 4, "data.pokemon.count", 2, -2, 1));
		model.ObserveRunWritten(token, new WordRun(freespace + wordOffset + 10, "data.pokemon.count", 2, -2, 1));
		return freespace;
	}

	private void UpdatePokemonThumbConstants(IEditableViewPort viewPort, ModelDelta token, int pokecountFunctionAddress)
	{
		IDataModel model = viewPort.Model;
		int[][] registerUpdates = new int[8][]
		{
			new int[51]
			{
				65530, 71888, 174106, 183980, 523794, 943504, 656496, 995762, 1032150, 895924,
				896026, 608794, 276326, 277570, 278108, 278782, 1130176, 1130208, 332942, 336244,
				338046, 341456, 326306, 326750, 326796, 326818, 326916, 1158174, 1158612, 1158640,
				1159216, 1159578, 476760, 476968, 477064, 486380, 486600, 73588, 285132, 60564,
				60780, 61668, 61872, 618098, 618374, 618662, 618814, 618962, 619006, 266202,
				618506
			},
			new int[35]
			{
				820124, 821078, 821292, 234190, 234748, 235852, 236480, 238132, 55268, 55380,
				72042, 78724, 78848, 78988, 154616, 159216, 178600, 182728, 105636, 105818,
				830752, 992228, 994866, 996004, 996070, 265484, 1436640, 1151994, 1159452, 476708,
				476912, 486360, 486552, 73532, 618360
			},
			new int[4] { 159374, 60734, 61826, 618492 },
			new int[1] { 326374 },
			new int[3] { 262198, 262566, 1239716 },
			new int[0],
			new int[0],
			new int[1] { 655908 }
		};
		for (int register = 0; register < 8; register++)
		{
			int[] array = registerUpdates[register];
			foreach (int address in array)
			{
				token.ChangeData(model, address, compile(address, register));
			}
		}
		token.ChangeData(model, 1062694, viewPort.Tools.CodeTool.Parser.Compile(token, model, 1062694, $"bl <{pokecountFunctionAddress + 32:X6}>").ToArray());
		token.ChangeData(model, 781474, viewPort.Tools.CodeTool.Parser.Compile(token, model, 781474, $"bl <{pokecountFunctionAddress + 36:X6}>").ToArray());
		token.ChangeData(model, 1239732, viewPort.Tools.CodeTool.Parser.Compile(token, model, 1239732, $"bl <{pokecountFunctionAddress + 40:X6}>").ToArray());
		byte[] compile(int adr, int reg)
		{
			return viewPort.Tools.CodeTool.Parser.Compile(token, model, adr, $"bl <{pokecountFunctionAddress + reg * 4:X6}>").ToArray();
		}
	}

	private int AddPokedexThumbConstantCode(IEditableViewPort viewPort, ModelDelta token, int dexCount)
	{
		IDataModel model = viewPort.Model;
		int insertPoint = 1407080;
		byte[] newCode = viewPort.Tools.CodeTool.Parser.Compile(token, model, insertPoint, "ldr r0, [pc, <dexcount>]", "lsl r0, r0, #3", "bx  lr", "nop", "ldr r2, [pc, <dexcount>]", "bx  lr", "dexcount: .word 0").ToArray();
		token.ChangeData(model, insertPoint, newCode);
		int wordOffset = 12;
		model.WriteMultiByteValue(insertPoint + wordOffset, 4, token, dexCount);
		model.ObserveRunWritten(token, new WordRun(insertPoint + wordOffset, "data.pokedex.count", 2, 0, 1));
		return insertPoint;
	}

	private void UpdatePokedexThumbConstants(IEditableViewPort viewPort, ModelDelta token, int dexCount, int dexcountFunctionAddress)
	{
		int[] array = new int[5] { 560804, 1062868, 1063024, 1063200, 1068072 };
		foreach (int address in array)
		{
			viewPort.Model.WriteMultiByteValue(address, 2, token, dexCount - 1);
			viewPort.Model.ObserveRunWritten(token, new WordRun(address, "data.pokedex.count", 2, -1, 1));
		}
		IDataModel model = viewPort.Model;
		compile(1058284, 0);
		compile(1062196, 8);
		byte[] compile(int adr, int offset)
		{
			return viewPort.Tools.CodeTool.Parser.Compile(token, model, adr, $"bl <{dexcountFunctionAddress + offset:X6}>").ToArray();
		}
	}

	/// <summary>
	/// PlayCryInternal has a switch-statement at the end that limits the number of pokemon to 512 (128*4).
	/// We can rewrite that function to remove the limit and simplify the code.
	/// </summary>
	private void UpdatePlayCryInternal(IEditableViewPort viewPort, ModelDelta token)
	{
		int scriptStart = 467138;
		int scriptLength = 70;
		int gMPlay_PokemonCry = 33783500;
		int SpeciesToCryId = 275204;
		int SetPokemonCryTone = 1959480;
		string script = $"\r\n            sound_PlayCryInternal_After_SetPokemonCryPriority:\r\n               mov   r0, r7\r\n               bl    <{SpeciesToCryId:X6}>\r\n               mov   r1, #12\r\n               mul   r0, r1\r\n               mov   r1, r9   @ if (v0 == 0) use sound.pokemon.cry.normal. Else use sound.pokemon.cry.growl\r\n               cmp   r1, #0\r\n               beq   <use_normal_cry>\r\n               ldr   r1, [pc, <growl_cry>]\r\n               b     <next>\r\n            use_normal_cry:\r\n               ldr   r1, [pc, <normal_cry>]\r\n               b     <next>\r\n               nop\r\n            growl_cry:  .word <sound.pokemon.cry.growl>\r\n            normal_cry: .word <sound.pokemon.cry.normal>\r\n            0720E4:     .word 0x3A98   @ 15000, needed to be right here for earlier in the function.\r\n            next:\r\n               add   r0, r0, r1 @ r0 = index into chosen table\r\n               bl    <{SetPokemonCryTone:X6}>\r\n               ldr   r1, [pc, <gMPlay_PokemonCry>]\r\n               str   r0, [r1, #0]\r\n               add   sp, #4\r\n               pop   {{r3-r5}}\r\n               mov   r8, r3\r\n               mov   r9, r4\r\n               mov   r10, r5\r\n               pop   {{r4-r7}}\r\n               pop   {{r0}}\r\n               bx    r0\r\n               nop\r\n            gMPlay_PokemonCry: .word 0x{gMPlay_PokemonCry:X8}";
		viewPort.Tools.CodeTool.Parser.Compile(token, viewPort.Model, 467138, script.SplitLines());
		viewPort.Model.ClearFormatAndData(token, scriptStart + scriptLength, 152);
	}

	/// <summary>
	/// The save file needs to save 1 bit per pokemon to know if it's been caught, and another bit to know if it's been seen.
	/// These are stored in two arrays in SaveBlock2.
	/// We want to extend the space allocated for each of those arrays to allow for more pokemon.
	///
	/// This function updates ClearPokedexFlags and sub_8104AB0 to use the new expanded arrays.
	/// These 0x200 bytes for caught and 0x200 for seen, meaning you can have up to 4096 pokemon without running out of flags.
	/// </summary>
	private int UpdatePokedexFlagsCode(IEditableViewPort viewPort, ModelDelta token)
	{
		string code_ClearPokedexFlags = "\r\n0549AC:\r\n    push {lr}\r\n    bl   <104B2C>\r\n    pop  {pc}\r\n@ 0x20 bytes free at 0549B4\r\n";
		string code_sub_8104AB0 = "\r\n@ New sub_8104AB0\r\n@ old location is 0x028 and 0x05C, 0x034 bytes each for owned and seen\r\n@ new location is 0xB20 and 0xD20, 0x200 bytes each for owned and seen\r\n104AB0: @ (u16 nationalDexNo, u8 caseId, bool8 indexIsSpecies)\r\n    push  {r4-r6, lr}\r\n    mov   r5, r1      @ r5 = caseId\r\n    cmp   r2, #0\r\n    beq   <104ABC>\r\n    bl    <043298>  @ SpeciesToNationalPokedexNum\r\n104ABC:\r\n    sub   r0, r0, #1\r\n    lsr   r4, r0, #3 @ r4 = dexNum/8 (byte offset)\r\n    mov   r1, #7\r\n    and   r0, r1     @ r3 = dexNum%8 (bit offset)\r\n    mov   r6, #1\r\n    lsl   r6, r0     @ r6 = bit to get/set\r\n    mov   r0, #0     @ default return value -> 0\r\n    ldr   r2, [pc, <gSaveBlock2Ptr>]\r\n    ldr   r2, [r2]\r\n    add   r2, r4          @ r2 = byte to get/set within the save block. Still needs the start of the array added (0xB20 or 0xD20)\r\n    cmp   r5, #0\r\n    beq   <case0> @ get seen\r\n    cmp   r5, #1\r\n    beq   <case1> @ get caught\r\n    cmp   r5, #2\r\n    beq   <case2> @ set seen\r\n    cmp   r5, #3\r\n    beq   <case3> @ set caught\r\n    b     <after_switch>\r\ncase0: @ FLAG_GET_SEEN\r\n    mov   r1, #0xD2  @ seen\r\n    lsl   r1, #4\r\n    ldrb  r1, [r2, r1]\r\n    and   r1, r6\r\n    cmp   r1, #0\r\n    beq   <after_switch>\r\n    mov   r0, #1\r\n    b     <after_switch>\r\ncase1: @ FLAG_GET_CAUGHT\r\n    mov   r1, #0xB2  @ caught\r\n    lsl   r1, #4\r\n    ldrb  r1, [r2, r1]\r\n    and   r1, r6\r\n    cmp   r1, #0\r\n    beq   <after_switch>\r\n    mov   r0, #1\r\n    b     <after_switch>\r\ncase2: @ FLAG_SET_SEEN\r\n    mov   r1, #0xD2  @ seen\r\n    lsl   r1, #4\r\n    ldrb  r0, [r2, r1]\r\n    orr   r0, r6\r\n    strb  r0, [r2, r1]\r\n    mov   r0, #0\r\n    b     <after_switch>\r\ncase3: @ FLAG_SET_CAUGHT\r\n    mov   r1, #0xD2  @ seen\r\n    lsl   r1, #4\r\n    ldrb  r0, [r2, r1]\r\n    orr   r0, r6\r\n    strb  r0, [r2, r1]\r\n    mov   r1, #0xB2  @ caught\r\n    lsl   r1, #4\r\n    ldrb  r0, [r2, r1]\r\n    orr   r0, r6\r\n    strb  r0, [r2, r1]\r\n    mov   r0, #0\r\nafter_switch:\r\n    pop   {r4-r6, pc}\r\ngSaveBlock2Ptr: 0x0300500C\r\nnew_ClearPokedexFlags: @ 104B2C\r\n    push  {r4, r5, lr}\r\n    mov   r4, #80\r\n    ldr   r5, =0x0300500C @ gSaveBlock2Ptr\r\n    ldr   r5, [r5]\r\n    mov   r0, #0xB2\r\n    lsl   r0, #4\r\n    add   r0, r5\r\n    mov   r1, #0\r\n    lsl   r2, r4, #2\r\n    bl    <1E5ED8>   @ memset(gSaveBlock2Ptr->0xB20, 0, 0x200) (caught flags)\r\n    mov   r0, #0xD2\r\n    lsl   r0, #4\r\n    add   r0, r5\r\n    mov   r1, #0\r\n    lsl   r2, r4, #2\r\n    bl    <1E5ED8>   @ memset(gSaveBlock2Ptr->0xD20, 0, 0x200) (seen flags)\r\n    pop   {r4, r5, pc}\r\n@ 100 spare bytes left\r\n";
		IDataModel model = viewPort.Model;
		model.ClearFormatAndData(token, 346540, 40);
		model.ClearFormatAndData(token, 1067696, 268);
		viewPort.Tools.CodeTool.Parser.Compile(token, model, 346540, code_ClearPokedexFlags.SplitLines());
		viewPort.Tools.CodeTool.Parser.Compile(token, model, 1067696, code_sub_8104AB0.SplitLines());
		return 1067864;
	}

	private void UpdateOriginalTablesToMatchLengthToConstants(IEditableViewPort viewPort, ModelDelta token)
	{
		UpdateLength("data.pokemon.names", "data.pokemon.count", viewPort.Model, token);
		UpdateLength("data.pokedex.stats", "data.pokedex.count", viewPort.Model, token);
	}

	private void UpdateLength(string tableName, string lengthConstant, IDataModel model, ModelDelta token)
	{
		ITableRun table = model.GetTable(tableName);
		if (table != null)
		{
			string originalFromat = table.FormatString;
			string newFormat = originalFromat.Substring(0, originalFromat.LastIndexOf("]") + 1);
			newFormat += lengthConstant;
			if (!ArrayRun.TryParse(model, newFormat, table.Start, table.PointerSources, out ITableRun newPokedex).HasError)
			{
				model.ObserveRunWritten(token, newPokedex);
			}
		}
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
