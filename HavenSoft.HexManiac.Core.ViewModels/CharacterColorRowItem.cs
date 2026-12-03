using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One row of the skin tone list, the clothes colour list or the secondary colour list: its number, its name and its three colours.</summary>
public class CharacterColorRowItem : ViewModelCore
{
	private readonly CharacterColorList list;

	private string name = string.Empty;

	private short main;

	private short shadow;

	private short highlight;

	private bool selected;

	/// <summary>The row number in the table (row 0 is the original look).</summary>
	public int Index { get; }

	public string Name
	{
		get
		{
			return name;
		}
		private set
		{
			Set(ref name, value, "Name");
		}
	}

	/// <summary>The three colours the way a picture draws them (see <see cref="M:HavenSoft.HexManiac.Core.Models.GbaColor.ToDisplay(System.UInt16)" />).</summary>
	public short Main
	{
		get
		{
			return main;
		}
		private set
		{
			Set(ref main, value, "Main");
		}
	}

	public short Shadow
	{
		get
		{
			return shadow;
		}
		private set
		{
			Set(ref shadow, value, "Shadow");
		}
	}

	public short Highlight
	{
		get
		{
			return highlight;
		}
		private set
		{
			Set(ref highlight, value, "Highlight");
		}
	}

	public bool IsOriginal => Index == 0;

	public bool IsEditable => Index != 0;

	/// <summary>What is written in the row when its name can't be edited.</summary>
	public string Caption
	{
		get
		{
			if (!IsOriginal)
			{
				return Name;
			}
			return Name + " (the sprite's own colours)";
		}
	}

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

	public CharacterColorRowItem(CharacterColorList list, CharacterColorRow row)
	{
		CharacterColorRowItem characterColorRowItem = this;
		this.list = list;
		Index = row.Index;
		Select = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				list.SelectedIndex = characterColorRowItem.Index;
			}
		};
		Update(row);
	}

	public void Update(CharacterColorRow row)
	{
		Name = row.Name;
		Main = GbaColor.ToDisplay(row.Colors[0]);
		Shadow = GbaColor.ToDisplay(row.Colors[1]);
		Highlight = GbaColor.ToDisplay(row.Colors[2]);
		NotifyPropertyChanged("Caption");
	}

	/// <summary>Gives the row a new name. Returns false (after telling the person why) if the name can't be used: the view then shows the old name again.</summary>
	public bool Rename(string text)
	{
		return list.Rename(this, text);
	}
}
