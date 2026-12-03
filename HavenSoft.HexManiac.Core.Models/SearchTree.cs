using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Implements a sorted collection with methods for storing and retrieving elements.
/// Unlike a SortedDictionary&lt;&gt;, you can get a value using a key that's not in the dictionary.
/// In such a case, you get the value with the _next_ start position.
/// </summary>
public class SearchTree<T> : IEnumerable<T>, IEnumerable where T : class, ISearchTreePayload
{
	public class SearchPath
	{
		private readonly SearchTree<T> tree;

		private readonly IList<int> directions;

		public T PreviousElement => GetPrevious().Payload;

		public T Element { get; }

		public T NextElement => GetNext().Payload;

		public bool HasElement => Element != null;

		public SearchPath(SearchTree<T> tree, IList<int> directions, T element = null)
		{
			this.tree = tree;
			Element = element;
			this.directions = directions;
		}

		public static bool operator >=(SearchPath path, int index)
		{
			if (index == 0)
			{
				return path.HasElement;
			}
			throw new NotImplementedException();
		}

		public static bool operator <=(SearchPath path, int inedx)
		{
			throw new NotImplementedException();
		}

		public static bool operator <(SearchPath path, int index)
		{
			if (index == 0)
			{
				return !path.HasElement;
			}
			throw new NotImplementedException();
		}

		public static bool operator >(SearchPath path, int index)
		{
			throw new NotImplementedException();
		}

		private TreeNode<T> GetPrevious()
		{
			IList<TreeNode<T>> path = tree.GetNodesOnPath(directions);
			if (!HasElement && directions.Last() == 1)
			{
				return path.Last();
			}
			int checkNodeIndex = path.Count - 1;
			TreeNode<T> previous = path[checkNodeIndex].Left;
			if (previous == null)
			{
				while (checkNodeIndex > 0 && path[checkNodeIndex - 1].Left == path[checkNodeIndex])
				{
					checkNodeIndex--;
				}
				if (checkNodeIndex == 0)
				{
					return null;
				}
				previous = path[checkNodeIndex - 1].Left;
			}
			while (previous.Right != null)
			{
				previous = previous.Right;
			}
			return previous;
		}

		private TreeNode<T> GetNext()
		{
			IList<TreeNode<T>> path = tree.GetNodesOnPath(directions);
			if (!HasElement && directions.Last() == 0)
			{
				return path.Last();
			}
			int checkNodeIndex = path.Count - 1;
			TreeNode<T> next = path[checkNodeIndex].Right;
			if (next == null)
			{
				while (checkNodeIndex > 0 && path[checkNodeIndex - 1].Right == path[checkNodeIndex])
				{
					checkNodeIndex--;
				}
				if (checkNodeIndex == 0)
				{
					return null;
				}
				next = path[checkNodeIndex - 1].Right;
			}
			while (next.Left != null)
			{
				next = next.Left;
			}
			return next;
		}
	}

	public const int LEFT = 0;

	public const int RIGHT = 1;

	private TreeNode<T> root;

	public int Count { get; private set; }

	public SearchPath this[int index]
	{
		get
		{
			List<int> directions = new List<int>();
			TreeNode<T> node = root;
			while (node != null)
			{
				if (index < node.Payload.Start)
				{
					directions.Add(0);
					node = node.Left;
					continue;
				}
				if (node.Payload.Start < index)
				{
					directions.Add(1);
					node = node.Right;
					continue;
				}
				return new SearchPath(this, directions, node.Payload);
			}
			return new SearchPath(this, directions);
		}
	}

	public T this[SearchPath path] => path.Element;

	public void Add(T element)
	{
		if (TreeNode.Add(ref root, element))
		{
			Count++;
		}
	}

	public void Remove(int start)
	{
		if (TreeNode.Remove(ref root, start))
		{
			Count--;
		}
	}

	public void Clear()
	{
		root = null;
		Count = 0;
	}

	private IList<TreeNode<T>> GetNodesOnPath(IEnumerable<int> path)
	{
		List<TreeNode<T>> results = new List<TreeNode<T>>();
		TreeNode<T> node = root;
		results.Add(node);
		foreach (int item in path)
		{
			node = ((item != 0) ? node.Right : node.Left);
			if (node == null)
			{
				break;
			}
			results.Add(node);
		}
		return results;
	}

	public IEnumerable<T> StartingFrom(int index)
	{
		return root.EnumerateFrom(index);
	}

	public IEnumerator<T> GetEnumerator()
	{
		foreach (TreeNode<T> node in root)
		{
			yield return node.Payload;
		}
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
