using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class PythonTextFormatter : ITextPreProcessor
{
	public TextFormatting[] Format(string content)
	{
		TextFormatting[] result = new TextFormatting[content.Length];
		bool inSingleQuoteText = false;
		bool inDoubleQuoteText = false;
		bool escaped = false;
		for (int i = 0; i < content.Length; i++)
		{
			bool num = inSingleQuoteText | inDoubleQuoteText;
			if (!escaped && content[i] == '\'' && !inDoubleQuoteText)
			{
				inSingleQuoteText = !inSingleQuoteText;
			}
			if (!escaped && content[i] == '"' && !inSingleQuoteText)
			{
				inDoubleQuoteText = !inDoubleQuoteText;
			}
			if (num | inSingleQuoteText | inDoubleQuoteText)
			{
				result[i] = TextFormatting.Text;
			}
			escaped = content[i] == '\\' && !escaped;
		}
		return result;
	}

	public IEnumerable<TextSegment> FindErrors(string content)
	{
		yield break;
	}
}
