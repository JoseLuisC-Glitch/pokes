namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public record HelpContext(string Line, int Index, int ContentBoundaryCount = 0, int ContentBoundaryIndex = -1, bool IsSelection = false);
