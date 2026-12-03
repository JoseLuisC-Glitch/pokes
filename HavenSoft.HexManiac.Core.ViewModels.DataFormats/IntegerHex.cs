namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class IntegerHex : Integer
{
	public IntegerHex(int source, int position, int value, int length)
		: base(source, position, value, length)
	{
	}

	public override bool Equals(IDataFormat other)
	{
		if (!(other is IntegerHex))
		{
			return false;
		}
		return base.Equals(other);
	}

	public override bool CanStartWithCharacter(char input)
	{
		return "0123456789ABCDEFabcdef".Contains(input);
	}

	public override void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}

	public override string ToString()
	{
		string format = "X" + Length * 2;
		return Value.ToString(format);
	}
}
