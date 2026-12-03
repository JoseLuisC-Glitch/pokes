using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class MutableString
{
	private readonly char[] content;

	private static readonly char[] keywordBodyCharacters = ".'-~_\\".ToCharArray();

	private static readonly char[] hexLetters = "ABCDEF".ToCharArray();

	public int Length => content.Length;

	public MutableString(string initialContent)
	{
		content = initialContent.ToCharArray();
	}

	public MutableString(int length)
	{
		content = new char[length];
	}

	public override string ToString()
	{
		return new string(content);
	}

	public string Substring(int start, int length)
	{
		return new string(content, start, length);
	}

	public int IndexOfKeyword(string keyword, int start)
	{
		if (keyword.Length == 0)
		{
			return -1;
		}
		for (int i = start; i < content.Length - keyword.Length + 1; i++)
		{
			if ((i <= 0 || !char.IsLetterOrDigit(content[i - 1])) && (i >= content.Length - keyword.Length || !char.IsLetterOrDigit(content[i + keyword.Length])))
			{
				int matchLength = 0;
				for (int j = 0; j < keyword.Length && keyword[j] == content[i + j]; j++)
				{
					matchLength = j + 1;
				}
				if (matchLength == keyword.Length)
				{
					return i;
				}
			}
		}
		return -1;
	}

	public IEnumerable<(int start, int length)> GetPossibleKeywordStartPoints()
	{
		for (int i = 0; i < content.Length - 1; i++)
		{
			if (i > 0 && char.IsLetterOrDigit(content[i - 1]))
			{
				continue;
			}
			if (content[i] == '"')
			{
				int closeIndex = i;
				for (int j = i + 1; j < content.Length; j++)
				{
					if (content[j] == '"')
					{
						closeIndex = j;
						break;
					}
				}
				if (closeIndex == i)
				{
					break;
				}
				yield return (start: i, length: closeIndex - i + 1);
				i = closeIndex + 1;
			}
			if (i >= content.Length || char.IsLetterOrDigit(content[i]))
			{
				int length;
				for (length = 1; i + length < content.Length && (char.IsLetterOrDigit(content[i + length]) || content[i + length].IsAny(keywordBodyCharacters)); length++)
				{
				}
				yield return (start: i, length: length);
				i += length;
			}
		}
	}

	public bool Match(string keyword, int start)
	{
		if (start < 0 || start + keyword.Length > content.Length)
		{
			return false;
		}
		for (int i = 0; i < keyword.Length; i++)
		{
			if (content[start + i] != keyword[i])
			{
				return false;
			}
		}
		return true;
	}

	public int IndexOf(string text, int start = 0)
	{
		if (text.Length == 0)
		{
			return -1;
		}
		for (int i = start; i < content.Length - text.Length + 1; i++)
		{
			int matchLength = 0;
			for (int j = 0; j < text.Length && content[i + j] == text[j]; j++)
			{
				matchLength = j + 1;
			}
			if (matchLength == text.Length)
			{
				return i;
			}
		}
		return -1;
	}

	public int IndexOfCharacter(int start, params char[] options)
	{
		for (int i = start; i < content.Length; i++)
		{
			if (Enumerable.Contains(options, content[i]))
			{
				return i;
			}
		}
		return content.Length;
	}

	public (int, int) IndexOfNumber(int start)
	{
		for (int i = start; i < content.Length; i++)
		{
			if ((i > 0 && char.IsLetterOrDigit(content[i - 1])) || (i > 0 && content[i - 1] == '_') || (!char.IsDigit(content[i]) && !content[i].IsAny(hexLetters)))
			{
				continue;
			}
			int length = 1;
			while (i + length < content.Length)
			{
				if (length == 1 && content[i + length] == 'x')
				{
					length++;
					continue;
				}
				if (content[i + length].IsAny(hexLetters))
				{
					length++;
					continue;
				}
				if (!char.IsDigit(content[i + length]))
				{
					break;
				}
				length++;
			}
			if (length >= 0 && (i + length >= content.Length || !char.IsLetter(content[i + length])))
			{
				return (i, length);
			}
		}
		return (-1, -1);
	}

	public void Replace(int index, string keyword)
	{
		for (int i = 0; i < keyword.Length; i++)
		{
			content[index + i] = keyword[i];
		}
	}

	public void Replace(int index, MutableString source, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			content[index + i] = source.content[start + i];
		}
	}

	public void Clear(int index, int length)
	{
		for (int i = 0; i < length; i++)
		{
			if (!content[index + i].IsAny('\n', '\r', '\t'))
			{
				content[index + i] = ' ';
			}
		}
	}

	public void CopyWhitespace(MutableString other)
	{
		for (int i = 0; i < content.Length; i++)
		{
			if (other.content[i].IsAny('\n', '\r', '\t'))
			{
				content[i] = other.content[i];
			}
		}
	}
}
