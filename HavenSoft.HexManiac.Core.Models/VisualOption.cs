using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models;

public class VisualOption : ViewModelCore
{
	private int index;

	private string option;

	private string shortDescription;

	private string description;

	public int Index
	{
		get
		{
			return index;
		}
		set
		{
			Set(ref index, value, "Index");
		}
	}

	public string Option
	{
		get
		{
			return option;
		}
		set
		{
			Set(ref option, value, "Option");
		}
	}

	public string ShortDescription
	{
		get
		{
			return shortDescription;
		}
		set
		{
			Set(ref shortDescription, value, "ShortDescription");
		}
	}

	public string Description
	{
		get
		{
			return description;
		}
		set
		{
			Set(ref description, value, "Description");
		}
	}

	public bool HasVisual => Visual != null;

	public IPixelViewModel Visual { get; set; }
}
