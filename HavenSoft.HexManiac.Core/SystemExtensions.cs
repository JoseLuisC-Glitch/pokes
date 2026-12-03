using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core;

public static class SystemExtensions
{
	private static readonly IReadOnlyList<string> byteToString = (from i in 256.Range()
		select i.ToString("X2")).ToArray();

	public static string ToHexString(this byte value)
	{
		return byteToString[value];
	}

	public static void RaiseCanExecuteChanged(this StubCommand self)
	{
		self?.CanExecuteChanged.Invoke(self, EventArgs.Empty);
	}

	public static void Raise(this EventHandler handler, object source)
	{
		handler?.Invoke(source, EventArgs.Empty);
	}

	public static void Raise<T>(this EventHandler<T> handler, object source, T args)
	{
		handler?.Invoke(source, args);
	}

	public static T LimitToRange<T>(this T value, T lower, T upper) where T : IComparable<T>
	{
		if (upper.CompareTo(lower) < 0)
		{
			throw new ArgumentException($"upper value {upper} is less than lower value {lower}");
		}
		if (value.CompareTo(lower) < 0)
		{
			return lower;
		}
		T other = value;
		if (upper.CompareTo(other) < 0)
		{
			return upper;
		}
		return value;
	}

	/// <summary>
	/// Returns true if min &lt;= value and value &lt; max
	/// </summary>
	public static bool InRange<T>(this T value, T min, T max) where T : IComparable<T>
	{
		if (min.CompareTo(value) <= 0)
		{
			return value.CompareTo(max) < 0;
		}
		return false;
	}

	public static bool TryParseInt(this string str, out int result)
	{
		bool negate = str.StartsWith("-");
		if (negate)
		{
			str = str.Substring(1);
		}
		if (str.StartsWith("0x") && int.TryParse(str.Substring(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
		{
			return true;
		}
		if (int.TryParse(str, out result))
		{
			if (negate)
			{
				result = -result;
			}
			return true;
		}
		return false;
	}

	public static bool TryParseInt(this ReadOnlySpan<char> str, out int result)
	{
		if (str.StartsWith("0x") && int.TryParse(str.Slice(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
		{
			return true;
		}
		if (int.TryParse(str, out result))
		{
			return true;
		}
		return false;
	}

	public static IEnumerable<int> Range(this int count)
	{
		return Enumerable.Range(0, count);
	}

	public static IEnumerable<T> Range<T>(this int count, Func<int, T> selector)
	{
		return Enumerable.Range(0, count).Select(selector);
	}

	/// <summary>
	/// Returns the number of times each element appears in the sequence.
	/// </summary>
	public static Dictionary<T, int> ToHistogram<T>(this IEnumerable<T> elements) where T : IEquatable<T>
	{
		Dictionary<T, int> result = new Dictionary<T, int>();
		foreach (T element in elements)
		{
			if (!result.ContainsKey(element))
			{
				result[element] = 0;
			}
			result[element]++;
		}
		return result;
	}

	public static T MostCommonKey<T>(this IDictionary<T, int> histogram)
	{
		bool first = true;
		T best = default;
		int bestCount = 0;
		foreach (KeyValuePair<T, int> pair in histogram)
		{
			if (first)
			{
				best = pair.Key;
				bestCount = pair.Value;
				first = false;
			}
			else if (pair.Value > bestCount)
			{
				best = pair.Key;
				bestCount = pair.Value;
			}
		}
		return best;
	}

	/// <summary>
	/// Returns all the elements in a collection until one meets a condition.
	/// Does not include the element that meets the condition.
	/// </summary>
	public static IEnumerable<T> Until<T>(this IEnumerable<T> list, Func<T, bool> func)
	{
		foreach (T element in list)
		{
			if (func(element))
			{
				break;
			}
			yield return element;
		}
	}

	public static IEnumerable<string> TrimAll(this IEnumerable<string> list)
	{
		foreach (string item in list)
		{
			string text = item?.Trim();
			if (!string.IsNullOrEmpty(text))
			{
				yield return text;
			}
		}
	}

	public static T FirstOfTypeOrDefault<T>(this IEnumerable list) where T : class
	{
		foreach (object item in list)
		{
			if (item is T t)
			{
				return t;
			}
		}
		return null;
	}

	public static T FirstOfType<T>(this IEnumerable list) where T : class
	{
		return list.FirstOfTypeOrDefault<T>() ?? throw new InvalidOperationException($"Enumerable did not contain any {typeof(T)} elements.");
	}

	public static int MatchPairIndex<T>(this ReadOnlySpan<T> collection, T start, T end) where T : IEquatable<T>
	{
		bool started = false;
		int depth = 0;
		int index = -1;
		ReadOnlySpan<T> readOnlySpan = collection;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			T c = readOnlySpan[i];
			index++;
			if (!c.Equals(start) && !c.Equals(end))
			{
				continue;
			}
			if (c.Equals(start))
			{
				started = true;
				depth++;
			}
			else if (started)
			{
				depth--;
				if (depth == 0)
				{
					return index;
				}
			}
		}
		return -1;
	}

	public static bool IsNullOrEmpty<T>(this IEnumerable<T> list)
	{
		if (list == null)
		{
			return true;
		}
		return !list.Any();
	}

	public static void Sort<T>(this List<T> list, Func<T, T, int> compare)
	{
		list.Sort(new StubComparer<T>
		{
			Compare = compare
		});
	}

	public static void AddRange<T>(this HashSet<T> set, IEnumerable<T> items)
	{
		foreach (T item in items)
		{
			set.Add(item);
		}
	}

	public static void AddRange<T>(this ObservableCollection<T> set, IEnumerable<T> items)
	{
		foreach (T item in items)
		{
			set.Add(item);
		}
	}

	public static bool All<T>(this ReadOnlySpan<T> span, Func<T, bool> predicate)
	{
		bool match = true;
		int i = 0;
		while (match && i < span.Length)
		{
			match = predicate(span[i]);
			i++;
		}
		return match;
	}

	public static int Count<T>(this IEnumerable<T> list, T c) where T : struct
	{
		return list.Count((T ch) => ch.Equals(c));
	}

	public static int Count<T>(this ReadOnlySpan<T> list, T c) where T : struct
	{
		int count = 0;
		ReadOnlySpan<T> readOnlySpan = list;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			T ch = readOnlySpan[i];
			if (c.Equals(ch))
			{
				count++;
			}
		}
		return count;
	}

	public static int IndexOf<T>(this IReadOnlyList<T> list, T element)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (object.Equals(list[i], element))
			{
				return i;
			}
		}
		return -1;
	}

	public static int IndexOf<T>(this T[] list, T element) where T : IEquatable<T>
	{
		for (int i = 0; i < list.Length; i++)
		{
			if (list[i].Equals(element))
			{
				return i;
			}
		}
		return -1;
	}

	public static void WriteInto<T>(this IReadOnlyList<T> list, T[] array, int index)
	{
		for (int i = 0; i < list.Count; i++)
		{
			array[index + i] = list[i];
		}
	}

	public static void AddShort(this IList<byte> data, int value)
	{
		data.Add((byte)value);
		data.Add((byte)(value >> 8));
	}

	public static string Join(this string separator, IEnumerable<string> elements)
	{
		return string.Join(separator, elements);
	}

	public static string[] Split(this string self, string token)
	{
		return self.Split(new string[1] { token }, StringSplitOptions.None);
	}

	public static string[] SplitLines(this string self)
	{
		return self.Split(new string[2]
		{
			Environment.NewLine,
			"\n"
		}, StringSplitOptions.None);
	}

	public static string[] SplitLast(this string self, char c)
	{
		string[] result = new string[2]
		{
			self,
			string.Empty
		};
		for (int i = self.Length - 1; i >= 0; i--)
		{
			if (self[i] == c)
			{
				result[0] = self.Substring(0, i);
				result[1] = self.Substring(i + 1);
				break;
			}
		}
		return result;
	}

	public static void CombineTokens(this IList<string> tokens, string startToken, string endToken)
	{
		TableStreamRun.Recombine(tokens, startToken, endToken);
	}

	public static string CombineLines(this IReadOnlyList<string> lines)
	{
		return lines.Aggregate((string a, string b) => a + Environment.NewLine + b);
	}

	public static string ReplaceOne(this string input, string search, string replacement)
	{
		int index = input.IndexOf(search);
		if (index == -1)
		{
			return input;
		}
		return input.Substring(0, index) + replacement + input.Substring(index + search.Length);
	}

	public static StringBuilder TrimEnd(this StringBuilder sb)
	{
		if (sb == null || sb.Length == 0)
		{
			return sb;
		}
		int i = sb.Length - 1;
		while (i >= 0 && char.IsWhiteSpace(sb[i]))
		{
			i--;
		}
		if (i < sb.Length - 1)
		{
			sb.Length = i + 1;
		}
		return sb;
	}

	public static bool IsAny<T>(this T self, params T[] options)
	{
		return Enumerable.Contains(options, self);
	}

	public static T Fluent<T>(this T self, Action<T> action)
	{
		action(self);
		return self;
	}

	/// <summary>
	/// Returns how many letters within partial can be matched into the full string
	/// </summary>
	public static int MatchLength(this string full, string partial, bool onlyCheckLettersAndDigits = false)
	{
		int j = 0;
		for (int i = 0; i < partial.Length; i++)
		{
			if (onlyCheckLettersAndDigits && !char.IsLetterOrDigit(partial[i]))
			{
				continue;
			}
			char testPartial = char.ToUpperInvariant(partial[i]);
			if (partial[i] == 'é')
			{
				testPartial = 'E';
			}
			if (partial[i] == 'á')
			{
				testPartial = 'A';
			}
			while (j < full.Length)
			{
				char testFull = char.ToUpperInvariant(full[j]);
				if (full[j] == 'é')
				{
					testFull = 'E';
				}
				if (full[j] == 'á')
				{
					testFull = 'A';
				}
				j++;
				if (testFull == testPartial)
				{
					break;
				}
				if (j == full.Length)
				{
					return i;
				}
			}
			if (j == full.Length)
			{
				return i + 1;
			}
		}
		return partial.Length;
	}

	public static bool MatchesPartial(this string full, string partial, bool onlyCheckLettersAndDigits = false)
	{
		if (full == null || partial == null)
		{
			return false;
		}
		return full.MatchLength(partial, onlyCheckLettersAndDigits) == partial.Length;
	}

	/// <summary>
	/// Measures the amount of 'skipped letters' in a match
	/// </summary>
	public static int SkipCount(this string full, string partial)
	{
		if (partial.Length < 2)
		{
			return 0;
		}
		int bestSkipCount = full.Length;
		char startPartial = compare(partial[0]);
		for (int startPoint = 0; startPoint <= full.Length - partial.Length; startPoint++)
		{
			if (compare(full[startPoint]) != startPartial)
			{
				continue;
			}
			int skipCount = 0;
			int k = 1;
			char currentPartial = compare(partial[1]);
			for (int j = startPoint + 1; j < full.Length; j++)
			{
				if (compare(full[j]) == currentPartial)
				{
					k++;
					if (k == partial.Length)
					{
						break;
					}
					currentPartial = compare(partial[k]);
				}
				else
				{
					skipCount++;
				}
			}
			if (k >= partial.Length)
			{
				bestSkipCount = Math.Min(bestSkipCount, skipCount);
				if (bestSkipCount == 0)
				{
					return 0;
				}
			}
		}
		return bestSkipCount;
		static char compare(char letter)
		{
			char c = char.ToUpperInvariant(letter);
			if (letter == 'é')
			{
				c = 'E';
			}
			if (letter == 'á')
			{
				c = 'A';
			}
			return c;
		}
	}

	public static int IndexOfPartial(this IReadOnlyList<string> names, string input)
	{
		int matchIndex = names.IndexOf(input);
		if (matchIndex != -1)
		{
			return matchIndex;
		}
		List<int> partialList = (from i in names.Count.Range()
			where names[i].MatchesPartial(input)
			select i).ToList();
		partialList = ScriptParser.SortOptions(partialList, input, (int i) => names[i]).ToList();
		if (partialList.Count == 0)
		{
			return -1;
		}
		return partialList[0];
	}

	public static IEnumerable<string> EnumerateOrders(IReadOnlyList<string> parts)
	{
		if (parts.Count == 1)
		{
			yield return parts[0];
			yield break;
		}
		foreach (string token in parts)
		{
			List<string> otherTokens = parts.Except(token).ToList();
			foreach (string result in EnumerateOrders(otherTokens))
			{
				yield return token + "." + result;
			}
		}
	}

	public static IEnumerable<T> Except<T>(this IEnumerable<T> collection, params T[] remove)
	{
		return Enumerable.Except(collection, remove);
	}

	public static bool MatchesPartialWithReordering(this string full, string partial)
	{
		if (partial.Length == 0)
		{
			return true;
		}
		if (partial.Contains('.'))
		{
			return full.MatchesPartial(partial);
		}
		List<string> parts = full.Split('.').ToList();
		while (partial.Length > 0)
		{
			if (parts.Count == 0)
			{
				return false;
			}
			int bestMatchIndex = 0;
			int bestMatchValue = parts[0].MatchLength(partial);
			for (int i = 1; i < parts.Count; i++)
			{
				int matchValue = parts[i].MatchLength(partial);
				if (matchValue > bestMatchValue)
				{
					int num = i;
					int num2 = matchValue;
					bestMatchIndex = num;
					bestMatchValue = num2;
				}
			}
			if (bestMatchValue == 0)
			{
				return false;
			}
			parts.RemoveAt(bestMatchIndex);
			partial = partial.Substring(bestMatchValue);
		}
		return true;
	}

	public static bool MatchesPartialWithReordering1(this string full, string partial)
	{
		if (partial.Length == 0)
		{
			return true;
		}
		foreach (string item in EnumerateOrders((from part in full.Split('.')
			where part.Any(partial.Contains)
			select part).ToList()))
		{
			if (item.MatchesPartial(partial, onlyCheckLettersAndDigits: true))
			{
				return true;
			}
		}
		return false;
	}

	public static uint BitLetters(this string token)
	{
		uint result = 0u;
		foreach (char letter in token)
		{
			if (letter >= 'a' && letter <= 'z')
			{
				result |= (uint)(1 << letter - 97);
			}
			if (letter >= 'A' && letter <= 'Z')
			{
				result |= (uint)(1 << letter - 65);
			}
		}
		return result;
	}

	public static string ToAddress(this int address)
	{
		return address.ToString("X6");
	}

	public static IList<int> FindMatches(this string input, IReadOnlyList<string> options)
	{
		List<int> result = new List<int>();
		uint seekBits = input.BitLetters();
		for (int i = 0; i < options.Count; i++)
		{
			uint includedBits = options[i].BitLetters();
			if ((seekBits & ~includedBits) != 0)
			{
				continue;
			}
			if (!input.Contains("."))
			{
				if (options[i].MatchesPartialWithReordering(input))
				{
					result.Add(i);
				}
			}
			else if (options[i].MatchesPartial(input))
			{
				result.Add(i);
			}
		}
		return result;
	}

	public static byte[] ToByteArray(this string content)
	{
		return (from t in content.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			select (byte)int.Parse(t, NumberStyles.HexNumber)).ToArray();
	}

	public static T From<T>(this Random rnd, IReadOnlyList<T> list)
	{
		int index = rnd.Next(list.Count);
		return list[index];
	}

	public static T Ensure<T>(this IList<T> list, Func<T, bool> predicate, T element)
	{
		T existing = list.FirstOrDefault(predicate);
		if (existing != null)
		{
			return existing;
		}
		list.Add(element);
		return element;
	}

	public static V Ensure<K, V>(this IDictionary<K, V> dict, K key, Func<V> valueFactory)
	{
		if (dict.TryGetValue(key, out V result))
		{
			return result;
		}
		return dict[key] = valueFactory();
	}
}
