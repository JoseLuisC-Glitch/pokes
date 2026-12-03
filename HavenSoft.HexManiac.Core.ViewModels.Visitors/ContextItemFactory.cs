using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public class ContextItemFactory : IDataFormatVisitor
{
	public ViewPort ViewPort { get; }

	public List<IContextItem> Results { get; } = new List<IContextItem>();

	public ContextItemFactory(ViewPort parent)
	{
		ViewPort = parent;
	}

	public void Visit(Undefined dataFormat, byte data)
	{
		Visit((None)null, data);
	}

	public void Visit(None dataFormat, byte data)
	{
		Results.Add(new ContextItemGroup("Display As...")
		{
			new ContextItem("Text", ViewPort.Shortcuts.DisplayAsText.Execute)
			{
				ShortcutText = "Ctrl+D, T"
			},
			new ContextItem("Sprite", ViewPort.Shortcuts.DisplayAsSprite.Execute)
			{
				ShortcutText = "Ctrl+D, S"
			},
			new ContextItem("Color Palette", ViewPort.Shortcuts.DisplayAsColorPalette.Execute)
			{
				ShortcutText = "Ctrl+D, C"
			},
			new ContextItem("Event Script", ViewPort.Shortcuts.DisplayAsEventScript.Execute)
			{
				ShortcutText = "Ctrl+D, E"
			}
		});
		if (data == byte.MaxValue && ViewPort.SelectionEnd == ViewPort.SelectionStart && ViewPort[ViewPort.SelectionStart].Format is None)
		{
			Results.Add(new ContextItemGroup("Create New...")
			{
				new ContextItem("Event Script", (object arg) =>
				{
					int num3 = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
					ViewPort.CurrentChange.ChangeData(ViewPort.Model, num3, 2);
					ViewPort.Model.ObserveAnchorWritten(ViewPort.CurrentChange, $"scripts.new.xse_{num3:X6}", new XSERun(num3));
					string anchorFromAddress = ViewPort.Model.GetAnchorFromAddress(-1, num3);
					ViewPort.Refresh();
					ViewPort.UpdateToolsFromSelection(num3);
					ViewPort.AnchorTextSelectionStart = 1;
					ViewPort.AnchorTextSelectionLength = anchorFromAddress.Length;
				})
			});
		}
		int start = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
		int end = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionEnd);
		if (start > end)
		{
			int num = end;
			int num2 = start;
			start = num;
			end = num2;
		}
		if (ViewPort.Model.GetNextRun(start).Start < end)
		{
			Results.AddRange(GetFormattedChildren());
		}
	}

	public void Visit(UnderEdit dataFormat, byte data)
	{
	}

	public void Visit(Pointer pointer, byte data)
	{
		Point point = ViewPort.SelectionStart;
		ContextItemGroup group = new ContextItemGroup("Pointer Operations");
		group.Add(new ContextItem("Follow Pointer", (object arg) =>
		{
			ViewPort.FollowLink(point.X, point.Y);
		})
		{
			ShortcutText = "Ctrl+Click"
		});
		int pointerAddress = ViewPort.ConvertViewPointToAddress(point);
		int pointerDestination = ViewPort.Model.ReadPointer(pointerAddress);
		if (pointerDestination == -134217728)
		{
			group.Add(new ContextItem("Create New Data", (object arg) =>
			{
				ViewPort.RepointToNewCopy(pointerAddress);
				ViewPort.Refresh();
			}));
		}
		else
		{
			IFormattedRun destination = ViewPort.Model.GetNextRun(pointerDestination);
			if (!(destination is NoInfoRun) && destination.PointerSources != null && destination.PointerSources.Count > 1)
			{
				group.Add(new ContextItem("Repoint to New Copy", (object arg) =>
				{
					ViewPort.RepointToNewCopy(pointerAddress);
					ViewPort.Refresh();
				}));
			}
			group.Add(new ContextItem("Open in New Tab", (object arg) =>
			{
				ViewPort.OpenInNewTab(pointerDestination);
			}));
		}
		Results.Add(group);
		if (ViewPort.Model.GetNextRun(pointerAddress) is ITableRun arrayRun && arrayRun.Start <= pointerAddress)
		{
			Results.AddRange(GetTableChildren());
		}
		else
		{
			Results.AddRange(GetFormattedChildren());
		}
	}

	public void Visit(Anchor anchor, byte data)
	{
		ContextItemGroup group = new ContextItemGroup((string.IsNullOrEmpty(anchor.Name) ? ("Anchor " + ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart).ToString("X6")) : anchor.Name).Replace("_", "__"));
		int selectionStartAddress = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
		if (ViewPort.Model.GetNextRun(selectionStartAddress) is ITableRun tableRun && tableRun.Start == selectionStartAddress)
		{
			if (tableRun.Start != ViewPort.DataOffset || tableRun.ElementLength != ViewPort.PreferredWidth)
			{
				group.Add(new ContextItem("Align Here", ViewPort.Goto.Execute, tableRun.Start));
			}
			else
			{
				group.Add(new DisabledContextItem("Align Here"));
			}
		}
		group.AddRange(GetAnchorSourceItems(ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart)));
		Results.Add(group);
		anchor.OriginalFormat.Visit(this, data);
		if (anchor.OriginalFormat is None && !Results.Any((IContextItem option) => option is ContextItem contextItem && contextItem.Text == "Clear Format"))
		{
			Results.AddRange(GetFormattedChildren());
		}
	}

	public IEnumerable<ContextItem> GetAnchorSourceItems(int address)
	{
		IFormattedRun run = ViewPort.Model.GetNextRun(address);
		SortedSpan<int> sources = run.PointerSources;
		if (run is ArrayRun { SupportsInnerPointers: not false } array && address != run.Start)
		{
			int index = (address - run.Start) / array.ElementLength;
			sources = array.PointerSourcesForInnerElements[index];
		}
		if (sources == null || sources.Count == 0)
		{
			yield return new ContextItem("(Nothing points to this.)", null);
			yield break;
		}
		if (sources.Count > 1)
		{
			yield return new ContextItem("Show All Sources in new tab", (object p) =>
			{
				ViewPort.FindAllSources(address);
			});
		}
		string[] destinations = sources.Select(SystemExtensions.ToAddress).ToArray();
		string[] array2 = destinations;
		foreach (string destination in array2)
		{
			yield return new ContextItem(destination, ViewPort.Goto.Execute, destination);
		}
	}

	public void Visit(SpriteDecorator sprite, byte data)
	{
		sprite.OriginalFormat.Visit(this, data);
	}

	public void Visit(StreamEndDecorator decorator, byte data)
	{
		decorator.OriginalFormat.Visit(this, data);
	}

	public void Visit(PCS pcs, byte data)
	{
		Point point = ViewPort.SelectionStart;
		Results.Add(new ContextItem("Open In Text Tool", (object arg) =>
		{
			ViewPort.FollowLink(point.X, point.Y);
		})
		{
			ShortcutText = "Ctrl+Click"
		});
		int address = ViewPort.ConvertViewPointToAddress(point);
		if (ViewPort.Model.GetNextRun(address) is ITableRun arrayRun && arrayRun.Start <= address)
		{
			Results.AddRange(GetTableChildren());
		}
		else
		{
			Results.AddRange(GetFormattedChildren());
		}
	}

	public void Visit(EscapedPCS pcs, byte data)
	{
		Visit((PCS)null, data);
	}

	public void Visit(ErrorPCS pcs, byte data)
	{
		Visit((PCS)null, data);
	}

	public void Visit(Ascii ascii, byte data)
	{
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(Braille braille, byte data)
	{
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(Integer integer, byte data)
	{
		if (ViewPort.Model.GetNextRun(ViewPort.Tools.TableTool.Address) is ITableRun)
		{
			Results.AddRange(GetTableChildren());
		}
		else
		{
			Results.AddRange(GetFormattedChildren());
		}
	}

	public void Visit(IntegerEnum integer, byte data)
	{
		Results.AddRange(GetTableChildren());
	}

	public void Visit(IntegerHex integerHex, byte data)
	{
		Results.AddRange(GetTableChildren());
	}

	public void Visit(EggSection section, byte data)
	{
		Visit((EggItem)null, data);
	}

	public void Visit(EggItem item, byte data)
	{
		Point point = ViewPort.SelectionStart;
		Results.Add(new ContextItem("Open In Text Tool", (object arg) =>
		{
			ViewPort.FollowLink(point.X, point.Y);
		})
		{
			ShortcutText = "Ctrl+Click"
		});
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(PlmItem item, byte data)
	{
		Point point = ViewPort.SelectionStart;
		Results.Add(new ContextItem("Open In Text Tool", (object arg) =>
		{
			ViewPort.FollowLink(point.X, point.Y);
		})
		{
			ShortcutText = "Ctrl+Click"
		});
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(BitArray array, byte data)
	{
		Results.AddRange(GetTableChildren());
	}

	public void Visit(MatchedWord word, byte data)
	{
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(EndStream endStream, byte data)
	{
		Results.AddRange(GetFormattedChildren());
	}

	public void Visit(UncompressedPaletteColor color, byte data)
	{
		int selectionStart = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
		if (ViewPort.Model.GetNextRun(selectionStart) is IPaletteRun palRun)
		{
			AddPalPaletteExportOption(palRun);
		}
		Results.AddRange(GetFormattedChildren());
	}

	private void AddPalPaletteExportOption(IPaletteRun palRun)
	{
		Results.Add(new ContextItem("Copy Palette as .pal", (object arg) =>
		{
			IFileSystem fileSystem = (IFileSystem)arg;
			List<short> list = new List<short>();
			list.AddRange(palRun.Pages.Range().SelectMany((int i) => palRun.GetPalette(ViewPort.Model, i)));
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("JASC-PAL");
			stringBuilder.AppendLine("0100");
			stringBuilder.AppendLine(list.Count.ToString());
			foreach (short item4 in list)
			{
				(int r, int g, int b) tuple = UncompressedPaletteColor.ToRGB(item4);
				int item = tuple.r;
				int item2 = tuple.g;
				int item3 = tuple.b;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 3, stringBuilder2);
				handler.AppendFormatted(item << 3);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(item2 << 3);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(item3 << 3);
				stringBuilder2.AppendLine(ref handler);
			}
			fileSystem.CopyText = stringBuilder.ToString();
		}));
	}

	public void Visit(Tuple tuple, byte data)
	{
		Results.AddRange(GetFormattedChildren());
	}

	private IEnumerable<IContextItem> GetTableChildren()
	{
		if (ViewPort.Tools.TableTool.Append.CanExecute(null))
		{
			yield return new ContextItem("Extend Table", ViewPort.Tools.TableTool.Append.Execute);
		}
		yield return new ContextItem("Open in Table Tool", (object arg) =>
		{
			ViewPort.Tools.SelectedIndex = 1;
		});
		foreach (IContextItem formattedChild in GetFormattedChildren())
		{
			yield return formattedChild;
		}
	}

	private IEnumerable<IContextItem> GetFormattedChildren()
	{
		yield return new ContextItem("Clear Format", (object arg) =>
		{
			ViewPort.ClearAnchor();
		});
	}

	public void Visit(LzMagicIdentifier lz, byte data)
	{
		VisitLzFormat();
	}

	public void Visit(LzGroupHeader lz, byte data)
	{
		VisitLzFormat();
	}

	public void Visit(LzCompressed lz, byte data)
	{
		VisitLzFormat();
	}

	public void Visit(LzUncompressed lz, byte data)
	{
		VisitLzFormat();
	}

	private void VisitLzFormat()
	{
		int selectionStart = ViewPort.ConvertViewPointToAddress(ViewPort.SelectionStart);
		if (ViewPort.Model.GetNextRun(selectionStart) is IPaletteRun palRun)
		{
			AddPalPaletteExportOption(palRun);
		}
		Results.AddRange(GetFormattedChildren());
	}
}
