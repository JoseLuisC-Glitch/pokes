namespace HavenSoft.HexManiac.Core.ViewModels;

public record TabChangeRequestedEventArgs(ITabContent NewTab)
{
	public bool RequestAccepted { get; set; }
}
