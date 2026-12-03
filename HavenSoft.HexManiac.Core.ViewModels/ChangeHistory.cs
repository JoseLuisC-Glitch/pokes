using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Represents a history of changes that can undo / redo.
/// The change can be reperesented by any class with an empty constructor.
/// New change objects will be created automatically as needed.
/// The user is responsible for using the change object to revert a change via the constructor delegate call.
/// The user is responsible for converting from a backward change object to a forward change (redo) object.
/// The user is responsible for assigning boundaries between changes by calling ChangeCompleted.
/// </summary>
/// <remarks>
/// Aside from undo/redo, the ChangeHistory can also track whether the file has been changed since the last save.
/// However, since ChangeHistory is not responsible for saving, you have to tell it whenever the data is saved.
/// This is accomplished via the TagAsSaved() method.
/// </remarks>
public class ChangeHistory<T> : ViewModelCore where T : class, IChangeToken, new()
{
	private readonly Func<T, T> revert;

	private readonly StubCommand undo;

	private readonly StubCommand redo;

	private readonly int maxSize;

	private Stack<T> undoStack = new Stack<T>();

	private Stack<T> redoStack = new Stack<T>();

	private bool revertInProgress;

	private bool customChangeInProgress;

	private T currentChange;

	private int undoStackSizeAtSaveTag;

	private bool continueCurrentTransaction;

	private bool hasDataChangeCache;

	public ICommand Undo => undo;

	public ICommand Redo => redo;

	public T CurrentChange
	{
		get
		{
			VerifyRevertNotInProgress("CurrentChange");
			ClearRedoStack();
			if (customChangeInProgress)
			{
				ChangeCompleted();
			}
			if (currentChange == null)
			{
				PrepareNewToken(new T());
			}
			return currentChange;
		}
	}

	public bool IsSaved
	{
		get
		{
			if (undoStackSizeAtSaveTag == undoStack.Count)
			{
				if (currentChange != null)
				{
					return !currentChange.HasAnyChange;
				}
				return true;
			}
			return false;
		}
	}

	public bool HasDataChange
	{
		get
		{
			if (IsSaved)
			{
				return false;
			}
			int addedElements = undoStack.Count - undoStackSizeAtSaveTag;
			T[] undoItems = undoStack.Reverse().ToArray();
			T[] redoItems = redoStack.ToArray();
			if (undoStackSizeAtSaveTag == -1)
			{
				return true;
			}
			for (int i = 0; i < addedElements; i++)
			{
				if (undoItems[undoStackSizeAtSaveTag + i].HasDataChange)
				{
					return true;
				}
			}
			for (int j = 0; j < -addedElements; j++)
			{
				if (redoItems[redoItems.Length - 1 - j].HasDataChange)
				{
					return true;
				}
			}
			return currentChange?.HasDataChange ?? false;
		}
	}

	private void ClearRedoStack()
	{
		if (redoStack.Count > 0)
		{
			redoStack.Clear();
			if (undoStack.Count < undoStackSizeAtSaveTag)
			{
				undoStackSizeAtSaveTag = -1;
			}
			redo.RaiseCanExecuteChanged();
		}
	}

	private void PrepareNewToken(T token)
	{
		_ = IsSaved;
		currentChange = token;
		currentChange.OnNewChange += OnCurrentTokenDataChanged;
		ClearRedoStack();
	}

	public ChangeHistory(Func<T, T> revertChange, int maxStackSize = 100)
	{
		maxSize = maxStackSize;
		revert = revertChange;
		undo = new StubCommand
		{
			Execute = (object arg) =>
			{
				UndoExecuted();
			},
			CanExecute = (object arg) => undoStack.Count > 0 || (currentChange != null && currentChange.HasAnyChange)
		};
		redo = new StubCommand
		{
			Execute = (object arg) =>
			{
				RedoExecuted();
			},
			CanExecute = (object arg) => redoStack.Count > 0
		};
	}

	public void ChangeCompleted()
	{
		if (!continueCurrentTransaction)
		{
			customChangeInProgress = false;
		}
		if (currentChange == null)
		{
			return;
		}
		if (!currentChange.HasAnyChange)
		{
			currentChange = null;
			return;
		}
		VerifyRevertNotInProgress("ChangeCompleted");
		if (!continueCurrentTransaction)
		{
			undoStack.Push(currentChange);
			if (undoStack.Count > maxSize)
			{
				undoStack = new Stack<T>(undoStack.Take(maxSize).Reverse());
				undoStackSizeAtSaveTag = -1;
			}
			currentChange.OnNewChange -= OnCurrentTokenDataChanged;
			currentChange = null;
		}
	}

	/// <summary>
	/// Inserts a custom change token into the undo stack.
	/// Any in-progress changes are considered complete.
	/// Calling for CurrentChange or ChangeComplete will complete this custom token.
	/// Returns the new in-progress change token, which you can use for your custom change.
	/// </summary>
	public T InsertCustomChange(T change)
	{
		if (continueCurrentTransaction)
		{
			throw new InvalidOperationException("Inserting a change during a CurrentTransactionScope will cause changes to be lost.");
		}
		ChangeCompleted();
		PrepareNewToken(change);
		OnCurrentTokenDataChanged(null, null);
		customChangeInProgress = true;
		return change;
	}

	public void TagAsSaved()
	{
		ChangeCompleted();
		hasDataChangeCache = false;
		if (TryUpdate(ref undoStackSizeAtSaveTag, undoStack.Count, "IsSaved"))
		{
			NotifyPropertyChanged("HasDataChange");
		}
	}

	/// <summary>
	/// Declares that the data is different from what was last saved, although there is nothing on the undo stack that says so
	/// (for example a tab that was created from a rebuilt file, like "Apply CUBE" does).
	/// The history stays 'unsaved' (IsSaved and HasDataChange report it) until TagAsSaved() is called, no matter how much is undone or redone.
	/// Undo can not go back past this point, because there is nothing to undo.
	/// </summary>
	public void TagAsUnsaved()
	{
		ChangeCompleted();
		if (undoStackSizeAtSaveTag != -1)
		{
			bool isSaved = IsSaved;
			undoStackSizeAtSaveTag = -1;
			hasDataChangeCache = true;
			if (isSaved)
			{
				NotifyPropertyChanged("IsSaved");
			}
			NotifyPropertyChanged("HasDataChange");
		}
	}

	public IDisposable ContinueCurrentTransaction()
	{
		if (customChangeInProgress)
		{
			ChangeCompleted();
		}
		bool previousValue = continueCurrentTransaction;
		continueCurrentTransaction = true;
		return new StubDisposable
		{
			Dispose = () =>
			{
				continueCurrentTransaction = previousValue;
			}
		};
	}

	private void OnCurrentTokenDataChanged(object sender, EventArgs e)
	{
		if (undoStack.Count == 0)
		{
			undo.RaiseCanExecuteChanged();
		}
		bool hasDataChange = HasDataChange;
		if (hasDataChange != hasDataChangeCache)
		{
			hasDataChangeCache = hasDataChange;
			NotifyPropertiesChanged("HasDataChange", "IsSaved");
		}
		else if (!hasDataChange && currentChange.HasAnyChange)
		{
			NotifyPropertyChanged("IsSaved");
		}
	}

	private void UndoExecuted()
	{
		ChangeCompleted();
		if (undoStack.Count == 0)
		{
			return;
		}
		bool previouslyWasSaved = IsSaved;
		bool previouslyHadDataChanged = HasDataChange;
		using (CreateRevertScope())
		{
			T originalChange = undoStack.Pop();
			if (undoStack.Count == 0)
			{
				undo.RaiseCanExecuteChanged();
			}
			T reverseChange = revert(originalChange);
			redoStack.Push(reverseChange);
			if (redoStack.Count == 1)
			{
				redo.RaiseCanExecuteChanged();
			}
		}
		if (previouslyWasSaved != IsSaved)
		{
			NotifyPropertyChanged("IsSaved");
		}
		hasDataChangeCache = HasDataChange;
		if (previouslyHadDataChanged != hasDataChangeCache)
		{
			NotifyPropertyChanged("HasDataChange");
		}
	}

	private void RedoExecuted()
	{
		if (redoStack.Count == 0)
		{
			return;
		}
		bool previouslyWasSaved = IsSaved;
		bool previouslyHadDataChanged = HasDataChange;
		VerifyRevertNotInProgress("RedoExecuted");
		using (CreateRevertScope())
		{
			T reverseChange = redoStack.Pop();
			if (redoStack.Count == 0)
			{
				redo.RaiseCanExecuteChanged();
			}
			T originalChange = revert(reverseChange);
			undoStack.Push(originalChange);
			if (undoStack.Count == 1)
			{
				undo.RaiseCanExecuteChanged();
			}
		}
		if (previouslyWasSaved != IsSaved)
		{
			NotifyPropertyChanged("IsSaved");
		}
		hasDataChangeCache = HasDataChange;
		if (previouslyHadDataChanged != hasDataChangeCache)
		{
			NotifyPropertyChanged("HasDataChange");
		}
	}

	private void VerifyRevertNotInProgress([CallerMemberName] string caller = null)
	{
		if (!revertInProgress)
		{
			return;
		}
		throw new InvalidOperationException("Cannot execute member " + caller + " while a revert is in progress.");
	}

	private IDisposable CreateRevertScope()
	{
		revertInProgress = true;
		return new StubDisposable
		{
			Dispose = () =>
			{
				revertInProgress = false;
			}
		};
	}

	public void ClearHistory(bool needsSave)
	{
		VerifyRevertNotInProgress("ClearHistory");
		if (!IsSaved | needsSave)
		{
			undoStackSizeAtSaveTag = -1;
		}
		undoStack.Clear();
		redoStack.Clear();
		currentChange = null;
		NotifyPropertyChanged("HasDataChange");
		NotifyPropertyChanged("IsSaved");
		undo.RaiseCanExecuteChanged();
		redo.RaiseCanExecuteChanged();
	}
}
