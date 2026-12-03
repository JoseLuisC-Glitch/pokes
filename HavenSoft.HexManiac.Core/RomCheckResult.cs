namespace HavenSoft.HexManiac.Core;

public class RomCheckResult
{
	public RomCheckKind Kind { get; }

	public string Message { get; }

	public bool IsVanilla => Kind == RomCheckKind.Vanilla;

	public RomCheckResult(RomCheckKind kind, string message)
	{
		Kind = kind;
		Message = message;
	}
}
