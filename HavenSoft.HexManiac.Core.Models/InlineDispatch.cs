using System;
using System.Runtime.CompilerServices;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Adapter so that await operations cause a work split, so that the UI can take a break to update.
/// </summary>
public class InlineDispatch : INotifyCompletion
{
	private readonly IWorkDispatcher dispatcher;

	public bool IsCompleted => false;

	public InlineDispatch(IWorkDispatcher dispatcher)
	{
		this.dispatcher = dispatcher;
	}

	public InlineDispatch GetAwaiter()
	{
		return this;
	}

	public void OnCompleted(Action continuation)
	{
		dispatcher.DispatchWork(continuation);
	}

	public void GetResult()
	{
	}
}
