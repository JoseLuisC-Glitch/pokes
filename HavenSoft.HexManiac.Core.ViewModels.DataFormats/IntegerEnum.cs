namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class IntegerEnum : Integer
{
	public new string Value { get; }

	public string DisplayValue
	{
		get
		{
			string value = Value;
			if (!value.Contains("_"))
			{
				return value;
			}
			string display = value.Substring(0, 1);
			while (value.Contains("_"))
			{
				value = value.Substring(value.IndexOf("_") + 1);
				if (value.Length > 0)
				{
					display += value.Substring(0, 1);
				}
			}
			return display;
		}
	}

	public IntegerEnum(int source, int position, string value, int length)
		: base(source, position, -1, length)
	{
		Value = value;
	}

	public override bool Equals(IDataFormat other)
	{
		if (!(other is IntegerEnum that))
		{
			return false;
		}
		if (Value == that.Value)
		{
			return base.Equals(other);
		}
		return false;
	}

	public override bool CanStartWithCharacter(char input)
	{
		if (!char.IsLetterOrDigit(input) && input != '"')
		{
			return "?-".Contains(input);
		}
		return true;
	}

	public override void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
