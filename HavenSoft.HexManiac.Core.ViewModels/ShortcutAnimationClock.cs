using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The one clock that plays the animated shortcut buttons of the Goto dialog (the Pokemon button, the Anim Tiles flower).
/// The editor owns it and points it at the Goto dialog of the selected tab (<see cref="M:HavenSoft.HexManiac.Core.ViewModels.ShortcutAnimationClock.Attach(HavenSoft.HexManiac.Core.ViewModels.GotoControlViewModel)" />).
///
/// It runs only while somebody can see the buttons move: the dialog is shown, the window is the active window, and the dialog has an animated button.
/// When any of that stops being true it stops completely: no timer is waiting, nothing is redrawn, nothing is scheduled.
/// It does not tick at a fixed rate either: it sleeps until the next frame of any button is due, so a button that holds a picture for 3 seconds costs one wake-up in 3 seconds.
/// A wake-up changes the picture of the buttons whose frame changed and allocates nothing in this class.
///
/// The clock keeps only the Goto dialog of the selected tab. Attaching another one (every tab change makes a new dialog) lets go of the old one,
/// so the clock never keeps the dialogs (and the pictures) of closed tabs alive.
/// </summary>
public class ShortcutAnimationClock
{
	/// <summary>Whatever a button asks for, the clock doesn't wake up more often than this (a timer can't do better than about 15ms anyway).</summary>
	public const int MinimumDelayMilliseconds = 10;

	private readonly IDelayWorkTimer timerA;

	private readonly IDelayWorkTimer timerB;

	private readonly Action wakeA;

	private readonly Action wakeB;

	private readonly Func<long> millisecondsNow;

	private GotoControlViewModel target;

	private IDelayWorkTimer executing;

	private bool windowActive = true;

	private bool running;

	private bool arming;

	private long startedAt;

	/// <summary>True while the buttons are being played (a wake-up is waiting, or, with a dispatcher that runs timers at once, would be).</summary>
	public bool IsRunning => running;

	/// <summary>The Goto dialog being played, or null.</summary>
	public GotoControlViewModel Target => target;

	/// <summary>False while the window is not the active window (another program is in front, or the window is minimized): the buttons stand still then. Starts true.</summary>
	public bool WindowActive
	{
		get
		{
			return windowActive;
		}
		set
		{
			if (windowActive != value)
			{
				windowActive = value;
				Evaluate();
			}
		}
	}

	/// <param name="dispatcher">Gives the timers. The editor passes its own dispatcher.</param>
	/// <param name="millisecondsNow">The time source (milliseconds that only grow). The default is the system's. Tests pass a fake one.</param>
	public ShortcutAnimationClock(IWorkDispatcher dispatcher, Func<long> millisecondsNow = null)
	{
		if (dispatcher == null)
		{
			dispatcher = InstantDispatch.Instance;
		}
		this.millisecondsNow = millisecondsNow ?? ((Func<long>)(() => Environment.TickCount64));
		timerA = dispatcher.CreateDelayTimer();
		timerB = dispatcher.CreateDelayTimer();
		wakeA = () =>
		{
			Wake(timerA);
		};
		wakeB = () =>
		{
			Wake(timerB);
		};
	}

	/// <summary>Play the buttons of this Goto dialog (null: none). The previous dialog is let go of and stops moving.</summary>
	public void Attach(GotoControlViewModel dialog)
	{
		if (target != dialog)
		{
			if (target != null)
			{
				target.PropertyChanged -= TargetPropertyChanged;
				target.ShortcutAnimationsChanged -= TargetAnimationsChanged;
			}
			Stop();
			target = dialog;
			if (target != null)
			{
				target.PropertyChanged += TargetPropertyChanged;
				target.ShortcutAnimationsChanged += TargetAnimationsChanged;
			}
		}
		Evaluate();
	}

	private void TargetPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "ControlVisible" || e.PropertyName == "Shortcuts")
		{
			Evaluate();
		}
	}

	private void TargetAnimationsChanged(object sender, EventArgs e)
	{
		Evaluate();
	}

	/// <summary>Start or stop, depending on whether anybody can see an animated button right now.</summary>
	private void Evaluate()
	{
		try
		{
			if (target == null || !windowActive || !target.ControlVisible)
			{
				Stop();
				return;
			}
			bool anyAnimated = false;
			ObservableCollection<GotoShortcutViewModel> shortcuts = target.Shortcuts;
			for (int i = 0; i < shortcuts.Count; i++)
			{
				anyAnimated |= shortcuts[i].PrepareAnimation();
			}
			if (!anyAnimated)
			{
				Stop();
				return;
			}
			if (!running)
			{
				running = true;
				startedAt = millisecondsNow();
			}
			Tick();
		}
		catch (Exception)
		{
			Stop();
		}
	}

	private void Stop()
	{
		running = false;
		timerA.Reset();
		timerB.Reset();
	}

	private void Wake(IDelayWorkTimer timer)
	{
		if (arming)
		{
			return;
		}
		executing = timer;
		try
		{
			Tick();
		}
		finally
		{
			executing = null;
		}
	}

	/// <summary>
	/// Show the frame of every animated button that belongs to now, then wait until the earliest next change. The timer calls this; tests can call it too.
	/// </summary>
	public void Tick()
	{
		if (!running || target == null)
		{
			return;
		}
		try
		{
			long elapsed = millisecondsNow() - startedAt;
			long next = long.MaxValue;
			ObservableCollection<GotoShortcutViewModel> shortcuts = target.Shortcuts;
			for (int i = 0; i < shortcuts.Count; i++)
			{
				GotoShortcutViewModel shortcut = shortcuts[i];
				if (shortcut.IsAnimated)
				{
					shortcut.ShowFrameAt(elapsed, out var until);
					if (until < next)
					{
						next = until;
					}
				}
			}
			if (next == long.MaxValue)
			{
				Stop();
			}
			else
			{
				Wait(next);
			}
		}
		catch (Exception)
		{
			Stop();
		}
	}

	private void Wait(long milliseconds)
	{
		int delay = (int)Math.Min(2147483647L, Math.Max(10L, milliseconds));
		IDelayWorkTimer timer = ((executing == timerA) ? timerB : timerA);
		((timer == timerA) ? timerB : timerA).Reset();
		arming = true;
		try
		{
			timer.DelayCall(TimeSpan.FromMilliseconds(delay), (timer == timerA) ? wakeA : wakeB);
		}
		finally
		{
			arming = false;
		}
	}
}
