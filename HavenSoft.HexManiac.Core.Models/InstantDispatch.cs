using System;
using System.Threading.Tasks;

namespace HavenSoft.HexManiac.Core.Models;

public class InstantDispatch : IWorkDispatcher
{
	public static IWorkDispatcher Instance { get; } = new InstantDispatch();

	public Task WaitForRenderingAsync()
	{
		return Task.CompletedTask;
	}

	public void BlockOnUIWork(Action action)
	{
		action();
	}

	public Task DispatchWork(Action action)
	{
		action?.Invoke();
		return Task.CompletedTask;
	}

	public Task RunBackgroundWork(Action action)
	{
		return DispatchWork(action);
	}

	public IDelayWorkTimer CreateDelayTimer()
	{
		return new ImmediateWorkTimer();
	}
}
