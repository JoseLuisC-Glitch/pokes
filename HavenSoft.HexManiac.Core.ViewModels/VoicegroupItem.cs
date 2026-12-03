using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>A voicegroup in a drop-down: its name (from the metadata when there is one), size and the songs that use it.</summary>
public class VoicegroupItem : ViewModelCore
{
	private readonly IDataModel model;

	private IReadOnlyList<string> usedBy;

	public VoicegroupInfo Info { get; }

	public int Address => Info.Address;

	public int EntryCount => Info.EntryCount;

	public int CopyCount => Info.CopyCount;

	/// <summary>True when the address isn't recognizable as a voicegroup (there are no valid instruments).</summary>
	public bool IsCustom => Info.IsCustom;

	/// <summary>"route110" when the metadata names the voicegroup, otherwise "Voicegroup 1351990" or, for something that isn't a voicegroup, "Custom (1351990)".</summary>
	public string Title
	{
		get
		{
			string text;
			if (!Info.IsCustom)
			{
				text = Info.Name;
				if (text == null)
				{
					return $"Voicegroup {Info.Address:X6}";
				}
			}
			else
			{
				text = $"Custom ({Info.Address:X6})";
			}
			return text;
		}
	}

	public IReadOnlyList<string> UsedBy
	{
		get
		{
			return usedBy;
		}
		set
		{
			usedBy = value ?? Array.Empty<string>();
			NotifyPropertyChanged("UsedBy");
			NotifyPropertyChanged("Label");
			NotifyPropertyChanged("Description");
		}
	}

	public string Label
	{
		get
		{
			StringBuilder sb = new StringBuilder(Title);
			if (!Info.IsCustom)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(15, 1, stringBuilder);
				handler.AppendLiteral(" · ");
				handler.AppendFormatted(Info.EntryCount);
				handler.AppendLiteral(" instruments");
				stringBuilder.Append(ref handler);
			}
			sb.Append((usedBy.Count == 0) ? " · unused" : (" · used by " + usedBy[0] + ((usedBy.Count > 1) ? $" +{usedBy.Count - 1}" : string.Empty)));
			return sb.ToString();
		}
	}

	/// <summary>The tooltip: where it is, what its first instruments are and who uses it.</summary>
	public string Description
	{
		get
		{
			StringBuilder sb = new StringBuilder($"{Title} at {Address:X6}");
			if (Info.AnchorName != null && Info.Name != Info.AnchorName)
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
				handler.AppendLiteral(" (");
				handler.AppendFormatted(Info.AnchorName);
				handler.AppendLiteral(")");
				stringBuilder2.Append(ref handler);
			}
			sb.AppendLine();
			if (Info.IsCustom)
			{
				sb.AppendLine("Not recognizable as a voicegroup.");
			}
			else
			{
				StringBuilder stringBuilder = sb;
				StringBuilder stringBuilder3 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder);
				handler.AppendFormatted(Info.EntryCount);
				handler.AppendLiteral(" instruments, starting with: ");
				handler.AppendFormatted(VoicegroupCatalog.DescribeStart(model, Address, Info.EntryCount));
				stringBuilder3.AppendLine(ref handler);
			}
			sb.Append((usedBy.Count == 0) ? "No song uses it." : ("Used by: " + string.Join(", ", usedBy.Take(8)) + ((usedBy.Count > 8) ? $" and {usedBy.Count - 8} more" : string.Empty)));
			return sb.ToString();
		}
	}

	public VoicegroupItem(IDataModel model, VoicegroupInfo info)
	{
		this.model = model;
		Info = info;
		usedBy = info.UsedBy ?? Array.Empty<string>();
	}

	public override string ToString()
	{
		return Label;
	}
}
