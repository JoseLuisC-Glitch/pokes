using System;

namespace HavenSoft.HexManiac.Core.Models;

public class ManualWorkTimer : IDelayWorkTimer
{
	private Action? work;

	public bool HasScheduledWork => work != null;

	public DelayWorkResult DelayCall(TimeSpan delay, Action action)
	{
		bool result = work != null;
		work = action;
		return result ? DelayWorkResult.WorkScheduledAndPreviousWorkCleared : DelayWorkResult.WorkScheduled;
	}

	public void Reset()
	{
		work = null;
	}

	public void RunWork()
	{
		work?.Invoke();
		work = null;
	}
}
