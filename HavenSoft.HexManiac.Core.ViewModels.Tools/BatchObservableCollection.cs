using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class BatchObservableCollection<T> : IList<T>, ICollection<T>, IEnumerable<T>, IEnumerable, INotifyCollectionChanged
{
	private readonly List<T> content = new List<T>();

	private int batchCount;

	public T this[int index]
	{
		get
		{
			return content[index];
		}
		set
		{
			T old = content[index];
			content[index] = value;
			if (batchCount == 0)
			{
				RaiseMemberChanged(index, value, old);
			}
		}
	}

	public int Count => content.Count;

	public bool IsReadOnly => false;

	public event NotifyCollectionChangedEventHandler? CollectionChanged;

	public IDisposable CreateBatch()
	{
		batchCount++;
		return new StubDisposable
		{
			Dispose = () =>
			{
				batchCount--;
				if (batchCount == 0)
				{
					RaiseReset();
				}
			}
		};
	}

	/// <summary>
	/// Creates a batch change operation that doesn't notify upon completion.
	/// Any batches wrapped within this batch won't notify.
	/// </summary>
	public IDisposable CreateSilentBatch()
	{
		batchCount++;
		return new StubDisposable
		{
			Dispose = () =>
			{
				batchCount--;
			}
		};
	}

	private void RaiseMemberChanged(int index, T newValue, T oldValue)
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, newValue, oldValue, index));
	}

	private void RaiseMemberInsert(int index, T item)
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item, index));
	}

	private void RaiseMemberAdd(T item)
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item));
	}

	private void RaiseMemberRemove(T item)
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, item));
	}

	private void RaiseMemberRemove(int index, T item)
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, item, index));
	}

	private void RaiseReset()
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}

	public void Add(T item)
	{
		content.Add(item);
		if (batchCount == 0)
		{
			RaiseMemberAdd(item);
		}
	}

	public void Clear()
	{
		content.Clear();
		if (batchCount == 0)
		{
			RaiseReset();
		}
	}

	public bool Contains(T item)
	{
		return content.Contains(item);
	}

	public void CopyTo(T[] array, int arrayIndex)
	{
		content.CopyTo(array, arrayIndex);
	}

	public IEnumerator<T> GetEnumerator()
	{
		return content.GetEnumerator();
	}

	public int IndexOf(T item)
	{
		return content.IndexOf(item);
	}

	public void Insert(int index, T item)
	{
		content.Insert(index, item);
		if (batchCount == 0)
		{
			RaiseMemberInsert(index, item);
		}
	}

	public bool Remove(T item)
	{
		bool result = content.Remove(item);
		if ((batchCount == 0) & result)
		{
			RaiseMemberRemove(item);
		}
		return result;
	}

	public void RemoveAt(int index)
	{
		T item = content[index];
		content.RemoveAt(index);
		if (batchCount == 0)
		{
			RaiseMemberRemove(index, item);
		}
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return content.GetEnumerator();
	}
}
