using System;
using System.Collections.Generic;
using HavenSoft.AutoImplement.Delegation;

namespace HavenSoft.HexManiac.Core.Models;

public class StubFileSystem : IFileSystem
{
	public delegate bool TryLoadIndexedImageDelegate(ref string fileName, out int[,] image, out IReadOnlyList<short> palette);

	public TryLoadIndexedImageDelegate TryLoadIndexImage;

	public PropertyImplementation<string> CopyText = new PropertyImplementation<string>();

	public PropertyImplementation<(short[], int)> CopyImage = new PropertyImplementation<(short[], int)>();

	public Func<string, string, string[], string> RequestNewName { get; set; }

	public Func<string, string[], LoadedFile> OpenFile { get; set; }

	public Func<string, string[], IReadOnlyList<LoadedFile>> OpenFiles { get; set; }

	public Func<string> OpenFolder { get; set; }

	public Func<string, bool> Exists { get; set; }

	public Action<string, string> LaunchProcess { get; set; }

	public Func<string, LoadedFile> LoadFile { get; set; }

	public Action<string, Action<IFileSystem>> AddListenerToFile { get; set; }

	public Action<string, Action<IFileSystem>> RemoveListenerForFile { get; set; }

	public Func<LoadedFile, bool> Save { get; set; }

	public Func<string, string[], bool> SaveMetadata { get; set; }

	public Func<LoadedFile, bool?> TrySavePrompt { get; set; }

	public Func<string, string[]> MetadataFor { get; set; }

	public Func<string, (short[], int)> LoadImage { get; set; }

	public Action<short[], int, string> SaveImage { get; set; }

	public Action<int[,], IReadOnlyList<short>, string> SaveIndexedImage { get; set; }

	public Func<string, string, IReadOnlyList<IReadOnlyList<object>>, VisualOption[], int> ShowOptions { get; set; }

	public Func<string, string, string> RequestText { get; set; }

	public Func<string, bool, ProcessModel[], bool?> ShowCustomMessageBox { get; set; }

	string IFileSystem.CopyText
	{
		get
		{
			return CopyText.get();
		}
		set
		{
			CopyText.set(value);
		}
	}

	(short[], int) IFileSystem.CopyImage
	{
		get
		{
			return CopyImage.get();
		}
		set
		{
			CopyImage.set(value);
		}
	}

	string IFileSystem.RequestNewName(string currentName, string extensionDescription, string[] extensionOptions)
	{
		if (RequestNewName != null)
		{
			return RequestNewName(currentName, extensionDescription, extensionOptions);
		}
		return null;
	}

	LoadedFile IFileSystem.OpenFile(string extensionDescription, string[] extensionOptions)
	{
		if (OpenFile != null)
		{
			return OpenFile(extensionDescription, extensionOptions);
		}
		return null;
	}

	IReadOnlyList<LoadedFile> IFileSystem.OpenFiles(string extensionDescription, string[] extensionOptions)
	{
		if (OpenFiles != null)
		{
			return OpenFiles(extensionDescription, extensionOptions);
		}
		LoadedFile file = ((IFileSystem)this).OpenFile(extensionDescription, extensionOptions);
		if (file != null)
		{
			return new LoadedFile[1] { file };
		}
		return new LoadedFile[0];
	}

	string IFileSystem.OpenFolder()
	{
		return OpenFolder?.Invoke() ?? null;
	}

	bool IFileSystem.Exists(string file)
	{
		if (Exists != null)
		{
			return Exists(file);
		}
		return false;
	}

	void IFileSystem.LaunchProcess(string file, string arguments = null)
	{
		if (LaunchProcess != null)
		{
			LaunchProcess(file, arguments);
		}
	}

	LoadedFile IFileSystem.LoadFile(string fileName)
	{
		if (LoadFile != null)
		{
			return LoadFile(fileName);
		}
		return null;
	}

	void IFileSystem.AddListenerToFile(string fileName, Action<IFileSystem> listener)
	{
		if (AddListenerToFile != null)
		{
			AddListenerToFile(fileName, listener);
		}
	}

	void IFileSystem.RemoveListenerForFile(string fileName, Action<IFileSystem> listener)
	{
		if (RemoveListenerForFile != null)
		{
			RemoveListenerForFile(fileName, listener);
		}
	}

	bool IFileSystem.Save(LoadedFile file)
	{
		if (Save != null)
		{
			return Save(file);
		}
		return false;
	}

	bool IFileSystem.SaveMetadata(string originalFileName, string[] metadata)
	{
		if (SaveMetadata != null)
		{
			return SaveMetadata(originalFileName, metadata);
		}
		return false;
	}

	bool? IFileSystem.TrySavePrompt(LoadedFile file)
	{
		if (TrySavePrompt != null)
		{
			return TrySavePrompt(file);
		}
		return null;
	}

	string[] IFileSystem.MetadataFor(string fileName)
	{
		if (MetadataFor != null)
		{
			return MetadataFor(fileName);
		}
		return null;
	}

	(short[], int) IFileSystem.LoadImage(string fileName)
	{
		if (LoadImage != null)
		{
			return LoadImage(fileName);
		}
		return default;
	}

	void IFileSystem.SaveImage(short[] image, int width, string fileName = null)
	{
		if (SaveImage != null)
		{
			SaveImage(image, width, fileName);
		}
	}

	void IFileSystem.SaveImage(int[,] image, IReadOnlyList<short> palette, string fileName)
	{
		SaveIndexedImage?.Invoke(image, palette, fileName);
	}

	int IFileSystem.ShowOptions(string title, string prompt, IReadOnlyList<IReadOnlyList<object>> additionalDetails, VisualOption[] options)
	{
		if (ShowOptions != null)
		{
			return ShowOptions(title, prompt, additionalDetails, options);
		}
		return 0;
	}

	string IFileSystem.RequestText(string title, string prompt)
	{
		if (RequestText != null)
		{
			return RequestText(title, prompt);
		}
		return null;
	}

	bool? IFileSystem.ShowCustomMessageBox(string message, bool showYesNoCancel, ProcessModel[] links)
	{
		if (ShowCustomMessageBox != null)
		{
			return ShowCustomMessageBox(message, showYesNoCancel, links);
		}
		return null;
	}

	bool IFileSystem.TryLoadIndexedImage(ref string fileName, out int[,] image, out IReadOnlyList<short> palette)
	{
		image = null;
		palette = null;
		if (TryLoadIndexImage == null)
		{
			return false;
		}
		return TryLoadIndexImage(ref fileName, out image, out palette);
	}
}
