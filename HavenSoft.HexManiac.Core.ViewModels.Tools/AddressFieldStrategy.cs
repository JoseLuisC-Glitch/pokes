using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class AddressFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static AddressFieldStrategy Instance { get; } = new AddressFieldStrategy();

	public ElementContentViewModelType Type => ElementContentViewModelType.Address;

	public void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel)
	{
		string content = viewModel.Content;
		int start = viewModel.Start;
		ModelDelta change = viewModel.ViewPort.CurrentChange;
		IDataModel model = viewModel.Model;
		if (!TryParse(content, out var address))
		{
			address = viewModel.Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, content);
			if (address == -134217728 && content != "null")
			{
				viewModel.ErrorText = "Address should be hexidecimal or an anchor.";
				return;
			}
		}
		ITableRun run = model.GetNextRun(start) as ITableRun;
		ArrayOffset offsets = run.ConvertByteOffsetToArrayOffset(start);
		ArrayRunElementSegment segment = run.ElementContent[offsets.SegmentIndex];
		if (segment is ArrayRunPointerSegment pointerSegment && !pointerSegment.DestinationDataMatchesPointerFormat(model, change, offsets.SegmentStart, address, run.ElementContent, -1))
		{
			viewModel.ErrorText = "This pointer must point to " + pointerSegment.InnerFormat + " data.";
		}
		model.UpdateArrayPointer(change, segment, run.ElementContent, offsets.ElementIndex, start, address);
	}

	public string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel)
	{
		return ConvertAddressToText(viewModel.Model.ReadPointer(viewModel.Start));
	}

	public static bool TryParse(string content, out int value)
	{
		content = content.Trim('<', '>', ' ');
		if (!content.TryParseHex(out value))
		{
			value = -134217728;
			if (content.ToLower() != "null")
			{
				return false;
			}
		}
		return true;
	}

	public static string ConvertAddressToText(int address)
	{
		string text = address.ToString("X6");
		if (address == -134217728)
		{
			text = "null";
		}
		return $"{'<'}{text}{'>'}";
	}
}
