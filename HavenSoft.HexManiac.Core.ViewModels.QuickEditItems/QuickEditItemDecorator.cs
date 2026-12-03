using System;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class QuickEditItemDecorator : IQuickEditItem
{
	protected IQuickEditItem InnerQuickEditItem { get; set; }

	public virtual string Name
	{
		get
		{
			if (InnerQuickEditItem != null)
			{
				return InnerQuickEditItem.Name;
			}
			return null;
		}
	}

	public virtual string Description
	{
		get
		{
			if (InnerQuickEditItem != null)
			{
				return InnerQuickEditItem.Description;
			}
			return null;
		}
	}

	public virtual string WikiLink
	{
		get
		{
			if (InnerQuickEditItem != null)
			{
				return InnerQuickEditItem.WikiLink;
			}
			return null;
		}
	}

	public virtual event EventHandler CanRunChanged
	{
		add
		{
			if (InnerQuickEditItem != null)
			{
				InnerQuickEditItem.CanRunChanged += value;
			}
		}
		remove
		{
			if (InnerQuickEditItem != null)
			{
				InnerQuickEditItem.CanRunChanged -= value;
			}
		}
	}

	public virtual bool CanRun(IViewPort viewPort)
	{
		if (InnerQuickEditItem != null)
		{
			return InnerQuickEditItem.CanRun(viewPort);
		}
		return false;
	}

	public virtual Task<ErrorInfo> Run(IViewPort viewPort)
	{
		if (InnerQuickEditItem != null)
		{
			return InnerQuickEditItem.Run(viewPort);
		}
		return null;
	}

	public virtual void TabChanged()
	{
		if (InnerQuickEditItem != null)
		{
			InnerQuickEditItem.TabChanged();
		}
	}
}
