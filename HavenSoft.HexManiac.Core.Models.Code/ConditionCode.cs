namespace HavenSoft.HexManiac.Core.Models.Code;

public class ConditionCode
{
	public byte Code { get; }

	public string Mnemonic { get; }

	private ConditionCode(string mnemonic, string bits)
	{
		Mnemonic = mnemonic;
		if (bits[0] == '1')
		{
			Code += 8;
		}
		if (bits[1] == '1')
		{
			Code += 4;
		}
		if (bits[2] == '1')
		{
			Code += 2;
		}
		if (bits[3] == '1')
		{
			Code++;
		}
	}

	public static bool TryLoadConditionCode(string line, out ConditionCode ccode)
	{
		ccode = null;
		line = line.Split('@')[0].Trim();
		string[] parts = line.Split('=');
		if (parts.Length != 2)
		{
			return false;
		}
		parts[0] = parts[0].Trim();
		if (parts[0].Length != 2)
		{
			return false;
		}
		parts[1] = parts[1].Trim();
		if (parts[1].Length != 4)
		{
			return false;
		}
		ccode = new ConditionCode(parts[0], parts[1]);
		return true;
	}
}
