using System;
using System.Collections;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// A thread-safe, size-limited list of log messages.
/// Messages can be logged from background work (such as model loading) while the UI reads them.
/// </summary>
public class LogMessageCollection : IEnumerable<string>, IEnumerable
{
	private readonly Queue<string> messages = new Queue<string>();

	private readonly int capacity;

	private int version;

	public int Count
	{
		get
		{
			lock (messages)
			{
				return messages.Count;
			}
		}
	}

	/// <summary>
	/// Changes every time a message is added.
	/// </summary>
	public int Version
	{
		get
		{
			lock (messages)
			{
				return version;
			}
		}
	}

	public LogMessageCollection(int capacity)
	{
		this.capacity = Math.Max(1, capacity);
	}

	public void Add(string message)
	{
		lock (messages)
		{
			messages.Enqueue(message ?? string.Empty);
			while (messages.Count > capacity)
			{
				messages.Dequeue();
			}
			version++;
		}
	}

	public void AddRange(IEnumerable<string> newMessages)
	{
		if (newMessages == null)
		{
			return;
		}
		foreach (string message in newMessages)
		{
			Add(message);
		}
	}

	public IReadOnlyList<string> Snapshot()
	{
		lock (messages)
		{
			return messages.ToArray();
		}
	}

	public IEnumerator<string> GetEnumerator()
	{
		return Snapshot().GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
