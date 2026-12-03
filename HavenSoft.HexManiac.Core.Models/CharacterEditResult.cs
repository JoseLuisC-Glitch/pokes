namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The outcome of changing a table: what to tell the person, and for adding, which row it became.</summary>
public class CharacterEditResult
{
	public bool Success { get; }

	public string Message { get; }

	public int Index { get; }

	public CharacterEditResult(bool success, string message, int index = -1)
	{
		bool flag = success;
		Success = flag;
		Message = message;
		Index = index;
	}

	public static CharacterEditResult Ok(int index = -1, string message = null)
	{
		return new CharacterEditResult(success: true, message ?? string.Empty, index);
	}

	public static CharacterEditResult Fail(string message)
	{
		return new CharacterEditResult(success: false, message);
	}
}
