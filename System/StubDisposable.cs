namespace System;

public class StubDisposable : IDisposable
{
	public Action Dispose { get; set; }

	void IDisposable.Dispose()
	{
		if (Dispose != null)
		{
			Dispose();
		}
	}
}
