using System;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// The secondary overworld data (field effects: grass, ripples, shadows, dust, with their palettes; and reflection palettes) in the empty right side of the overworld sprites view:
/// a third column of the table tool, shown next to the overworld sprite table with a switch between its two sections. Each section is the complete editor, created when it is first shown.
/// A game with only one of the two tables shows just that section.
/// </summary>
public class OverworldSecondaryElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	/// <summary>The room the panel needs: a column for the sprite table, one for its fields and a third one for this panel.</summary>
	public const double WantedToolPanelWidth = 1000.0;

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private string theme;

	private bool visible = true;

	private OverworldSecondarySection section;

	private FieldEffectElementViewModel fieldEffects;

	private ReflectionPaletteTab reflections;

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public bool HasFieldEffects { get; }

	public bool HasReflections { get; }

	/// <summary>Both sections exist, so there is something to switch between.</summary>
	public bool HasBoth
	{
		get
		{
			if (HasFieldEffects)
			{
				return HasReflections;
			}
			return false;
		}
	}

	public OverworldSecondarySection Section => section;

	public bool ShowFieldEffects => section == OverworldSecondarySection.FieldEffects;

	public bool ShowReflections => section == OverworldSecondarySection.Reflections;

	public ICommand SelectFieldEffects { get; }

	public ICommand SelectReflections { get; }

	/// <summary>The Field Effects editor. Null until that section is shown (and in a game without a field effects table).</summary>
	public FieldEffectElementViewModel FieldEffectsEditor
	{
		get
		{
			if (!HasFieldEffects || !ShowFieldEffects)
			{
				return null;
			}
			return fieldEffects ?? (fieldEffects = new FieldEffectElementViewModel(viewPort, 0, embedded: true));
		}
	}

	/// <summary>The Reflection Palettes editor. Null until that section is shown (and in a game without reflection palettes).</summary>
	public ReflectionPaletteTab ReflectionsEditor
	{
		get
		{
			if (!HasReflections || !ShowReflections)
			{
				return null;
			}
			if (reflections == null)
			{
				reflections = new ReflectionPaletteTab(viewPort);
				reflections.OnError += (object? sender, string e) =>
				{
					viewPort.RaiseError(e);
				};
				reflections.OnMessage += (object? sender, string e) =>
				{
					viewPort.RaiseMessage(e);
				};
			}
			return reflections;
		}
	}

	event EventHandler IArrayElementViewModel.DataChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler IArrayElementViewModel.DataSelected
	{
		add
		{
		}
		remove
		{
		}
	}

	/// <summary>True if the game has something to show here: field effects, reflection palettes, or both.</summary>
	public static bool IsSupported(IDataModel model)
	{
		if (!FieldEffects.IsSupported(model))
		{
			return ReflectionPaletteTab.IsSupported(model);
		}
		return true;
	}

	public OverworldSecondaryElementViewModel(ViewPort viewPort)
	{
		this.viewPort = viewPort;
		model = viewPort.Model;
		HasFieldEffects = FieldEffects.IsSupported(model);
		HasReflections = ReflectionPaletteTab.IsSupported(model);
		section = Normalize(viewPort.SecondarySection);
		SelectFieldEffects = new StubCommand
		{
			CanExecute = (object arg) => HasFieldEffects,
			Execute = (object arg) =>
			{
				Show(OverworldSecondarySection.FieldEffects);
			}
		};
		SelectReflections = new StubCommand
		{
			CanExecute = (object arg) => HasReflections,
			Execute = (object arg) =>
			{
				Show(OverworldSecondarySection.Reflections);
			}
		};
	}

	/// <summary>The section to show: the wanted one if the game has it, otherwise the other.</summary>
	private OverworldSecondarySection Normalize(OverworldSecondarySection wanted)
	{
		if (wanted == OverworldSecondarySection.FieldEffects && !HasFieldEffects)
		{
			return OverworldSecondarySection.Reflections;
		}
		if (wanted == OverworldSecondarySection.Reflections && !HasReflections)
		{
			return OverworldSecondarySection.FieldEffects;
		}
		return wanted;
	}

	public void Show(OverworldSecondarySection wanted)
	{
		wanted = Normalize(wanted);
		viewPort.SecondarySection = wanted;
		if (wanted != section)
		{
			section = wanted;
			Refresh();
			NotifyPropertyChanged("Section");
			NotifyPropertyChanged("ShowFieldEffects");
			NotifyPropertyChanged("ShowReflections");
			NotifyPropertyChanged("FieldEffectsEditor");
			NotifyPropertyChanged("ReflectionsEditor");
		}
	}

	/// <summary>Reads again whatever was changed in the ROM since the shown section last looked (an undo, an edit in the table tool...).</summary>
	private void Refresh()
	{
		if (ShowFieldEffects)
		{
			fieldEffects?.UpdateIfEdited();
		}
		if (ShowReflections)
		{
			reflections?.ReloadIfEdited();
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is OverworldSecondaryElementViewModel next))
		{
			return false;
		}
		if (next.model != model)
		{
			return false;
		}
		Visible = other.Visible;
		Refresh();
		return true;
	}
}
