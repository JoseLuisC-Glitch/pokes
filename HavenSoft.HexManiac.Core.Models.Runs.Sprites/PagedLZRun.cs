using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public abstract class PagedLZRun : LZRun
{
	public abstract int Pages { get; }

	protected abstract int UncompressedPageLength { get; }

	public PagedLZRun(IDataModel data, int start, bool allowLengthErrors = false, SortedSpan<int> sources = null)
		: base(data, start, allowLengthErrors, sources)
	{
	}

	public PagedLZRun AppendPage(ModelDelta token)
	{
		byte[] data = LZRun.Decompress(Model, Start);
		int lastPage = Pages - 1;
		int pageLength = UncompressedPageLength;
		byte[] newData = new byte[data.Length + pageLength];
		Array.Copy(data, newData, data.Length);
		Array.Copy(data, lastPage * pageLength, newData, data.Length, pageLength);
		IReadOnlyList<byte> newModelData = LZRun.Compress(newData, 0, newData.Length);
		PagedLZRun newRun = Model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(Model, newRun.Start + i, newModelData[i]);
		}
		newRun = (PagedLZRun)newRun.Duplicate(newRun.Start, newRun.PointerSources);
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	public PagedLZRun DeletePage(int page, ModelDelta token)
	{
		byte[] array = LZRun.Decompress(Model, Start);
		int pageLength = UncompressedPageLength;
		byte[] newData = new byte[array.Length - pageLength];
		Array.Copy(array, newData, page * pageLength);
		Array.Copy(array, (page + 1) * pageLength, newData, page * pageLength, (Pages - page - 1) * pageLength);
		IReadOnlyList<byte> newModelData = LZRun.Compress(newData, 0, newData.Length);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(Model, Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(Model, Start + j, byte.MaxValue);
		}
		PagedLZRun newRun = (PagedLZRun)Duplicate(Start, PointerSources);
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}
}
