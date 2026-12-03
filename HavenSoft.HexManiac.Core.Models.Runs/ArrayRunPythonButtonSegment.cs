namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunPythonButtonSegment : ArrayRunElementSegment
{
	public IDataModel Model { get; }

	public string FunctionName { get; }

	public override string SerializeFormat => Name + "|python=" + FunctionName;

	public ArrayRunPythonButtonSegment(IDataModel model, string name, string contract)
		: base(name, ElementContentType.Integer, 0)
	{
		Model = model;
		FunctionName = contract;
	}
}
