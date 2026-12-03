using System;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IChangeToken
{
	bool HasDataChange { get; }

	bool HasAnyChange { get; }

	event EventHandler OnNewChange;
}
