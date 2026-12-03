using System;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class LogTool : ViewModelCore, IToolViewModel, INotifyPropertyChanged
{
	/// <summary>
	/// Only the most recent messages are kept.
	/// An unbounded log grows for the whole session, and rebuilding the full log text on every refresh gets slower and slower.
	/// </summary>
	public const int MaxMessages = 1000;

	private int renderedVersion = -1;

	public string Name => "Logs";

	public LogMessageCollection LogMessages { get; } = new LogMessageCollection(1000);

	public string AllLogText { get; private set; } = string.Empty;

	public void DataForCurrentRunChanged()
	{
		int version = LogMessages.Version;
		if (version != renderedVersion)
		{
			renderedVersion = version;
			AllLogText = string.Join(Environment.NewLine, LogMessages.Snapshot());
			NotifyPropertyChanged("AllLogText");
		}
	}
}
