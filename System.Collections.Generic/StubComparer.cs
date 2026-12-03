namespace System.Collections.Generic;

public class StubComparer<T> : IComparer<T>
{
	public Func<T, T, int> Compare { get; set; }

	int IComparer<T>.Compare(T x, T y)
	{
		if (Compare != null)
		{
			return Compare(x, y);
		}
		return 0;
	}
}
