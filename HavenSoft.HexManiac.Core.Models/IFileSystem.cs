using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

public interface IFileSystem
{
	string CopyText { get; set; }

	(short[] image, int width) CopyImage { get; set; }

	/// <summary>
	/// Have the filesystem ask the user for a new name for a file.
	/// If no extensionOptions are provided, the user may specify any extension.
	/// Otherwise, the returned name will end with one of the extensionOptions.
	/// </summary>
	/// <param name="currentName">
	/// The current name of the file, which may be either relative or absolute, including extension.
	/// This parameter may be empty, but not null.
	/// </param>
	/// <param name="extensionOptions">
	/// A set of extensions, such as 'txt', 'gba', or 'png'. Should not start with a dot.
	/// The set may be empty, but not null.
	/// </param>
	/// <returns>
	/// The new name if provided, or null if the operation was canceled by the user.
	/// </returns>
	string RequestNewName(string currentName, string extensionDescription = null, params string[] extensionOptions);

	/// <summary>
	/// Have the filesystem ask the user for an existing file.
	/// If no extensionOptions are provided, the user may specify any existing file.
	/// </summary>
	/// <param name="extensionOptions">
	/// A set of extensions, such as 'txt', 'gba', or 'png'. Should not start with a dot.
	/// The set may be empty, but not null.
	/// </param>
	/// <returns>
	/// If the user chooses a file, that file is loaded and returned.
	/// If the user cancels or selects an unreadable file, returns null.
	/// </returns>
	LoadedFile OpenFile(string extensionDescription = null, params string[] extensionOptions);

	/// <summary>
	/// Have the filesystem ask the user for one or more existing files (the dialog allows selecting several at once).
	/// The default implementation asks for a single file, so a file system that can't select several files keeps working.
	/// </summary>
	/// <returns>
	/// The files the user chose, loaded, in the order the dialog gave them. An empty list if the user cancels or selects only unreadable files.
	/// </returns>
	IReadOnlyList<LoadedFile> OpenFiles(string extensionDescription = null, params string[] extensionOptions)
	{
		LoadedFile file = OpenFile(extensionDescription, extensionOptions);
		if (file != null)
		{
			return new LoadedFile[1] { file };
		}
		return Array.Empty<LoadedFile>();
	}

	string OpenFolder();

	/// <returns>true if the file can be loaded</returns>
	bool Exists(string file);

	void LaunchProcess(string file, string arguments = null);

	/// <summary>
	/// Have the filesystem open a specific file.
	/// </summary>
	/// <returns>
	/// If the file exists, it is loaded and returned.
	/// If it doesn't exist, returns null.
	/// </returns>
	LoadedFile LoadFile(string fileName);

	/// <summary>
	/// When a file changes, the filesystem will call all listeners for that file.
	/// </summary>
	void AddListenerToFile(string fileName, Action<IFileSystem> listener);

	void RemoveListenerForFile(string fileName, Action<IFileSystem> listener);

	/// <summary>
	/// Saves the file without prompting the user for permission.
	/// </summary>
	/// <returns>
	/// true if it was possible to save, false if there was an error.
	/// In the case of false, the file system would have already dealt with the error.
	/// The return value is just so the program can know if it was written or not.
	/// </returns>
	bool Save(LoadedFile file);

	bool SaveMetadata(string originalFileName, string[] metadata);

	/// <summary>
	/// should prompt the user if they want to save and then save
	/// </summary>
	/// <returns>
	/// true if the user wanted to save the file and it was written successfully
	/// false if the user decided not to save the file
	/// null if there was any error or if the operation was canceled by the user.
	/// the FileSystem object will handle the error and potentially notify the user,
	/// the result is only so the program can know if it was written or not.
	/// </returns>
	bool? TrySavePrompt(LoadedFile file);

	/// <summary>
	/// Look for a metadata object that matches a filename.
	/// Return null if no metadata is found.
	/// </summary>
	string[] MetadataFor(string fileName);

	/// <summary>
	/// Show the user a dialog so they can select an image.
	/// Load the image into a 16bit (5r5g5b) array.
	/// </summary>
	(short[] image, int width) LoadImage(string fileName = null);

	/// <summary>
	/// Tries to load an indexed image.
	/// If the image isn't indexed or the file doesn't exist, returns false.
	/// </summary>
	/// <param name="fileName">
	/// If null, show the user a dialog so they can select an image.
	/// In that case, the chosen filename will be stored in this parameter even if the load fails.
	/// If the user cancels, the function will return false and the fileName will still be null.
	/// </param>
	/// <param name="image">Resulting indexes into the palette.</param>
	/// <param name="palette">Resulting 16bit palette, in 5r5g5b. </param>
	/// <returns></returns>
	bool TryLoadIndexedImage(ref string fileName, out int[,] image, out IReadOnlyList<short> palette);

	/// <summary>
	/// Show the user a dialog so they can create a file.
	/// Save this 16bit (5r5g5b) array into that file.
	/// </summary>
	void SaveImage(short[] image, int width, string fileName = null);

	/// <summary>
	/// Shows the user a dialog so they can create a file.
	/// Saves an indexed image with no more than 16 colors.
	/// </summary>
	void SaveImage(int[,] image, IReadOnlyList<short> palette, string fileName = null);

	int ShowOptions(string title, string prompt, IReadOnlyList<IReadOnlyList<object>> additionalDetails, params VisualOption[] options);

	string RequestText(string title, string prompt);

	bool? ShowCustomMessageBox(string message, bool showYesNoCancel = true, params ProcessModel[] links);
}
