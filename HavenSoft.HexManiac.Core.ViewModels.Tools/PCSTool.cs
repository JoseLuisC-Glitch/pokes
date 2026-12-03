using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class PCSTool : ViewModelCore, IToolViewModel, INotifyPropertyChanged
{
	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly IToolTrayViewModel runner;

	private readonly StubCommand checkIsText = new StubCommand();

	private readonly StubCommand search = new StubCommand();

	private readonly StubCommand insertText = new StubCommand();

	private bool ignoreExternalUpdates;

	private int contentIndex;

	private int contentSelectionLength;

	private string searchText = string.Empty;

	private bool showMessage = true;

	private string message;

	private string content;

	private int address = -134217728;

	private bool enabled;

	/// <summary>
	/// If a selection update is requested due to a change in the Content, ignore it.
	/// Otherwise, the selection update could send us back to the begining of the run.
	/// </summary>
	private bool ignoreSelectionUpdates;

	public string Name => "String";

	public int ContentIndex
	{
		get
		{
			return contentIndex;
		}
		set
		{
			if (TryUpdate(ref contentIndex, value, "ContentIndex"))
			{
				UpdateSelectionFromTool();
			}
		}
	}

	public int ContentSelectionLength
	{
		get
		{
			return contentSelectionLength;
		}
		set
		{
			if (TryUpdate(ref contentSelectionLength, value, "ContentSelectionLength"))
			{
				UpdateSelectionFromTool();
			}
		}
	}

	public string SearchText
	{
		get
		{
			return searchText;
		}
		set
		{
			TryUpdate(ref searchText, value, "SearchText");
		}
	}

	public ICommand CheckIsText => checkIsText;

	public ICommand Search => search;

	public ICommand InsertText => insertText;

	public bool ShowMessage
	{
		get
		{
			return showMessage;
		}
		set
		{
			if (TryUpdate(ref showMessage, value, "ShowMessage"))
			{
				checkIsText.CanExecuteChanged?.Invoke(checkIsText, EventArgs.Empty);
				insertText.CanExecuteChanged?.Invoke(checkIsText, EventArgs.Empty);
				search.CanExecuteChanged?.Invoke(checkIsText, EventArgs.Empty);
			}
		}
	}

	public string Message
	{
		get
		{
			return message;
		}
		set
		{
			TryUpdate(ref message, value, "Message");
		}
	}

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
			IFormattedRun run = model.GetNextRun(address);
			if (run.Start <= address)
			{
				if (run is IStreamRun streamRun)
				{
					UpdateRun(streamRun);
				}
				if (run is ArrayRun arrayRun)
				{
					UpdateRun(arrayRun);
				}
			}
		}
	}

	public int Address
	{
		get
		{
			return address;
		}
		set
		{
			if (!ignoreExternalUpdates && TryUpdate(ref address, value, "Address"))
			{
				RefreshContentAtAddress();
			}
		}
	}

	public bool Enabled
	{
		get
		{
			return enabled;
		}
		private set
		{
			if (TryUpdate(ref enabled, value, "Enabled") && !enabled)
			{
				TryUpdate(ref content, string.Empty, "Content");
			}
		}
	}

	public ObservableCollection<ContextItem> GotoOptions { get; } = new ObservableCollection<ContextItem>();

	public double VerticalOffset { get; set; }

	public event EventHandler<string> OnError;

	public event EventHandler<IFormattedRun> ModelDataChanged;

	public event EventHandler<(int originalLocation, int newLocation)> ModelDataMoved;

	public PCSTool(ViewPort viewPort, ChangeHistory<ModelDelta> history, IToolTrayViewModel runner)
	{
		PCSTool pCSTool = this;
		this.viewPort = viewPort;
		model = viewPort.Model;
		this.history = history;
		this.runner = runner;
		checkIsText.CanExecute = (object arg) => pCSTool.ShowMessage;
		checkIsText.Execute = (object arg) =>
		{
			List<int> startLocations = pCSTool.model.FindPossibleTextStartingPlaces(pCSTool.Address, 1);
			if (pCSTool.model.ConsiderResultsAsTextRuns(() => history.CurrentChange, startLocations) == 0)
			{
				pCSTool.OnError?.Invoke(pCSTool, $"Could not discover text at {pCSTool.address:X6}.");
			}
			else
			{
				runner.Schedule(pCSTool.DataForCurrentRunChanged);
				pCSTool.Enabled = true;
				pCSTool.ShowMessage = false;
				pCSTool.ModelDataChanged(pCSTool, pCSTool.model.GetNextRun(pCSTool.address));
			}
		};
		insertText.CanExecute = (object arg) => pCSTool.ShowMessage;
		insertText.Execute = (object arg) =>
		{
			if (pCSTool.address < 0 || pCSTool.model.Count <= pCSTool.address || pCSTool.model[pCSTool.address] != byte.MaxValue || pCSTool.model.GetNextRun(pCSTool.address).Start <= pCSTool.address)
			{
				pCSTool.address = viewPort.ConvertViewPointToAddress(viewPort.SelectionStart);
			}
			if (pCSTool.address < 0 || pCSTool.model.Count <= pCSTool.address || pCSTool.model[pCSTool.address] != byte.MaxValue || pCSTool.model.GetNextRun(pCSTool.address).Start <= pCSTool.address)
			{
				pCSTool.OnError?.Invoke(pCSTool, $"Could not insert text at {pCSTool.address:X6}.{Environment.NewLine}The bytes must be unused (FF).");
			}
			else
			{
				string gameCode = pCSTool.model.GetGameCode();
				PCSRun pCSRun = new PCSRun(pCSTool.model, pCSTool.address, 1);
				history.CurrentChange.AddRun(pCSRun);
				pCSTool.model.ObserveAnchorWritten(history.CurrentChange, $"scripts.text.{gameCode}{pCSTool.address:X6}", pCSRun);
				pCSTool.ModelDataChanged?.Invoke(pCSTool, pCSRun);
				runner.Schedule(pCSTool.DataForCurrentRunChanged);
				pCSTool.Enabled = true;
				pCSTool.ShowMessage = false;
			}
		};
		search.CanExecute = (object arg) => !pCSTool.ShowMessage;
		search.Execute = (object arg) =>
		{
			string text = pCSTool.searchText.ToLower();
			if (text.Length != 0)
			{
				string text2 = pCSTool.Content.ToLower();
				int num = Math.Min(pCSTool.Content.Length - text.Length, pCSTool.contentIndex);
				int num2 = text2.Substring(num + 1).IndexOf(text);
				num2 = ((num2 >= 0) ? (num2 + (num + 1)) : text2.IndexOf(text));
				if (num2 >= 0)
				{
					pCSTool.ContentIndex = num2;
					pCSTool.ContentSelectionLength = text.Length;
				}
			}
		};
	}

	public IReadOnlyList<AutocompleteItem> GetAutocomplete(string line, int lineIndex, int characterIndex)
	{
		if (!(model.GetNextRun(address) is IStreamRun streamRun))
		{
			return new AutocompleteItem[0];
		}
		return streamRun.GetAutoCompleteOptions(line, lineIndex, characterIndex);
	}

	public void RefreshContentAtAddress()
	{
		IFormattedRun run = model.GetNextRun(address);
		if ((run is IStreamRun || AddressIsTextInTableRun(run, address)) && run.Start <= address)
		{
			runner.Schedule(DataForCurrentRunChanged);
			Enabled = true;
			ShowMessage = false;
			GotoOptions.Clear();
			{
				foreach (ContextItem option in new ContextItemFactory(viewPort).GetAnchorSourceItems(address))
				{
					GotoOptions.Add(option);
				}
				return;
			}
		}
		Enabled = false;
		ShowMessage = true;
		Message = $"{address:X6} does not appear to be text.";
		GotoOptions.Clear();
	}

	public void DataForCurrentRunChanged()
	{
		IFormattedRun run = model.GetNextRun(address);
		if (run.Start <= address && run is ArrayRun array)
		{
			ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(address);
			ArrayRunElementSegment segment = array.ElementContent[offsets.SegmentIndex];
			if (segment.Type != ElementContentType.PCS)
			{
				return;
			}
			string[] lines = new string[array.ElementCount];
			int textStart = offsets.SegmentStart - offsets.ElementIndex * array.ElementLength;
			for (int i = 0; i < lines.Length; i++)
			{
				string newContent = model.TextConverter.Convert(model, textStart + i * array.ElementLength, segment.Length)?.Trim() ?? string.Empty;
				newContent = RemoveQuotes(newContent);
				lines[i] = newContent;
			}
			if (lines.Length == 0)
			{
				return;
			}
			StringBuilder builder = new StringBuilder();
			for (int j = 0; j < lines.Length; j++)
			{
				builder.Append(lines[j]);
				if (j != lines.Length - 1)
				{
					builder.Append(Environment.NewLine);
				}
			}
			ignoreSelectionUpdates = true;
			using (new StubDisposable
			{
				Dispose = () =>
				{
					ignoreSelectionUpdates = false;
				}
			})
			{
				TryUpdate(ref content, builder.ToString(), "Content");
				return;
			}
		}
		if (run.Start <= address && run is IStreamRun stream)
		{
			using (ModelCacheScope.CreateScope(model))
			{
				string newContent2 = stream.SerializeRun();
				ignoreSelectionUpdates = true;
				using (new StubDisposable
				{
					Dispose = () =>
					{
						ignoreSelectionUpdates = false;
					}
				})
				{
					TryUpdate(ref content, newContent2, "Content");
					return;
				}
			}
		}
		Enabled = false;
	}

	private bool AddressIsTextInTableRun(IFormattedRun run, int address)
	{
		if (run is ITableRun tableRun)
		{
			ArrayOffset offsets = tableRun.ConvertByteOffsetToArrayOffset(address);
			return tableRun.ElementContent[offsets.SegmentIndex].Type == ElementContentType.PCS;
		}
		return false;
	}

	private string RemoveQuotes(string newContent)
	{
		if (newContent.Length == 0)
		{
			return newContent;
		}
		newContent = newContent.Substring(1);
		if (newContent.EndsWith("\""))
		{
			newContent = newContent.Substring(0, newContent.Length - 1);
		}
		return newContent;
	}

	private void UpdateSelectionFromTool()
	{
		if (ignoreSelectionUpdates)
		{
			return;
		}
		IFormattedRun run = model.GetNextRun(Address);
		if (!(run is ArrayRun) && !(run is PCSRun) && !(run is EggMoveRun) && !(run is PLMRun))
		{
			return;
		}
		if (run is ArrayRun arrayRun)
		{
			ArrayOffset offset = arrayRun.ConvertByteOffsetToArrayOffset(Address);
			if (arrayRun.ElementContent[offset.SegmentIndex].Type != ElementContentType.PCS)
			{
				return;
			}
		}
		string content = Content;
		if (content.Length < contentIndex + contentSelectionLength)
		{
			return;
		}
		int selectionStart = contentIndex;
		int selectionLength = contentSelectionLength;
		if (run is PCSRun)
		{
			selectionLength = Math.Max(model.TextConverter.Convert(content.Substring(selectionStart, selectionLength), out var containsBadCharacters).Count - 2, 0);
			selectionStart = model.TextConverter.Convert(content.Substring(0, selectionStart), out containsBadCharacters).Count - 1 + run.Start;
		}
		else if (run is ArrayRun array)
		{
			ArrayOffset offset2 = array.ConvertByteOffsetToArrayOffset(Address);
			int num = offset2.SegmentStart - offset2.ElementIndex * array.ElementLength;
			string[] leadingLines = content.Substring(0, contentIndex).Split(Environment.NewLine);
			selectionStart = num + (leadingLines.Length - 1) * array.ElementLength + leadingLines[^1].Length;
			selectionLength = Math.Max(0, selectionLength - 1);
			string[] afterLines = content.Substring(0, contentIndex + selectionLength).Split(Environment.NewLine);
			selectionLength = num + (afterLines.Length - 1) * array.ElementLength + afterLines[^1].Length - selectionStart;
		}
		else if (run is EggMoveRun || run is PLMRun)
		{
			int beforeLineCount = (content.Substring(0, selectionStart).Split(Environment.NewLine).Length - 1).LimitToRange(0, int.MaxValue);
			int withSelectionLineCount = (content.Substring(0, selectionStart + selectionLength).Split(Environment.NewLine).Length - 1).LimitToRange(0, int.MaxValue);
			selectionStart = run.Start + beforeLineCount * 2;
			selectionLength = run.Start + withSelectionLineCount * 2 - selectionStart;
		}
		using (history.ContinueCurrentTransaction())
		{
			viewPort.SelectionStart = viewPort.ConvertAddressToViewPoint(selectionStart);
			viewPort.SelectionEnd = viewPort.ConvertAddressToViewPoint(selectionStart + selectionLength);
		}
	}

	private void UpdateRun(ArrayRun arrayRun)
	{
		string[] lines = content.Split(Environment.NewLine);
		int arrayByteLength = lines.Length * arrayRun.ElementLength;
		ArrayRun newRun = model.RelocateForExpansion(history.CurrentChange, arrayRun, arrayByteLength);
		using (ModelCacheScope.CreateScope(model))
		{
			TryUpdate(ref address, address + newRun.Start - arrayRun.Start, "Address");
			ArrayOffset offsets = newRun.ConvertByteOffsetToArrayOffset(address);
			if (arrayRun.Start != newRun.Start)
			{
				ModelDataMoved?.Invoke(this, (arrayRun.Start, newRun.Start));
			}
			int segmentLength = newRun.ElementContent[offsets.SegmentIndex].Length;
			for (int i = 0; i < lines.Length; i++)
			{
				List<byte> bytes = model.TextConverter.Convert(lines[i], out var _);
				if (bytes.Count > segmentLength)
				{
					bytes[segmentLength - 1] = byte.MaxValue;
				}
				for (int j = 0; j < segmentLength; j++)
				{
					if (j < bytes.Count)
					{
						history.CurrentChange.ChangeData(model, offsets.SegmentStart + i * newRun.ElementLength + j, bytes[j]);
					}
					else
					{
						history.CurrentChange.ChangeData(model, offsets.SegmentStart + i * newRun.ElementLength + j, 0);
					}
				}
			}
			if (newRun.ElementCount != lines.Length)
			{
				newRun = newRun.Append(history.CurrentChange, lines.Length - newRun.ElementCount);
				model.ObserveRunWritten(history.CurrentChange, newRun);
				history.CurrentChange.AddRun(newRun);
			}
			ModelDataChanged?.Invoke(this, newRun);
		}
	}

	private void UpdateRun(IStreamRun run)
	{
		ignoreExternalUpdates = true;
		using (ModelCacheScope.CreateScope(model))
		{
			IStreamRun newRun = run.DeserializeRun(content, history.CurrentChange, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
			if (newRun.Length != run.Length)
			{
				model.ObserveRunWritten(history.CurrentChange, newRun);
				newRun = (IStreamRun)model.GetNextRun(newRun.Start);
				history.CurrentChange.AddRun(newRun);
				if (newRun is EggMoveRun eggRun)
				{
					eggRun.UpdateLimiter(history.CurrentChange);
				}
			}
			if (run.Start != newRun.Start)
			{
				ModelDataMoved?.Invoke(this, (run.Start, newRun.Start));
			}
			ModelDataChanged?.Invoke(this, newRun);
			TryUpdate(ref address, newRun.Start, "Address");
			ignoreExternalUpdates = false;
		}
	}
}
