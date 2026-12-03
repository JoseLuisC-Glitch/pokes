using System.Collections.Generic;
using System.Diagnostics;

namespace HavenSoft.HexManiac.Core;

public class DebugDictionary<TKey, TValue> : DictionaryDecorator<TKey, TValue>
{
	private readonly TKey watchKey;

	public DebugDictionary(IDictionary<TKey, TValue> core, TKey watch)
	{
		IDictionary<TKey, TValue> dictionary = (InnerDictionary = core);
		watchKey = watch;
	}

	public override bool Remove(KeyValuePair<TKey, TValue> item)
	{
		if (item.Key.Equals(watchKey))
		{
			Debugger.Break();
		}
		return base.Remove(item);
	}

	public override bool Remove(TKey key)
	{
		if (key.Equals(watchKey))
		{
			Debugger.Break();
		}
		return base.Remove(key);
	}
}
