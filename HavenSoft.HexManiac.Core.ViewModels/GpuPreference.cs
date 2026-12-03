namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The choices Windows offers for which graphics card a program uses (Settings &gt; System &gt; Display &gt; Graphics).</summary>
public enum GpuPreference
{
	/// <summary>Let Windows decide.</summary>
	WindowsDecides,
	/// <summary>The power saving graphics card (usually the one built into the processor).</summary>
	PowerSaving,
	/// <summary>The high performance graphics card (usually the dedicated one).</summary>
	HighPerformance
}
