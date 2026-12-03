using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CodeTextFormatter : ITextPreProcessor
{
	public TextFormatting[] Format(string content)
	{
		TextFormatting[] result = new TextFormatting[content.Length];
		bool inText = false;
		bool inComment = false;
		for (int i = 0; i < content.Length; i++)
		{
			if (inComment && content[i] == '\n')
			{
				inComment = false;
			}
			if (content[i] == '#')
			{
				inComment = true;
			}
			if (!inComment)
			{
				if (content[i] == '{')
				{
					inText = true;
				}
				else if (content[i] == '}')
				{
					inText = false;
				}
				else if (inText)
				{
					result[i] = TextFormatting.Text;
				}
			}
		}
		return result;
	}

	public IEnumerable<TextSegment> FindErrors(string content)
	{
		yield break;
	}
}
