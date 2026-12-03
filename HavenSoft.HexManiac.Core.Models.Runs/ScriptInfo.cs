using HavenSoft.HexManiac.Core.Models.Code;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public record ScriptInfo(int Start, int Length, ScriptParser Parser, string Content, int SectionCount) : ISearchTreePayload;
