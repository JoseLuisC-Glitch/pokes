namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>What to do with the program's entry in the Windows registry.</summary>
public enum GpuRegistryAction
{
	/// <summary>The registry already says what it should: don't touch it.</summary>
	LeaveAlone,
	/// <summary>Write <see cref="P:HavenSoft.HexManiac.Core.ViewModels.GpuRegistryPlan.Data" /> as the value.</summary>
	Write,
	/// <summary>Remove the value: nothing is left in it that is worth keeping.</summary>
	Delete
}
