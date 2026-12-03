namespace HavenSoft.HexManiac.Core;

public class BpsApplyResult
{
	public BpsError Error { get; }

	public string Message { get; }

	public byte[] Target { get; }

	public bool Success => Error == BpsError.None;

	private BpsApplyResult(BpsError error, string message, byte[] target)
	{
		Error = error;
		Message = message;
		Target = target;
	}

	public static BpsApplyResult Ok(byte[] target)
	{
		return new BpsApplyResult(BpsError.None, null, target);
	}

	public static BpsApplyResult Fail(BpsError error, string message)
	{
		return new BpsApplyResult(error, message, null);
	}
}
