using System;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class ScriptEventViewModel : BaseEventViewModel
{
	private readonly Action<int> gotoAddress;

	private readonly EventTemplate eventTemplate;

	private string triggerHex;

	private string scriptAddressText;

	public int Trigger
	{
		get
		{
			return element.GetValue("trigger");
		}
		set
		{
			element.SetValue("trigger", value);
		}
	}

	public string TriggerHex
	{
		get
		{
			if (triggerHex != null)
			{
				return triggerHex;
			}
			return triggerHex = Trigger.ToString("X4");
		}
		set
		{
			triggerHex = value;
			if (value.TryParseHex(out var result))
			{
				Trigger = result;
				NotifyPropertyChanged("CanGenerateNewTrigger");
			}
		}
	}

	public bool CanGenerateNewTrigger => Trigger == 0;

	public int Index
	{
		get
		{
			return element.GetValue("index");
		}
		set
		{
			element.SetValue("index", value);
		}
	}

	public int ScriptAddress
	{
		get
		{
			return element.GetAddress("script");
		}
		set
		{
			element.SetAddress("script", value, writeDestinationFormat: false);
			UpdateScriptError(element.GetAddress("script"));
			NotifyPropertiesChanged("ScriptAddressText", "CanCreateScript");
		}
	}

	public bool CanCreateScript
	{
		get
		{
			if (!IsValidScriptFreespace(ScriptAddress))
			{
				return ScriptAddress == -134217728;
			}
			return true;
		}
	}

	public string ScriptAddressText
	{
		get
		{
			if (scriptAddressText != null)
			{
				return scriptAddressText;
			}
			int value = element.GetAddress("script");
			return GetAddressText(value, ref scriptAddressText);
		}
		set
		{
			SetAddressText(value, ref scriptAddressText, "script", writeFormat: false);
			NotifyPropertyChanged("ScriptAddressText");
			NotifyPropertiesChanged("ScriptAddress", "CanCreateScript");
			UpdateScriptError(ScriptAddress);
		}
	}

	public ScriptEventViewModel(Action<int> gotoAddress, ModelArrayElement scriptEvent, EventTemplate eventTemplate)
		: base(scriptEvent, "scriptCount")
	{
		this.gotoAddress = gotoAddress;
		this.eventTemplate = eventTemplate;
		UpdateScriptError(ScriptAddress);
	}

	public void GenerateNewTrigger()
	{
		Trigger = eventTemplate.FindNextUnusedVariable();
		triggerHex = null;
		NotifyPropertiesChanged("TriggerHex", "CanGenerateNewTrigger");
	}

	public void GotoScript()
	{
		SetDestinationFormat();
		gotoAddress(ScriptAddress);
	}

	public void CreateScript()
	{
		int start = ((ScriptAddress == -134217728 || !IsValidScriptFreespace(ScriptAddress)) ? element.Model.FindFreeSpace(element.Model.FreeSpaceStart, 16) : ScriptAddress);
		Token.ChangeData(element.Model, start, 2);
		ScriptAddress = start;
		SetDestinationFormat();
		gotoAddress(start);
	}

	public override void Render(IDataModel model, LayoutModel layout)
	{
		EventRender = BaseEventViewModel.BuildEventRender(UncompressedPaletteColor.Pack(0, 31, 0));
	}

	private void SetDestinationFormat()
	{
		IFormattedRun existingRun = element.Model.GetNextRun(ScriptAddress);
		if (existingRun.Start == ScriptAddress && existingRun is NoInfoRun)
		{
			element.Model.ObserveRunWritten(Token, new XSERun(ScriptAddress));
		}
	}
}
