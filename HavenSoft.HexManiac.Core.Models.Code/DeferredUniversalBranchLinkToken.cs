using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class DeferredUniversalBranchLinkToken
{
	public IList<int> InstructionAddresses { get; }

	public int BranchTarget { get; }

	public DeferredUniversalBranchLinkToken(int target)
	{
		BranchTarget = target;
		InstructionAddresses = new List<int>();
	}

	public void Write(int dataStart, IList<byte> data)
	{
		for (int i = 0; i < InstructionAddresses.Count; i++)
		{
			int offset = dataStart - InstructionAddresses[i];
			int instruction1 = 0xF800 | ((offset - 4) / 2);
			int instruction2 = 61440;
			data[data.Count - offset] = (byte)instruction2;
			data[data.Count - offset + 1] = (byte)(instruction2 >> 8);
			data[data.Count - offset + 2] = (byte)instruction1;
			data[data.Count - offset + 3] = (byte)(instruction1 >> 8);
		}
		byte[] array = "03 B4 01 48 01 90 01 BD".ToByteArray();
		foreach (byte b in array)
		{
			data.Add(b);
		}
		data.Add((byte)(BranchTarget + 1));
		data.Add((byte)(BranchTarget >> 8));
		data.Add((byte)(BranchTarget >> 16));
		data.Add((byte)(BranchTarget >> 24));
	}

	public static bool CanBranch(int source, int destination)
	{
		destination -= 4;
		int sign = (destination - source) / 2 >> 21;
		if (sign != -1)
		{
			return sign == 0;
		}
		return true;
	}
}
