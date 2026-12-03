using HavenSoft.HexManiac.Core.Models.Code;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public record ScriptLineFormatInfo(int LineNumber, ExpectedPointerType Type, string Text);
