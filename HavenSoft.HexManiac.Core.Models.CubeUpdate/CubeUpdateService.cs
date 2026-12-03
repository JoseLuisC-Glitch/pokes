using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

/// <summary>
/// Everything "Update CUBE" does that does not need a window: find which CUBE version a hacked ROM comes from, merge its edits into the new CUBE, and write the metadata for the result.
/// </summary>
public static class CubeUpdateService
{
	public const string CurrentName = "the current CUBE";

	/// <summary>Less of the ROM than this agrees with a known version: it is not a CUBE that this program knows.</summary>
	public const double MinimumAgreement = 0.8;

	/// <summary>A model of a ROM and its metadata lines, the way File &gt; Open makes it.</summary>
	public static IDataModel Load(Singletons singletons, byte[] rom, string[] tomlLines)
	{
		HardcodeTablesModel hardcodeTablesModel = new HardcodeTablesModel(singletons, rom, (tomlLines == null) ? null : new StoredMetadata(tomlLines));
		hardcodeTablesModel.InitializationWorkload.Wait();
		return hardcodeTablesModel;
	}

	public static string[] Export(Singletons singletons, IDataModel model)
	{
		GameReferenceTables references = (singletons.GameReferenceTables.TryGetValue(model.GetGameCode(), out GameReferenceTables table) ? table : null);
		return model.ExportMetadata(references, singletons.MetadataInfo).Serialize();
	}

	/// <summary>The graph walk is recursive and the ROM is deep: it runs on a thread with a big stack.</summary>
	public static void OnBigStack(Action action)
	{
		Exception error = null;
		Thread thread = new Thread(() =>
		{
			try
			{
				action();
			}
			catch (Exception ex)
			{
				error = ex;
			}
		}, 536870912);
		thread.Start();
		thread.Join();
		if (error != null)
		{
			throw (error is CubeUpdateException) ? error : new CubeUpdateException(error.Message);
		}
	}

	public static Dictionary<ulong, ulong> Fingerprint(IDataModel model)
	{
		return CubeFingerprint.Compute(new RomGraph(model));
	}

	/// <param name="userRom">The hacked ROM, as it is now.</param>
	/// <param name="userToml">The metadata of the hacked ROM (old versions of the .toml are fine: tables that it does not know are simply taken from the new CUBE).</param>
	/// <param name="newRom">The new CUBE, built from Emerald by the patch that ships with the program.</param>
	/// <param name="newToml">The .toml that ships with the new CUBE.</param>
	/// <param name="versions">What the older CUBE versions look like (CubeFingerprint).</param>
	public static CubeUpdateResult Update(Singletons singletons, byte[] userRom, string[] userToml, byte[] newRom, string[] newToml, IReadOnlyList<CubeFingerprint.VersionDelta> versions, Action<string> progress = null)
	{
		CubeUpdateResult result = null;
		OnBigStack(() =>
		{
			result = UpdateInternal(singletons, userRom, userToml, newRom, newToml, versions, progress ?? ((Action<string>)((string _) =>
			{
			})));
		});
		return result;
	}

	private static CubeUpdateResult UpdateInternal(Singletons singletons, byte[] userRom, string[] userToml, byte[] newRom, string[] newToml, IReadOnlyList<CubeFingerprint.VersionDelta> versions, Action<string> progress)
	{
		progress("Reading your ROM...");
		IDataModel user = Load(singletons, userRom, userToml);
		progress("Reading the new CUBE...");
		IDataModel target = Load(singletons, (byte[])newRom.Clone(), newToml);
		Dictionary<ulong, ulong> current = Fingerprint(target);
		CubeFingerprint.Detection best = CubeFingerprint.Detect(Fingerprint(user), current, versions, "the current CUBE")[0];
		double agreement = ((best.Total == 0) ? 0.0 : ((double)best.Matches / (double)best.Total));
		if (agreement < 0.8)
		{
			throw new CubeUpdateException($"This ROM is not one of the CUBE versions that Update CUBE knows (the closest one agrees in {agreement:P0} of the data; at least {0.8:P0} is needed). " + "Only ROMs made from a CUBE release can be updated. If this ROM is a CUBE, check that the .toml next to it is the one that was saved with it.");
		}
		bool refresh = best.Delta == null;
		progress(refresh ? "Moving your changes onto a fresh copy of CUBE..." : "Moving your changes into the new CUBE...");
		CubeUpdater updater = new CubeUpdater(user, target, refresh ? current : CubeFingerprint.Apply(current, best.Delta));
		if (refresh)
		{
			updater.Report.Notes.Add("This ROM already was the current CUBE: your changes were moved onto a fresh copy of it and its metadata (.toml) was rebuilt from the one that ships with the program.");
		}
		updater.Report.DetectedVersion = best.Name;
		updater.Report.VersionMatches = best.Matches;
		updater.Report.VersionTotal = best.Total;
		updater.Run();
		List<string> lost = new List<string>();
		int named = 0;
		foreach (string name in user.Anchors)
		{
			if (target.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name) >= 0)
			{
				continue;
			}
			int uAddress = user.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
			int copy = ((uAddress >= 0) ? updater.CopiedAddressOf(uAddress) : (-1));
			IFormattedRun uRun = ((uAddress >= 0) ? user.GetNextRun(uAddress) : null);
			if (copy < 0 || uRun == null || uRun.Start != uAddress || !string.IsNullOrEmpty(target.GetAnchorFromAddress(-1, copy)))
			{
				lost.Add(name);
				continue;
			}
			try
			{
				updater.Result.ObserveAnchorWritten(new ModelDelta(), name, uRun.Duplicate(copy, SortedSpan<int>.None));
				named++;
			}
			catch (Exception)
			{
				lost.Add(name);
			}
		}
		if (named > 0)
		{
			updater.Report.Notes.Add($"{named} names of your own data (scripts, sprites...) were kept on the copies of that data in the new ROM.");
		}
		if (lost.Count > 0)
		{
			updater.Report.Notes.Add($"{lost.Count} names that only your ROM's metadata has (for example {string.Join(", ", lost.Take(3))}) were not added to the new metadata. The data behind them was carried over when it belongs to a table or to something a table points to.");
		}
		progress("Writing the metadata...");
		string[] toml = Export(singletons, updater.Result);
		toml = AddAuthorsLists(toml, userToml);
		return new CubeUpdateResult
		{
			Rom = updater.Result.RawData,
			Toml = toml,
			Report = updater.Report
		};
	}

	/// <summary>The lists that the author made themselves (not in the new CUBE's metadata) stay available.</summary>
	public static string[] AddAuthorsLists(string[] newToml, string[] userToml)
	{
		if (userToml == null)
		{
			return newToml;
		}
		StoredMetadata metadata = new StoredMetadata(newToml);
		HashSet<string> known = new HashSet<string>(metadata.Lists.Select((StoredList storedList) => storedList.Name));
		List<StoredList> extra = new StoredMetadata(userToml).Lists.Where((StoredList storedList) => !known.Contains(storedList.Name)).ToList();
		if (extra.Count == 0 || !(metadata.Lists is IList<StoredList> lists))
		{
			return newToml;
		}
		foreach (StoredList list in extra)
		{
			lists.Add(list);
		}
		return metadata.Serialize();
	}
}
