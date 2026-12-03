using System;
using System.Threading.Tasks;

namespace HavenSoft.HexManiac.Core.Models;

public interface IWorkDispatcher
{
	/// <summary>
	/// Pauses until the UI render thread has had a chance to complete rendering.
	/// Continued work will be done on a background thread.
	/// Without this, further property notifications to the UI may cause UI studdering or freezing.
	/// </summary>
	Task WaitForRenderingAsync();

	void BlockOnUIWork(Action action);

	/// <summary>
	/// If there's a long-running task, you can use this to break it up into chunks.
	/// This work will be run at a low priority next time the main thread is available.
	/// </summary>
	Task DispatchWork(Action action);

	/// <summary>
	/// This work will be run an a background thread. Don't do UI stuff in here!
	/// </summary>
	/// <param name="action"></param>
	Task RunBackgroundWork(Action action);

	IDelayWorkTimer CreateDelayTimer();
}
