using System.Diagnostics.CodeAnalysis;
using HavenSoft.AutoImplement.Delegation;

namespace System.Collections.Generic;

public class StubReadonlyDictionary<K, V> : IReadOnlyDictionary<K, V>, IEnumerable<KeyValuePair<K, V>>, IEnumerable, IReadOnlyCollection<KeyValuePair<K, V>>
{
	public Func<K, V> Items = (K arg) => default;

	public PropertyImplementation<IEnumerable<K>> Keys;

	public PropertyImplementation<IEnumerable<V>> Values;

	public PropertyImplementation<int> Count;

	public Func<K, bool> ContainsKey;

	public Func<IEnumerator<KeyValuePair<K, V>>> GetEnumerator;

	public V this[K key] => Items(key);

	IEnumerable<K> IReadOnlyDictionary<K, V>.Keys => Keys?.get() ?? null;

	IEnumerable<V> IReadOnlyDictionary<K, V>.Values => Values?.get() ?? null;

	int IReadOnlyCollection<KeyValuePair<K, V>>.Count => Count?.get() ?? 0;

	bool IReadOnlyDictionary<K, V>.ContainsKey(K key)
	{
		return ContainsKey?.Invoke(key) ?? false;
	}

	IEnumerator<KeyValuePair<K, V>> IEnumerable<KeyValuePair<K, V>>.GetEnumerator()
	{
		return GetEnumerator?.Invoke() ?? null;
	}

	public bool TryGetValue(K key, [MaybeNullWhen(false)] out V value)
	{
		value = default;
		if (!ContainsKey(key))
		{
			return false;
		}
		value = Items(key);
		return true;
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator?.Invoke() ?? null;
	}
}
