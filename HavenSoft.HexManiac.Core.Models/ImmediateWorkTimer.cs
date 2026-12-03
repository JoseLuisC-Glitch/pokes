using System;

namespace HavenSoft.HexManiac.Core.Models;

public class ImmediateWorkTimer : IDelayWorkTimer
{
	public bool HasScheduledWork => false;

	public DelayWorkResult DelayCall(TimeSpan delay, Action action)
	{
		action();
		return DelayWorkResult.WorkScheduled;
	}

	public void Reset()
	{
	}
}
