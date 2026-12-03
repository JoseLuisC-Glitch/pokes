using System.Collections.Generic;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TextStreamElementViewModel : StreamElementViewModel
{
	private string content;

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			if (!TryUpdate(ref content, value, "Content"))
			{
				return;
			}
			using (ModelCacheScope.CreateScope(Model))
			{
				int destination = Model.ReadPointer(Start);
				IFormattedRun rawRun = Model.GetNextRun(destination);
				if (rawRun is IStreamRun streamRun)
				{
					IStreamRun newRun = streamRun.DeserializeRun(content, ViewPort.CurrentChange, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns);
					HandleNewDataStream(streamRun, newRun, changedOffsets, changedRuns);
				}
				else if (rawRun is ITableRun tRun)
				{
					TableStreamRun proxy = new TableStreamRun(Model, tRun.Start, tRun.PointerSources, tRun.FormatString, tRun.ElementContent, new FixedLengthStreamStrategy(tRun.ElementCount));
					TableStreamRun newRun2 = proxy.DeserializeRun(Content, ViewPort.CurrentChange, out IReadOnlyList<int> changedOffsets2, out List<int> changedRuns2);
					HandleNewDataStream(proxy, newRun2, changedOffsets2, changedRuns2);
				}
			}
		}
	}

	public TextEditorViewModel ElementContent { get; } = new TextEditorViewModel();

	public IReadOnlyList<IPixelViewModel> Visualizations
	{
		get
		{
			int destination = Model.ReadPointer(Start);
			if (Model.GetNextRun(destination) is IStreamRun run)
			{
				return run.Visualizations;
			}
			return new List<IPixelViewModel>();
		}
	}

	protected void HandleNewDataStream(IStreamRun oldRun, IStreamRun newRun, IReadOnlyList<int> changedOffsets, IReadOnlyList<int> changedRuns)
	{
		Model.ObserveRunWritten(ViewPort.CurrentChange, newRun);
		if (oldRun.Start != newRun.Start)
		{
			RaiseDataMoved(oldRun.Start, newRun.Start);
		}
		if (Model.GetNextRun(newRun.Start) is ITableRun table)
		{
			foreach (int change in changedOffsets)
			{
				ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(change);
				ErrorInfo info = table.NotifyChildren(Model, ViewPort.CurrentChange, offsets.ElementIndex, offsets.SegmentIndex);
				ViewPort.HandleErrorInfo(info);
			}
		}
		using (PreventSelfCopy())
		{
			RaiseDataChanged();
		}
		if (changedRuns != null && changedRuns.Count > 0)
		{
			RaiseDataMoved(-1, changedRuns[0]);
		}
		NotifyPropertyChanged("Visualizations");
	}

	/// <summary>
	/// For editors that change the data without going through Content: read the text again, so Content (and the filter, which searches it) stay up to date.
	/// </summary>
	protected void RefreshContentFromData()
	{
		string text = string.Empty;
		int destination = Model.ReadPointer(Start);
		IFormattedRun run = Model.GetNextRun(destination);
		if (run is IStreamRun streamRun)
		{
			text = streamRun.SerializeRun() ?? string.Empty;
		}
		else if (run is ITableRun tRun)
		{
			text = new TableStreamRun(Model, tRun.Start, tRun.PointerSources, tRun.FormatString, tRun.ElementContent, new FixedLengthStreamStrategy(tRun.ElementCount)).SerializeRun() ?? string.Empty;
		}
		if (TryUpdate(ref content, text, "Content"))
		{
			ElementContent.Content = content;
		}
	}

	public TextStreamElementViewModel(ViewPort viewPort, string parentName, int start, string format)
		: base(viewPort, parentName, format ?? PCSRun.SharedFormatString, start)
	{
		int destination = viewPort.Model.ReadPointer(Start);
		if (viewPort.Model.GetNextRun(destination) is IStreamRun run)
		{
			content = run.SerializeRun() ?? string.Empty;
			ElementContent.PreFormatter = run.PreFormatter;
		}
		else if (viewPort.Model.GetNextRun(destination) is ITableRun tRun)
		{
			TableStreamRun proxy = new TableStreamRun(Model, tRun.Start, tRun.PointerSources, tRun.FormatString, tRun.ElementContent, new FixedLengthStreamStrategy(tRun.ElementCount));
			content = proxy.SerializeRun() ?? string.Empty;
		}
		else
		{
			content = string.Empty;
		}
		ElementContent.Content = content;
		ElementContent.Bind("Content", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
		{
			Content = ElementContent.Content;
		});
	}

	protected override bool TryCopy(StreamElementViewModel other)
	{
		if (GetType() != other.GetType())
		{
			return false;
		}
		if (!(other is TextStreamElementViewModel stream))
		{
			return false;
		}
		Start = other.Start;
		TryUpdate(ref content, stream.content, "Content");
		ElementContent.Content = Content;
		NotifyPropertyChanged("Visualizations");
		return true;
	}
}
