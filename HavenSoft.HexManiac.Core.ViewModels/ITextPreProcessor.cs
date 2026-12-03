using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface ITextPreProcessor
{
	TextFormatting[] Format(string content);

	IEnumerable<TextSegment> FindErrors(string content);
}
