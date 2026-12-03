using System;
using System.Collections.Generic;
using System.Dynamic;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class AnchorGroup : DynamicObject
{
	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly string header;

	public static IDictionary<string, AnchorGroup> GetTopLevelAnchorGroups(IDataModel model, Func<ModelDelta> tokenFactory)
	{
		HashSet<string> topLevel = new HashSet<string>();
		foreach (string anchor in model.Anchors)
		{
			topLevel.Add(anchor.Split('.')[0]);
		}
		Dictionary<string, AnchorGroup> results = new Dictionary<string, AnchorGroup>();
		foreach (string top in topLevel)
		{
			results.Add(top, new AnchorGroup(model, tokenFactory, top));
		}
		return results;
	}

	public AnchorGroup(IDataModel model, Func<ModelDelta> tokenFactory, string header)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
		this.header = header;
	}

	public override bool TryGetMember(GetMemberBinder binder, out object? result)
	{
		string name = header + "." + binder.Name;
		int address = model.GetAddressFromAnchor(tokenFactory(), -1, name);
		IFormattedRun run = model.GetNextRun(address);
		if (address < 0)
		{
			result = new AnchorGroup(model, tokenFactory, name);
		}
		else if (run is ITableRun table)
		{
			result = new ModelTable(model, table, tokenFactory);
		}
		else
		{
			if (!(run is EggMoveRun eggMoveRun))
			{
				return base.TryGetMember(binder, out result);
			}
			result = new EggTable(model, tokenFactory, eggMoveRun);
		}
		return true;
	}
}
