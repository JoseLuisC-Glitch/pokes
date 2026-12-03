using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

public class ValidationList : List<string>
{
	public string StoredHash { get; }

	public IReadOnlyDictionary<int, string> Comments { get; }

	public bool StoredHashMatches => StoredHash == StoredList.GenerateHash(this);

	public ValidationList(string hash)
	{
		StoredHash = hash;
	}

	public ValidationList(string hash, IEnumerable<string> content, IReadOnlyDictionary<int, string> comments)
		: base(content)
	{
		StoredHash = hash;
		Comments = comments;
	}
}
