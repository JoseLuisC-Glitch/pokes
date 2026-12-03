using System;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Each command expects an IFileSystem as its Command Parameter.
/// </summary>
public interface ITabContent : INotifyPropertyChanged
{
	string Name { get; }

	bool IsMetadataOnlyChange { get; }

	ICommand Save { get; }

	ICommand SaveAs { get; }

	ICommand ExportBackup { get; }

	ICommand Undo { get; }

	ICommand Redo { get; }

	ICommand Copy { get; }

	ICommand DeepCopy { get; }

	ICommand Clear { get; }

	ICommand SelectAll { get; }

	ICommand Goto { get; }

	ICommand ResetAlignment { get; }

	ICommand Back { get; }

	ICommand Forward { get; }

	ICommand Close { get; }

	ICommand Diff { get; }

	ICommand DiffLeft { get; }

	ICommand DiffRight { get; }

	bool SpartanMode { get; set; }

	bool CanIpsPatchRight { get; }

	bool CanUpsPatchRight { get; }

	bool CanDuplicate { get; }

	event EventHandler<string> OnError;

	event EventHandler<string> OnMessage;

	event EventHandler ClearMessage;

	event EventHandler Closed;

	event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	event EventHandler<Action> RequestDelayedWork;

	event EventHandler RequestMenuClose;

	event EventHandler<Direction> RequestDiff;

	event EventHandler<CanDiffEventArgs> RequestCanDiff;

	event EventHandler<CanPatchEventArgs> RequestCanCreatePatch;

	event EventHandler<CanPatchEventArgs> RequestCreatePatch;

	event EventHandler RequestRefreshGotoShortcuts;

	void IpsPatchRight();

	void UpsPatchRight();

	void Duplicate();

	void Refresh();

	bool TryImport(LoadedFile file, IFileSystem fileSystem);
}
