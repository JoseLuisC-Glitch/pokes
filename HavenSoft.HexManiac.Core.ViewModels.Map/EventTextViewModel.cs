namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class EventTextViewModel : ViewModelCore
{
	private int pointerAddress;

	public int PointerAddress
	{
		get
		{
			return pointerAddress;
		}
		set
		{
			Set(ref pointerAddress, value, (int old) =>
			{
				NotifyPropertyChanged("PointerAddressText");
			}, "PointerAddress");
		}
	}

	public string PointerAddressText => PointerAddress.ToAddress();

	public TextEditorViewModel Text { get; } = new TextEditorViewModel();
}
