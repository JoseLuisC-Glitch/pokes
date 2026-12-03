using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public static class TreeNode
{
	public static TreeNode<T> From<T>(T element) where T : ISearchTreePayload
	{
		return new TreeNode<T>(element);
	}

	/// <returns>True if the size of the collection grew.</returns>
	public static bool Add<T>(ref TreeNode<T> node, T element) where T : ISearchTreePayload
	{
		return TreeNode<T>.Add(ref node, element) != AddType.ReplaceExisting;
	}

	/// <returns>True if a node was actually removed.</returns>
	public static bool Remove<T>(ref TreeNode<T> node, int key) where T : ISearchTreePayload
	{
		return TreeNode<T>.Remove(ref node, key) != RemoveType.NoRemoval;
	}

	public static void RotateRight<T>(ref TreeNode<T> node) where T : ISearchTreePayload
	{
		TreeNode<T> newRoot = node.Left;
		node.Left = newRoot.Right;
		newRoot.Right = node;
		node = newRoot;
	}

	public static void RotateLeft<T>(ref TreeNode<T> node) where T : ISearchTreePayload
	{
		TreeNode<T> newRoot = node.Right;
		node.Right = newRoot.Left;
		newRoot.Left = node;
		node = newRoot;
	}

	public static void Rotate<T>(ref TreeNode<T> node, int direction) where T : ISearchTreePayload
	{
		if (direction == 0)
		{
			RotateLeft(ref node);
		}
		else
		{
			RotateRight(ref node);
		}
	}

	public static bool IsBlack<T>(this TreeNode<T> node) where T : ISearchTreePayload
	{
		return (node?.Color ?? TreeColor.Black) == TreeColor.Black;
	}

	public static bool BlackWithBlackChildren<T>(this TreeNode<T> node) where T : ISearchTreePayload
	{
		if (node == null || node.Color == TreeColor.Red)
		{
			return false;
		}
		if (node.Left.IsBlack())
		{
			return node.Right.IsBlack();
		}
		return false;
	}
}
public class TreeNode<T> : IEnumerable<TreeNode<T>>, IEnumerable where T : ISearchTreePayload
{
	public const int LEFT = 0;

	public const int RIGHT = 1;

	private TreeNode<T>[] children = new TreeNode<T>[2];

	public T Payload { get; private set; }

	public TreeColor Color { get; private set; }

	public int BlackCount => ((Left != null) ? Left.BlackCount : 0) + ((Color == TreeColor.Black) ? 1 : 0);

	public TreeNode<T> Left
	{
		get
		{
			return children[0];
		}
		set
		{
			children[0] = value;
		}
	}

	public TreeNode<T> Right
	{
		get
		{
			return children[1];
		}
		set
		{
			children[1] = value;
		}
	}

	public TreeNode(T value)
	{
		Payload = value;
	}

	public override string ToString()
	{
		string result = Payload.ToString();
		if (Color == TreeColor.Red)
		{
			return "(" + result + ")";
		}
		return result;
	}

	/// <summary>
	/// Checks to make sure that this red-black subtree obeys the no-double-red rule and the black-height-match rule.
	/// </summary>
	[Conditional("DEBUG")]
	public void Verify()
	{
		VerifyHelper();
	}

	private int VerifyHelper()
	{
		int leftCount = ((children[0] != null) ? Left.VerifyHelper() : 0);
		if (Right != null)
		{
			Right.VerifyHelper();
		}
		if (Color == TreeColor.Black)
		{
			return leftCount + 1;
		}
		return leftCount;
	}

	public bool BlackWithRedChild(int direction)
	{
		if (this.IsBlack())
		{
			return !children[direction].IsBlack();
		}
		return false;
	}

	public IEnumerable<T> EnumerateFrom(int start)
	{
		if (start > Payload.Start && Left != null)
		{
			foreach (T item in Left.EnumerateFrom(start))
			{
				yield return item;
			}
		}
		if (start == Payload.Start)
		{
			yield return Payload;
		}
		if (Right == null)
		{
			yield break;
		}
		foreach (T item2 in Right.EnumerateFrom(start))
		{
			yield return item2;
		}
	}

	/// <summary>
	/// Only do tree-balancing if the current node is red.
	/// Returns true if the higher level should perform balancing.
	/// </summary>
	public static AddType Add(ref TreeNode<T> node, T element)
	{
		TreeNode<T> insert = TreeNode.From(element);
		return Add(ref node, insert);
	}

	public static AddType Add(ref TreeNode<T> node, TreeNode<T> insert, bool balance = true)
	{
		int start = insert.Payload.Start;
		if (node == null || node.Payload.Start == start)
		{
			if (balance)
			{
				insert.Color = node?.Color ?? TreeColor.Red;
			}
			AddType addType = (balance ? AddType.Insert : AddType.Balanced);
			if (node != null)
			{
				addType = AddType.ReplaceExisting;
			}
			insert.Left = node?.Left;
			insert.Right = node?.Right;
			node = insert;
			return addType;
		}
		if (start < node.Payload.Start)
		{
			return AddChild(ref node, insert, 0, balance);
		}
		if (node.Payload.Start < start)
		{
			return AddChild(ref node, insert, 1, balance);
		}
		throw new NotImplementedException();
	}

	private static AddType AddChild(ref TreeNode<T> parent, TreeNode<T> insert, int direction, bool balance)
	{
		int other = 1 - direction;
		AddType addMethod = Add(ref parent.children[direction], insert, balance);
		switch (addMethod)
		{
		case AddType.ReplaceExisting:
			return addMethod;
		case AddType.Insert:
			return (AddType)direction;
		default:
		{
			TreeNode<T> treeNode = parent.children[direction];
			TreeNode<T> obj = parent.children[other];
			TreeNode<T> node = treeNode;
			TreeNode<T> sibling = obj;
			if (addMethod != AddType.Balanced)
			{
				if (node.RecolorIfSelfAndSiblingAreRed(sibling, parent))
				{
					return AddType.Insert;
				}
				if (addMethod == (AddType)other && !node.IsBlack() && sibling.IsBlack())
				{
					TreeNode.Rotate(ref parent.children[direction], direction);
					node = parent.children[direction];
				}
				node.RotateIfSelfRedWithBlackSibling(sibling, ref parent, other);
			}
			return AddType.Balanced;
		}
		}
	}

	public static RemoveType Remove(ref TreeNode<T> node, int key)
	{
		if (node == null)
		{
			return RemoveType.NoRemoval;
		}
		if (key == node.Payload.Start)
		{
			if (node.Right != null)
			{
				TreeNode<T> treeNode = node.Right.First();
				TreeNode<T> treeNode2 = node;
				TreeNode<T> treeNode3 = treeNode;
				T payload = treeNode.Payload;
				T payload2 = node.Payload;
				T val = (treeNode2.Payload = payload);
				val = (treeNode3.Payload = payload2);
				return RemoveChild(ref node, key, 1);
			}
			if (node.Left != null)
			{
				TreeNode<T> left = node.Left;
				TreeNode<T> treeNode3 = node;
				TreeNode<T> treeNode2 = left;
				T payload2 = left.Payload;
				T payload = node.Payload;
				T val = (treeNode3.Payload = payload2);
				val = (treeNode2.Payload = payload);
				return RemoveChild(ref node, key, 0);
			}
			TreeColor color = node.Color;
			node = null;
			if (color != TreeColor.Red)
			{
				return RemoveType.DecreaseBlackCount;
			}
			return RemoveType.Balanced;
		}
		if (node.Payload.Start < key)
		{
			return RemoveChild(ref node, key, 1);
		}
		return RemoveChild(ref node, key, 0);
	}

	private static RemoveType RemoveChild(ref TreeNode<T> node, int key, int direction)
	{
		int other = 1 - direction;
		RemoveType result = Remove(ref node.children[direction], key);
		if (result == RemoveType.NoRemoval)
		{
			return result;
		}
		if (node.Color == TreeColor.Black && !node.children[other].IsBlack() && result == RemoveType.DecreaseBlackCount)
		{
			TreeNode.Rotate(ref node, direction);
			node.Recolor();
			node.children[direction].Recolor();
			IncreaseBlackCount(ref node.children[direction], direction);
			return RemoveType.Balanced;
		}
		if (node.Color == TreeColor.Black && result == RemoveType.DecreaseBlackCount && node.children[other].BlackWithBlackChildren())
		{
			node.children[other].Recolor();
			return RemoveType.DecreaseBlackCount;
		}
		if (node.Color == TreeColor.Red && result == RemoveType.DecreaseBlackCount && node.children[other].IsBlack() && node.children[direction].IsBlack())
		{
			IncreaseBlackCount(ref node, direction);
			return RemoveType.Balanced;
		}
		if (node.Color == TreeColor.Black && result == RemoveType.DecreaseBlackCount && node.children[other].BlackWithRedChild(other))
		{
			TreeNode.Rotate(ref node, direction);
			node.children[other].Recolor();
			return RemoveType.Balanced;
		}
		if (node.Color == TreeColor.Black && result == RemoveType.DecreaseBlackCount && node.children[other].BlackWithRedChild(direction))
		{
			TreeNode.Rotate(ref node.children[other], other);
			node.children[other].children[other].Recolor();
			node.children[other].Recolor();
			TreeNode.Rotate(ref node, direction);
			node.children[other].Recolor();
			return RemoveType.Balanced;
		}
		return RemoveType.Balanced;
	}

	private static void IncreaseBlackCount(ref TreeNode<T> node, int direction)
	{
		if (node.Color == TreeColor.Red && node.children[1 - direction].BlackWithRedChild(direction))
		{
			TreeNode.Rotate(ref node.children[1 - direction], 1 - direction);
			node.children[1 - direction].Recolor();
			node.children[1 - direction].children[1 - direction].Recolor();
		}
		if (node.Color == TreeColor.Red && node.Left.IsBlack() && node.Right.IsBlack())
		{
			node.Recolor();
			node.children[1 - direction].Recolor();
		}
		if (node.children[1 - direction].children.Any((TreeNode<T> child) => !child.IsBlack()))
		{
			TreeNode.Rotate(ref node, direction);
			node.children[direction].Recolor();
			node.Recolor();
		}
	}

	public void Recolor()
	{
		Color = ((Color == TreeColor.Red) ? TreeColor.Black : TreeColor.Red);
	}

	public IEnumerator<TreeNode<T>> GetEnumerator()
	{
		if (Left != null)
		{
			foreach (TreeNode<T> item in Left)
			{
				yield return item;
			}
		}
		yield return this;
		if (Right == null)
		{
			yield break;
		}
		foreach (TreeNode<T> item2 in Right)
		{
			yield return item2;
		}
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	private bool RecolorIfSelfAndSiblingAreRed(TreeNode<T> sibling, TreeNode<T> parent)
	{
		if (!this.IsBlack() && !sibling.IsBlack())
		{
			parent.Recolor();
			Recolor();
			sibling.Recolor();
			return true;
		}
		return false;
	}

	private void RotateIfSelfRedWithBlackSibling(TreeNode<T> sibling, ref TreeNode<T> parent, int rotateDirection)
	{
		if (parent != null && sibling.IsBlack() && !this.IsBlack())
		{
			TreeNode.Rotate(ref parent, rotateDirection);
			parent.children[rotateDirection].Recolor();
			parent.Recolor();
		}
	}
}
