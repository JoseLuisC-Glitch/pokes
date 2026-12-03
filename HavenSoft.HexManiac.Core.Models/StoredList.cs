using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// An index of Contents being 'null' means sticking with the default value
/// </summary>
public class StoredList : IReadOnlyList<string>, IEnumerable<string>, IEnumerable, IReadOnlyCollection<string>
{
	public string Name { get; }

	public IReadOnlyList<string> Contents { get; }

	public string Hash { get; }

	public bool HashMatches => Hash == GenerateHash(Contents);

	public IReadOnlyDictionary<int, string> Comments { get; }

	public int Count => Contents.Count;

	public string this[int index] => Contents[index] ?? index.ToString();

	public StoredList(string name, IReadOnlyList<string> contents, IReadOnlyDictionary<int, string> comments, string hash = null)
	{
		if (hash == null)
		{
			hash = GenerateHash(contents);
		}
		string text = hash;
		Name = name;
		Hash = text;
		Contents = contents;
		Comments = comments;
	}

	public void AppendContents(IList<string> builder)
	{
		builder.Add("[[List]]");
		builder.Add("Name = '''" + Name + "'''");
		if (Hash != null)
		{
			builder.Add("DefaultHash = '''" + Hash + "'''");
		}
		for (int i = 0; i < Contents.Count; i++)
		{
			bool prevNull = i == 0 || Contents[i - 1] == null;
			bool nextNull = i == Contents.Count - 1 || Contents[i + 1] == null;
			if (Contents[i] != null)
			{
				string comment = string.Empty;
				if (Comments != null)
				{
					comment = (Comments.TryGetValue(i, out string c) ? ("# " + c) : string.Empty);
				}
				if (prevNull & nextNull)
				{
					builder.Add($"{i} = '''{Contents[i]}'''{comment}");
				}
				else if (prevNull && !nextNull)
				{
					builder.Add($"{i} = [");
					builder.Add("   '''" + Contents[i] + "'''," + comment);
				}
				else if (!prevNull && !nextNull)
				{
					builder.Add("   '''" + Contents[i] + "'''," + comment);
				}
				else
				{
					builder.Add("   '''" + Contents[i] + "'''," + comment);
					builder.Add("]");
				}
			}
		}
		builder.Add(string.Empty);
	}

	public IEnumerator<string> GetEnumerator()
	{
		return Contents.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return Contents.GetEnumerator();
	}

	public static string GenerateHash(IEnumerable<string> items, uint seed = 3405691582u)
	{
		uint hash = seed;
		SHA256 sha = SHA256.Create();
		foreach (string item in items)
		{
			hash = (hash << 3) | (hash >> 29);
			if (item != null)
			{
				byte[] encoded = sha.ComputeHash(Encoding.UTF8.GetBytes(item));
				hash ^= BitConverter.ToUInt32(encoded);
			}
		}
		return hash.ToString("X8");
	}
}
