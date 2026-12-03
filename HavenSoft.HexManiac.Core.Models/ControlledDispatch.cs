using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HavenSoft.HexManiac.Core.Models;

public class ControlledDispatch : IWorkDispatcher
{
	private record Dispatch(Action Action, CancellationTokenSource CancellationSource);

	private readonly List<Dispatch> workloads = new List<Dispatch>();

	public Task WaitForRenderingAsync { get; set; } = Task.CompletedTask;

	public int WorkloadCount => workloads.Count;

	public event EventHandler<ImmediateWorkTimer> DelayTimerRequested;

	Task IWorkDispatcher.WaitForRenderingAsync()
	{
		return WaitForRenderingAsync;
	}

	public void BlockOnUIWork(Action action)
	{
		action();
	}

	public Task DispatchWork(Action action)
	{
		CancellationTokenSource source = new CancellationTokenSource();
		workloads.Add(new Dispatch(action, source));
		return Task.Delay(-1, source.Token);
	}

	public Task RunBackgroundWork(Action action)
	{
		return DispatchWork(action);
	}

	public void RunWorkloadAndContinuations(int index)
	{
		Dispatch dispatch = workloads[index];
		workloads.RemoveAt(index);
		dispatch.Action?.Invoke();
		dispatch.CancellationSource.Cancel();
	}

	public void RunAllWorkloads()
	{
		while (workloads.Count > 0)
		{
			RunWorkloadAndContinuations(0);
		}
	}

	public IDelayWorkTimer CreateDelayTimer()
	{
		ImmediateWorkTimer timer = new ImmediateWorkTimer();
		DelayTimerRequested?.Invoke(this, timer);
		return timer;
	}
}
