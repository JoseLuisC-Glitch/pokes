using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class MakeTutorsExpandable : IQuickEditItem
{
	public string Name => "Make Tutors Expandable";

	public string Description => "The initial games limited to have exactly 18 (FireRed) or no more than 32 (Emerald) tutors." + Environment.NewLine + "This change will allow you to freely add new tutors, up to 256.";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Tutor-Expansion-Explained";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPortInterface)
	{
		if (!(viewPortInterface is ViewPort viewPort))
		{
			return false;
		}
		NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
		int specialsAddress = viewPort.Model.GetAddressFromAnchor(token, -1, "scripts.commands.events.specials");
		if (specialsAddress < 0 || specialsAddress > viewPort.Model.Count)
		{
			return false;
		}
		if (!(viewPort.Model.GetNextRun(specialsAddress) is ITableRun specials))
		{
			return false;
		}
		if (specials.ElementCount < 397)
		{
			return false;
		}
		IDataModel model = viewPort.Model;
		var (getTutorMove, canPokemonLearnTutorMove, _, _) = GetOffsets(model.GetGameCode());
		if (getTutorMove < 0 || canPokemonLearnTutorMove < 0)
		{
			return false;
		}
		int tutormoves = model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tutors");
		int tutorcompatibility = model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tutorcompatibility");
		if (tutormoves == -134217728 || tutorcompatibility == -134217728)
		{
			return false;
		}
		if (viewPort.Model.GetNextRun(canPokemonLearnTutorMove + 32) is WordRun)
		{
			return false;
		}
		return true;
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		ViewPort viewPort = (ViewPort)viewPortInterface;
		IDataModel model = viewPort.Model;
		NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
		string gameCode = model.GetGameCode();
		(int getTutorMove, int canPokemonLearnTutorMove, int getTutorMove_Length, int canPokemonLearnTutorMove_Length) offsets = GetOffsets(gameCode);
		int getTutorMove = offsets.getTutorMove;
		int canPokemonLearnTutorMove = offsets.canPokemonLearnTutorMove;
		int getTutorMove_Length = offsets.getTutorMove_Length;
		int canPokemonLearnTutorMove_Length = offsets.canPokemonLearnTutorMove_Length;
		int specialsAddress = model.GetAddressFromAnchor(token, -1, "scripts.commands.events.specials");
		int tutorSpecial = model.ReadPointer(specialsAddress + 1588);
		tutorSpecial--;
		model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tutors");
		model.GetAddressFromAnchor(token, -1, "data.pokemon.moves.tutorcompatibility");
		InsertRoutine_GetTutorMove(viewPort, getTutorMove, getTutorMove_Length);
		InsertRoutine_CanPokemonLearnTutorMove(viewPort, canPokemonLearnTutorMove, canPokemonLearnTutorMove_Length);
		UpdateRoutine_TutorSpecial(viewPort, tutorSpecial, gameCode);
		CanRunChanged?.Invoke(this, EventArgs.Empty);
		return Task.FromResult(ErrorInfo.NoError);
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}

	public static (int getTutorMove, int canPokemonLearnTutorMove, int getTutorMove_Length, int canPokemonLearnTutorMove_Length) GetOffsets(string gameCode)
	{
		return gameCode switch
		{
			"BPRE0" => (getTutorMove: 1182632, canPokemonLearnTutorMove: 1182696, getTutorMove_Length: 64, canPokemonLearnTutorMove_Length: 84), 
			"BPRE1" => (getTutorMove: 1182752, canPokemonLearnTutorMove: 1182816, getTutorMove_Length: 64, canPokemonLearnTutorMove_Length: 84), 
			"BPGE0" => (getTutorMove: 1182592, canPokemonLearnTutorMove: 1182656, getTutorMove_Length: 64, canPokemonLearnTutorMove_Length: 84), 
			"BPGE1" => (getTutorMove: 1182712, canPokemonLearnTutorMove: 1182776, getTutorMove_Length: 64, canPokemonLearnTutorMove_Length: 84), 
			"BPEE0" => (getTutorMove: 1778528, canPokemonLearnTutorMove: 1778544, getTutorMove_Length: 16, canPokemonLearnTutorMove_Length: 44), 
			_ => (getTutorMove: -1, canPokemonLearnTutorMove: -1, getTutorMove_Length: 0, canPokemonLearnTutorMove_Length: 0), 
		};
	}

	private IReadOnlyList<byte> Compile(ViewPort viewPort, int start, string[] code)
	{
		return viewPort.Tools.CodeTool.Parser.Compile(viewPort.CurrentChange, viewPort.Model, start, code);
	}

	private void InsertRoutine_GetTutorMove(ViewPort viewPort, int address, int originalLength)
	{
		ModelDelta token = viewPort.CurrentChange;
		IDataModel model = viewPort.Model;
		model.ClearFormat(token, address, originalLength);
		string[] code = "\r\n            GetTutorMove: @ (index) -> moveID\r\n               lsl   r0, r0, #1\r\n               ldr   r1, [pc, <move_tutor_list>]\r\n               ldrh  r0, [r0, r1]\r\n               bx    lr\r\n            move_tutor_list:\r\n               .word <data.pokemon.moves.tutors>\r\n         ".Split(Environment.NewLine);
		IReadOnlyList<byte> bytes = Compile(viewPort, address, code);
		for (int i = bytes.Count; i < originalLength; i++)
		{
			token.ChangeData(model, address + i, 0);
		}
		viewPort.Edit($"@{address + bytes.Count - 4:X6} <{"data.pokemon.moves.tutors"}>");
	}

	private void InsertRoutine_CanPokemonLearnTutorMove(ViewPort viewPort, int address, int originalLength)
	{
		ModelDelta token = viewPort.CurrentChange;
		IDataModel model = viewPort.Model;
		model.ClearFormat(token, address, originalLength);
		string[] code = "\r\n            CanPokemonLearnTutorMove: @ (pokemon, tutor_move) -> bool\r\n               ldr     r2, [pc, <move_tutor_count>]\r\n               add     r2, #7\r\n               lsr     r2, r2, #3\r\n               mul     r0, r2\r\n               lsr     r2, r1, #3\r\n               add     r0, r0, r2\r\n               mov     r2, #7\r\n               and     r1, r2\r\n               ldr     r2, [pc, <move_tutor_compatibility>]\r\n               ldrb    r0, [r2, r0]\r\n               lsr     r0, r1\r\n               mov     r2, #1\r\n               and     r0, r2\r\n               bx      lr\r\n            move_tutor_compatibility:\r\n               .word <data.pokemon.moves.tutorcompatibility>\r\n            move_tutor_count:\r\n               .word 0 @ ::data.pokemon.moves.tutors\r\n         ".Split(Environment.NewLine);
		IReadOnlyList<byte> bytes = Compile(viewPort, address, code);
		for (int i = bytes.Count; i < originalLength; i++)
		{
			token.ChangeData(model, address + i, 0);
		}
		viewPort.Edit($"@{address + bytes.Count - 8:X6} <{"data.pokemon.moves.tutorcompatibility"}> ::{"data.pokemon.moves.tutors"} ");
	}

	private void UpdateRoutine_TutorSpecial(ViewPort viewPort, int tutorSpecial, string gameCode)
	{
		if (!(gameCode == "BPEE0"))
		{
			int instructionIndex = 5;
			int instructionWidth = 2;
			int branchOffset = tutorSpecial + instructionIndex * instructionWidth;
			viewPort.Model.WriteMultiByteValue(branchOffset, 2, viewPort.CurrentChange, 0);
			instructionIndex = 20;
			branchOffset = ((gameCode == "BPRE0") ? 1176624 : 1176584);
			branchOffset += instructionIndex * instructionWidth;
			viewPort.Model.WriteMultiByteValue(branchOffset, 2, viewPort.CurrentChange, 0);
		}
	}
}
