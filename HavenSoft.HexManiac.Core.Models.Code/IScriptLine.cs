using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Code;

public interface IScriptLine
{
	IReadOnlyList<IScriptArg> Args { get; }

	IReadOnlyList<byte> LineCode { get; }

	string LineCommand { get; }

	IReadOnlyList<string> Documentation { get; }

	string Usage { get; }

	bool IsEndingCommand { get; }

	bool MatchesGame(int gameCodeHash);

	int CompiledByteLength(IDataModel model, int start, IDictionary<int, int> destinationLengths);

	int CompiledByteLength(IDataModel model, string line);

	bool Matches(int gameCodeHash, IReadOnlyList<byte> data, int index);

	string Decompile(IDataModel data, int start, DecompileLabelLibrary labels, IList<ExpectedPointerType> streamTypes);

	/// <summary>
	/// Returns true if the command looks correct, even if the arguments are incomplete.
	/// </summary>
	bool CanCompile(string line);

	/// <summary>
	/// Returns an error if the line cannot be compiled, or a set of tokens if it can be compiled.
	/// </summary>
	string ErrorCheck(string scriptLine, out string[] tokens);

	string Compile(IDataModel model, int start, string scriptLine, LabelLibrary labels, out byte[] result);

	void AddDocumentation(string content);

	int CountShowArgs()
	{
		return Args.Sum((IScriptArg arg) => (arg is ScriptArg) ? 1 : 0);
	}
}
