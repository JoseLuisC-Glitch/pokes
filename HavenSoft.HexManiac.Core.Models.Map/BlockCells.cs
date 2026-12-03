using System.Runtime.CompilerServices;
using System.Text;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record BlockCells(IDataModel Model, int Start, int Width, int Height)
{
	public BlockmapRun Run => Model.GetNextRun(Start) as BlockmapRun;

	public BlockCell this[int x, int y]
	{
		get
		{
			if (Start < 0)
			{
				return null;
			}
			int data = Model.ReadMultiByteValue(Start + (y * Width + x) * 2, 2);
			return new BlockCell(data & 0x3FF, data >> 10);
		}
	}

	[CompilerGenerated]
	protected virtual bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("Model = ");
		builder.Append(Model);
		builder.Append(", Start = ");
		builder.Append(Start.ToString());
		builder.Append(", Width = ");
		builder.Append(Width.ToString());
		builder.Append(", Height = ");
		builder.Append(Height.ToString());
		builder.Append(", Run = ");
		builder.Append(Run);
		return true;
	}
}
