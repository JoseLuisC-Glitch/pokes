using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public abstract class PagedElementViewModel : StreamElementViewModel, IPagedViewModel, IStreamArrayElementViewModel, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private int currentPage;

	private StubCommand addPage;

	private StubCommand deletePage;

	public virtual bool ShowPageControls
	{
		get
		{
			if (Pages <= 1)
			{
				return CanExecuteAddPage();
			}
			return true;
		}
	}

	public int CurrentPage
	{
		get
		{
			return currentPage;
		}
		set
		{
			if (TryUpdate(ref currentPage, value % Pages, "CurrentPage"))
			{
				NotifyPropertyChanged("CanMovePrevious");
				NotifyPropertyChanged("CanMoveNext");
				UpdateOtherPagedViewModels();
				addPage.RaiseCanExecuteChanged();
				PageChanged();
			}
		}
	}

	public int Pages { get; protected set; }

	public bool CanMovePrevious => currentPage > 0;

	public bool CanMoveNext => currentPage < Pages - 1;

	public ICommand AddPage => StubCommand(ref addPage, ExecuteAddPage, CanExecuteAddPage);

	public ICommand DeletePage => StubCommand(ref deletePage, ExecuteDeletePage, CanExecuteDeletePage);

	public void MovePrevious()
	{
		CurrentPage--;
	}

	public void MoveNext()
	{
		CurrentPage++;
	}

	protected abstract bool CanExecuteAddPage();

	protected abstract bool CanExecuteDeletePage();

	protected virtual void ExecuteAddPage()
	{
		int destination = ViewPort.Model.ReadPointer(Start);
		if (!(ViewPort.Model.GetNextRun(destination) is PagedLZRun run))
		{
			return;
		}
		PagedLZRun newRun = run.AppendPage(ViewPort.CurrentChange);
		if (newRun.Start != run.Start)
		{
			ViewPort.RaiseMessage($"Data moved from {run.Start:X6} to {newRun.Start:X6}. Pointers were updated.");
		}
		Pages = newRun.Pages;
		currentPage = newRun.Pages - 1;
		foreach (IArrayElementViewModel child in ViewPort.Tools.TableTool.Children)
		{
			if (child is PagedElementViewModel pvm && pvm.Pages == Pages - 1)
			{
				pvm.ExecuteAddPage();
			}
		}
		deletePage.RaiseCanExecuteChanged();
		NotifyPropertyChanged("CanMovePrevious");
		PageChanged();
	}

	protected virtual void ExecuteDeletePage()
	{
		int destination = ViewPort.Model.ReadPointer(Start);
		if (!(ViewPort.Model.GetNextRun(destination) is PagedLZRun run))
		{
			return;
		}
		PagedLZRun newRun = run.DeletePage(CurrentPage, ViewPort.CurrentChange);
		Pages = newRun.Pages;
		if (CurrentPage >= Pages)
		{
			currentPage = Pages - 1;
		}
		foreach (IArrayElementViewModel child in ViewPort.Tools.TableTool.Children)
		{
			if (child is PagedElementViewModel pvm && pvm.Pages == Pages + 1)
			{
				pvm.ExecuteDeletePage();
			}
		}
		deletePage.RaiseCanExecuteChanged();
		NotifyPropertyChanged("CanMoveNext");
		PageChanged();
	}

	public PagedElementViewModel(ViewPort viewPort, string parentName, string runFormat, int start)
		: base(viewPort, parentName, runFormat, start)
	{
		Pages = 1;
		UsageCount = ((Model.GetNextRun(Model.ReadPointer(Start)) as IPagedRun)?.PointerSources?.Count).GetValueOrDefault();
	}

	public void UpdateOtherPagedViewModels()
	{
		foreach (IArrayElementViewModel child in ViewPort.Tools.TableTool.Children)
		{
			if (child is IPagedViewModel pvm)
			{
				pvm.CurrentPage = ((pvm.Pages > CurrentPage) ? CurrentPage : 0);
			}
		}
	}

	protected override bool TryCopy(StreamElementViewModel other)
	{
		if (!(other is PagedElementViewModel that))
		{
			return false;
		}
		if (!TryCopy(that))
		{
			return false;
		}
		currentPage = that.currentPage;
		Pages = that.Pages;
		NotifyPropertyChanged("Pages");
		Start = that.Start;
		NotifyPropertyChanged("ShowPageControls");
		addPage.RaiseCanExecuteChanged();
		deletePage?.RaiseCanExecuteChanged();
		NotifyPropertyChanged("CurrentPage");
		NotifyPropertyChanged("CanMovePrevious");
		NotifyPropertyChanged("CanMoveNext");
		return true;
	}

	protected abstract bool TryCopy(PagedElementViewModel other);

	protected abstract void PageChanged();
}
