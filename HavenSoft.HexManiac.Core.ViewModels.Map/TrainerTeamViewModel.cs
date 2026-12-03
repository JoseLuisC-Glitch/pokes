using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class TrainerTeamViewModel : ViewModelCore
{
	private readonly IDataModel model;

	private readonly int trainerID;

	private readonly Func<ModelDelta> tokenGenerator;

	private string teamText;

	public string TrainerIDText
	{
		get
		{
			string name = model.GetOptions("data.trainers.stats")[trainerID];
			int splitter = name.IndexOf("~");
			if (splitter != -1)
			{
				name = name.Substring(splitter);
			}
			return name;
		}
	}

	public string TrainerTeam
	{
		get
		{
			if (teamText != null)
			{
				return teamText;
			}
			ModelTable table = model.GetTableModel("data.trainers.stats");
			if (table == null || !trainerID.InRange(0, table.Count))
			{
				return string.Empty;
			}
			int teamAddress = table[trainerID].GetAddress("pokemon");
			if (!(model.GetNextRun(teamAddress) is ITrainerTeamRun team))
			{
				return string.Empty;
			}
			if (TeamVisualizations.Count == 0)
			{
				UpdateTeamVisualizations(team);
			}
			return teamText = team.SerializeRun();
		}
		set
		{
			teamText = value;
			ModelTable table = model.GetTableModel("data.trainers.stats");
			if (table == null || !trainerID.InRange(0, table.Count))
			{
				return;
			}
			int teamAddress = table[trainerID].GetAddress("pokemon");
			if (model.GetNextRun(teamAddress) is ITrainerTeamRun team)
			{
				IStreamRun newRun = team.DeserializeRun(value, tokenGenerator(), out IReadOnlyList<int> _, out IReadOnlyList<int> _);
				model.ObserveRunWritten(tokenGenerator(), newRun);
				if (newRun.Start != team.Start)
				{
					DataMoved.Raise(this, new DataMovedEventArgs("Trainer Team", newRun.Start));
				}
				UpdateTeamVisualizations(newRun);
				NotifyPropertyChanged("TrainerTeam");
			}
		}
	}

	public TextEditorViewModel TrainerContent { get; } = new TextEditorViewModel();

	public ObservableCollection<IPixelViewModel> TeamVisualizations { get; } = new ObservableCollection<IPixelViewModel>();

	public event EventHandler<DataMovedEventArgs> DataMoved;

	public TrainerTeamViewModel(IDataModel model, int trainerID, Func<ModelDelta> tokenGenerator)
	{
		this.model = model;
		this.trainerID = trainerID;
		this.tokenGenerator = tokenGenerator;
		TrainerContent.PreFormatter = ExpansionTrainerTeamRun.TeamFormatterFor(model);
		TrainerContent.Content = TrainerTeam;
		TrainerContent.Bind("Content", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
		{
			TrainerTeam = sender.Content;
		});
	}

	private void UpdateTeamVisualizations(IStreamRun team)
	{
		TeamVisualizations.Clear();
		if (team == null)
		{
			return;
		}
		foreach (IPixelViewModel vis in team.Visualizations)
		{
			TeamVisualizations.Add(vis);
		}
	}

	public IReadOnlyList<AutocompleteItem> GetTrainerAutocomplete(string line, int lineIndex, int characterIndex)
	{
		ModelTable table = model.GetTableModel("data.trainers.stats");
		if (table == null || !trainerID.InRange(0, table.Count))
		{
			return null;
		}
		int teamAddress = table[trainerID].GetAddress("pokemon");
		if (!(model.GetNextRun(teamAddress) is ITrainerTeamRun team))
		{
			return null;
		}
		return team.GetAutoCompleteOptions(line, lineIndex, characterIndex);
	}

	public void Refresh()
	{
		teamText = null;
		TeamVisualizations.Clear();
		NotifyPropertyChanged("TrainerTeam");
	}
}
