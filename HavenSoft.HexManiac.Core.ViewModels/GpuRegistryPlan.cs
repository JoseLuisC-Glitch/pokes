namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The answer of <see cref="M:HavenSoft.HexManiac.Core.ViewModels.GraphicsSettings.PlanGpuPreference(System.Boolean,System.Boolean,System.String)" />.</summary>
public readonly struct GpuRegistryPlan
{
	public GpuRegistryAction Action { get; }

	/// <summary>The text to write for <see cref="F:HavenSoft.HexManiac.Core.ViewModels.GpuRegistryAction.Write" />. Empty for the other actions.</summary>
	public string Data { get; }

	public static GpuRegistryPlan LeaveAlone => new GpuRegistryPlan(GpuRegistryAction.LeaveAlone);

	public static GpuRegistryPlan Delete => new GpuRegistryPlan(GpuRegistryAction.Delete);

	public GpuRegistryPlan(GpuRegistryAction action, string data = "")
	{
		string text = data ?? string.Empty;
		Action = action;
		Data = text;
	}

	public static GpuRegistryPlan Write(string data)
	{
		return new GpuRegistryPlan(GpuRegistryAction.Write, data);
	}
}
