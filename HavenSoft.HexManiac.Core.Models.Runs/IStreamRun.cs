using System.Collections.Generic;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// A run representing a stream.
/// Streams usually are variable length, and end with some sort of 'end' token.
/// We want to be able to stringify streams, so we can use them with the tools.
/// </summary>
public interface IStreamRun : IFormattedRun, ISearchTreePayload
{
	IReadOnlyList<IPixelViewModel> Visualizations { get; }

	ITextPreProcessor PreFormatter { get; }

	/// <summary>
	/// Should not change the data, only creates a string representation of that data.
	/// </summary>
	string SerializeRun();

	/// <summary>
	/// Updates data based on converting content back into the stream.
	/// Returns the run where the data was placed.
	/// The run usually starts at the same spot as before, but in the case of repointing it can be different.
	/// </summary>
	IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> movedChildren);

	bool DependsOn(string anchorName);

	/// <param name="line">The current line being edited</param>
	/// <param name="caretLineIndex">The index of the current line (useful for streams with element-per-line syntax)</param>
	/// <param name="caretCharacterIndex">The index of the caret within the line</param>
	/// <returns>A list of named commands. Executing a command will complete the option.</returns>
	IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex);
}
