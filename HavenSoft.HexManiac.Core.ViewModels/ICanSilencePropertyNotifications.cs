using System;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Represents a superset of property notifiers
/// with functionality to temporarily turn notifications off.
/// This makes them less noisy in situations where a massive number of notifications are happening.
/// </summary>
public interface ICanSilencePropertyNotifications : INotifyPropertyChanged
{
	IDisposable SilencePropertyNotifications();
}
