namespace HavenSoft.HexManiac.Core.Models.Code;

public struct InstructionPart
{
	public InstructionArgType Type { get; }

	public ushort Code { get; }

	public int Length { get; }

	public string Name { get; }

	public InstructionPart(InstructionArgType type, ushort code, int length, string name = "")
	{
		Type = type;
		Code = code;
		Length = length;
		Name = name;
	}
}
