using System.Collections.Generic;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models;

public interface ITextConverter
{
	List<byte> Convert(string text, out bool containsBadCharacters);

	string Convert(IReadOnlyList<byte> data, int startIndex, int length, bool includeNewlineCharacters = false);

	bool AnyMacroStartsWith(string input);

	/// <summary>
	/// Resolve the pixel-width of a input string,
	/// if the string is shown in a textbox.
	/// </summary>
	IReadOnlyList<TextSegment> GetOverflow(string input, int maxWidth);
}
