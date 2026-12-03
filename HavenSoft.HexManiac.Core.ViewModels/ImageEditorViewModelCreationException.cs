using System;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class ImageEditorViewModelCreationException : Exception
{
	public ImageEditorViewModelCreationException(string message)
		: base(message)
	{
	}
}
