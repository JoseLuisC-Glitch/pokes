using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A long list with a search box: the box shows only the options that contain what was typed (in their name or number). The chosen option always stays in the list, so the drop down never loses its selection while typing.
/// Choosing by the person raises <see cref="E:HavenSoft.HexManiac.Core.ViewModels.IntroOptionList.UserSelected" />; choosing by the program (<see cref="M:HavenSoft.HexManiac.Core.ViewModels.IntroOptionList.Select(System.Int32,System.Func{System.Int32,System.String})" />) doesn't.
/// </summary>
public class IntroOptionList : ViewModelCore
{
	private readonly List<IntroOption> all = new List<IntroOption>();

	private string search = string.Empty;

	private IntroOption selected;

	private int rebuilding;

	public IReadOnlyList<IntroOption> All => all;

	/// <summary>The options that match the search, in order.</summary>
	public ObservableCollection<IntroOption> Shown { get; } = new ObservableCollection<IntroOption>();

	public string Search
	{
		get
		{
			return search;
		}
		set
		{
			if (TryUpdate(ref search, value ?? string.Empty, "Search"))
			{
				Filter();
			}
		}
	}

	/// <summary>The chosen option. The view sets it when a person picks one; it never takes back to nothing (a drop down that is rebuilt reports nothing).</summary>
	public IntroOption Selected
	{
		get
		{
			return selected;
		}
		set
		{
			if (value != null && value != selected)
			{
				if (rebuilding > 0)
				{
					NotifyPropertyChanged("Selected");
					return;
				}
				selected = value;
				NotifyPropertyChanged("Selected");
				UserSelected?.Invoke(this, value);
			}
		}
	}

	public int Count => all.Count;

	public int MatchCount => Shown.Count;

	public string MatchText
	{
		get
		{
			if (search.Length == 0)
			{
				return $"{all.Count} choices";
			}
			return $"{Math.Max(0, Shown.Count - ((selected != null && !Matches(selected)) ? 1 : 0))} of {all.Count} match";
		}
	}

	public event EventHandler<IntroOption> UserSelected;

	public void SetOptions(IEnumerable<IntroOption> options)
	{
		all.Clear();
		all.AddRange(options.OrderBy((IntroOption option) => option.Value));
		Filter();
	}

	public IntroOption Find(int value)
	{
		return all.FirstOrDefault((IntroOption option) => option.Value == value);
	}

	/// <summary>Chooses the option of a value without telling anyone. A value that is not in the list gets an option of its own ("Number 374") so that what the game uses is always shown.</summary>
	public IntroOption Select(int value, Func<int, string> unnamed = null)
	{
		IntroOption option = Find(value);
		if (option == null && value >= 0)
		{
			option = new IntroOption(value, unnamed?.Invoke(value) ?? $"Number {value}");
			all.Add(option);
			all.Sort((IntroOption a, IntroOption b) => a.Value.CompareTo(b.Value));
		}
		selected = option;
		rebuilding++;
		try
		{
			Filter();
			NotifyPropertyChanged("Selected");
			return option;
		}
		finally
		{
			rebuilding--;
		}
	}

	/// <summary>Keeps the options that contain every word of the search (and the chosen one).</summary>
	public void Filter()
	{
		string[] words = search.ToLowerInvariant().Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		List<IntroOption> wanted = all.Where((IntroOption option) => option == selected || Enumerable.All(words, (string word) => option.SearchText.Contains(word))).ToList();
		rebuilding++;
		try
		{
			Synchronize(Shown, wanted);
		}
		finally
		{
			rebuilding--;
		}
		if (selected != null)
		{
			NotifyPropertyChanged("Selected");
		}
		NotifyPropertyChanged("MatchCount");
		NotifyPropertyChanged("MatchText");
	}

	private bool Matches(IntroOption option)
	{
		return Enumerable.All(search.ToLowerInvariant().Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries), (string word) => option.SearchText.Contains(word));
	}

	/// <summary>Makes the collection equal to the wanted list with as few changes as possible (an item that stays is never removed, so a view that shows it keeps it selected).</summary>
	public static void Synchronize<T>(ObservableCollection<T> target, IReadOnlyList<T> wanted) where T : class
	{
		HashSet<T> keep = new HashSet<T>(wanted);
		for (int i = target.Count - 1; i >= 0; i--)
		{
			if (!keep.Contains(target[i]))
			{
				target.RemoveAt(i);
			}
		}
		for (int j = 0; j < wanted.Count; j++)
		{
			if (j >= target.Count || target[j] != wanted[j])
			{
				int existing = target.IndexOf(wanted[j]);
				if (existing >= 0)
				{
					target.Move(existing, j);
				}
				else
				{
					target.Insert(j, wanted[j]);
				}
			}
		}
	}
}
