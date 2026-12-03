using System;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One tile of the "everything at a glance" grids: the boy and the girl wearing one skin tone, clothes colour or secondary colour.</summary>
public class CharacterGridItem : ViewModelCore
{
	private string name = string.Empty;

	private bool selected;

	public int Index { get; }

	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			Set(ref name, value, "Name");
		}
	}

	public PixelPreview Boy { get; } = new PixelPreview();

	public PixelPreview Girl { get; } = new PixelPreview();

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			Set(ref selected, value, "Selected");
		}
	}

	public ICommand Select { get; }

	public CharacterGridItem(int index, Action<int> select)
	{
		Index = index;
		Select = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				select(index);
			}
		};
	}
}
