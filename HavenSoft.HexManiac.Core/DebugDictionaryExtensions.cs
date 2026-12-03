using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core;

public static class DebugDictionaryExtensions
{
	public static DebugDictionary<TKey, TValue> Debug<TKey, TValue>(this IDictionary<TKey, TValue> self, TKey watch)
	{
		return new DebugDictionary<TKey, TValue>(self, watch);
	}
}
