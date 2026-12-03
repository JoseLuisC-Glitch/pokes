using System;

namespace HavenSoft.HexManiac.Core.Models;

public static class StringDictionaryExtensions
{
	public static bool TryGetValueCaseInsensitive<T>(this ThreadSafeDictionary<string, T> self, string key, out T value)
	{
		if (self.TryGetValue(key, out value))
		{
			return true;
		}
		foreach (string option in self.Keys)
		{
			if (key.Equals(option, StringComparison.CurrentCultureIgnoreCase))
			{
				value = self[option];
				return true;
			}
		}
		value = default;
		return false;
	}
}
