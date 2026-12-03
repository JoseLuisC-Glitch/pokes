namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public static class UnderEditExtensions
{
	public static UnderEdit Edit(this IDataFormat format, string text)
	{
		if (format is UnderEdit underEdit)
		{
			return new UnderEdit(underEdit.OriginalFormat, underEdit.CurrentText + text, underEdit.EditWidth);
		}
		if (format is IDataFormatInstance instance)
		{
			return new UnderEdit(format, text, instance.Length);
		}
		return new UnderEdit(format, text);
	}
}
