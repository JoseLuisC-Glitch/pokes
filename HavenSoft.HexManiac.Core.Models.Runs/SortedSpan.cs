using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public static class SortedSpan
{
	public static SortedSpan<T> One<T>(T element) where T : IComparable<T>
	{
		return new SortedSpan<T>(element);
	}
}
public class SortedSpan<T> : IReadOnlyList<T>, IEnumerable<T>, IEnumerable, IReadOnlyCollection<T> where T : IComparable<T>
{
	private readonly T[] elements;

	public int Count { get; }

	public T this[int index] => elements[index];

	public static SortedSpan<T> None { get; } = new SortedSpan<T>(new T[0], 0);

	public SortedSpan(T single)
	{
		T[] array = new T[1] { single };
		elements = array;
		Count = 1;
	}

	public SortedSpan(IReadOnlyList<T> source)
	{
		SortedSet<T> set = new SortedSet<T>(source);
		Count = set.Count;
		elements = new T[set.Count];
		int i = 0;
		foreach (T t in set)
		{
			elements[i++] = t;
		}
	}

	/// <summary>
	/// Calling this constructor is dangerous!
	/// You need to guarantee that the array is not shared, and the array elements are already unique and sorted.
	/// </summary>
	public SortedSpan(T[] elements, int length)
	{
		this.elements = elements;
		Count = length;
	}

	public SortedSpan<T> Add1(T value)
	{
		T[] newElements = new T[Count + 1];
		int newElementCount = 0;
		int oldElementIndex = 0;
		int compare = 0;
		while (oldElementIndex < Count)
		{
			compare = elements[oldElementIndex].CompareTo(value);
			if (compare >= 0)
			{
				break;
			}
			newElements[newElementCount++] = elements[oldElementIndex++];
		}
		if (oldElementIndex < Count && compare == 0)
		{
			oldElementIndex++;
		}
		newElements[newElementCount++] = value;
		Array.Copy(elements, oldElementIndex, newElements, newElementCount, Count - oldElementIndex);
		newElementCount += Count - oldElementIndex;
		return new SortedSpan<T>(newElements, newElementCount);
	}

	public SortedSpan<T> Remove1(T value)
	{
		T[] newElements = new T[Count];
		int i = 0;
		while (i < Count && elements[i].CompareTo(value) != 0)
		{
			newElements[i] = elements[i++];
		}
		if (Count - 1 - i > 0)
		{
			Array.Copy(elements, i + 1, newElements, i, Count - 1 - i);
			i = Count - 1;
		}
		return new SortedSpan<T>(newElements, i);
	}

	public SortedSpan<T> Add(SortedSpan<T> other)
	{
		if (other == null || other.Count == 0)
		{
			return this;
		}
		if (Count == 0)
		{
			return other;
		}
		T[] newElements = new T[Count + other.Count];
		int a = 0;
		int b = 0;
		int d = 0;
		int compare = 0;
		while (a < Count && b < other.Count)
		{
			ref readonly T reference = ref elements[a];
			T other2 = other.elements[b];
			compare = reference.CompareTo(other2);
			if (compare < 0)
			{
				newElements[d++] = elements[a++];
				continue;
			}
			newElements[d++] = other.elements[b++];
			if (compare == 0)
			{
				a++;
			}
		}
		if (a < Count)
		{
			Array.Copy(elements, a, newElements, d, Count - a);
			d += Count - a;
		}
		if (b < other.Count)
		{
			Array.Copy(other.elements, b, newElements, d, other.Count - b);
			d += other.Count - b;
		}
		return new SortedSpan<T>(newElements, d);
	}

	public SortedSpan<T> Remove(SortedSpan<T> other)
	{
		T[] newElements = new T[Count];
		int a = 0;
		int b = 0;
		int d = 0;
		int compare = 0;
		while (a < Count && b < other.Count)
		{
			ref readonly T reference = ref elements[a];
			T other2 = other.elements[b];
			compare = reference.CompareTo(other2);
			if (compare > 0)
			{
				b++;
				continue;
			}
			if (compare < 0)
			{
				newElements[d++] = elements[a++];
				continue;
			}
			a++;
			b++;
		}
		Array.Copy(elements, a, newElements, d, Count - a);
		return new SortedSpan<T>(newElements, d);
	}

	public IEnumerator<T> GetEnumerator()
	{
		return elements.Take(Count).GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	public bool ContainsAll(SortedSpan<T> sources)
	{
		if (sources.Count == 0)
		{
			return true;
		}
		if (Count == 0)
		{
			return false;
		}
		int i = 0;
		int j = 0;
		while (i < Count && j < sources.Count)
		{
			ref readonly T reference = ref elements[i];
			T other = sources[j];
			int compare = reference.CompareTo(other);
			if (compare > 0)
			{
				return false;
			}
			if (compare < 0)
			{
				i++;
			}
			if (compare == 0)
			{
				i++;
				j++;
			}
		}
		return j == sources.Count;
	}
}
