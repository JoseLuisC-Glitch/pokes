using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record EventGroupModel(ModelArrayElement? Element)
{
	public List<ObjectEventModel> Objects
	{
		get
		{
			if (Element == null)
			{
				return new List<ObjectEventModel>();
			}
			if (!Element.TryGetSubTable(Format.Objects, out ModelTable objects))
			{
				return new List<ObjectEventModel>();
			}
			return objects.Select((ModelArrayElement obj) => new ObjectEventModel(obj)).ToList();
		}
	}

	public List<ScriptEventModel> Scripts
	{
		get
		{
			if (Element == null)
			{
				return new List<ScriptEventModel>();
			}
			if (!Element.TryGetSubTable(Format.Scripts, out ModelTable scripts))
			{
				return new List<ScriptEventModel>();
			}
			return scripts.Select((ModelArrayElement obj) => new ScriptEventModel(obj)).ToList();
		}
	}

	public List<WarpEventModel> Warps
	{
		get
		{
			if (Element == null)
			{
				return new List<WarpEventModel>();
			}
			if (!Element.TryGetSubTable(Format.Warps, out ModelTable warps))
			{
				return new List<WarpEventModel>();
			}
			return warps.Select((ModelArrayElement obj) => new WarpEventModel(obj)).ToList();
		}
	}

	public List<SignpostEventModel> Signposts
	{
		get
		{
			if (Element == null)
			{
				return new List<SignpostEventModel>();
			}
			if (!Element.TryGetSubTable(Format.Signposts, out ModelTable signposts))
			{
				return new List<SignpostEventModel>();
			}
			return signposts.Select((ModelArrayElement sp) => new SignpostEventModel(sp)).ToList();
		}
	}
}
