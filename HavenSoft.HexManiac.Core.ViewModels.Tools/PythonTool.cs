using System;
using System.Collections;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class PythonTool : ViewModelCore
{
	private Lazy<ScriptEngine> engine;

	private Lazy<ScriptScope> scope;

	private readonly EditorViewModel editor;

	private readonly TextEditorViewModel content;

	private string resultText;

	public string Text
	{
		get
		{
			return content.Content;
		}
		set
		{
			content.Content = value;
		}
	}

	public string ResultText
	{
		get
		{
			return resultText;
		}
		set
		{
			Set(ref resultText, value, "ResultText");
		}
	}

	public TextEditorViewModel PythonEditor => content;

	public PythonTool(EditorViewModel editor)
	{
		PythonTool pythonTool = this;
		this.editor = editor;
		content = SetupPythonEditor();
		engine = new Lazy<ScriptEngine>(() =>
		{
			ScriptEngine scriptEngine = Python.CreateEngine();
			ICollection<string> searchPaths = scriptEngine.GetSearchPaths();
			searchPaths.Add(Environment.CurrentDirectory);
			scriptEngine.SetSearchPaths(searchPaths);
			return scriptEngine;
		});
		scope = new Lazy<ScriptScope>(() =>
		{
			ScriptScope scriptScope = pythonTool.engine.Value.CreateScope();
			scriptScope.SetVariable("editor", editor);
			scriptScope.SetVariable("table", new TableGetter(editor));
			scriptScope.SetVariable("print", new Action<string>(pythonTool.Printer));
			try
			{
				pythonTool.engine.Value.Execute("\r\nimport clr\r\nclr.AddReference('HexManiac.Core')\r\nimport HavenSoft.HexManiac.Core\r\nclr.ImportExtensions(HavenSoft.HexManiac.Core.Models)\r\n", scriptScope);
				pythonTool.engine.Value.Execute(editor.Singletons.PythonUtility, scriptScope);
			}
			catch (Exception)
			{
			}
			return scriptScope;
		});
		Text = "print('''\r\n   Put python code here.\r\n   'editor' is the EditorViewModel.\r\n   Tables from the current tab\r\n     can be accessed by name.\r\n   For example, try printing:\r\n      data.pokemon.names[1].name\r\n   Or try changing a table using a loop:\r\n\r\n   for mon in data.pokemon.stats:\r\n     mon.hp = 100\r\n''')";
	}

	public void RunPython()
	{
		ResultText = RunPythonScript(Text).ErrorMessage ?? "null";
		editor.SelectedTab?.Refresh();
	}

	public ErrorInfo RunPythonScript(string code)
	{
		ScriptEngine value = this.engine.Value;
		ScriptScope value2 = this.scope.Value;
		ScriptEngine engine = value;
		ScriptScope scope = value2;
		ITabContent selectedTab = editor.SelectedTab;
		IEditableViewPort vp = selectedTab as IEditableViewPort;
		if (vp != null)
		{
			IDictionary<string, AnchorGroup> anchors = AnchorGroup.GetTopLevelAnchorGroups(vp.Model, () => vp.ChangeHistory.CurrentChange);
			foreach (string key in anchors.Keys)
			{
				scope.SetVariable(key, anchors[key]);
			}
		}
		try
		{
			dynamic result = engine.Execute(code, scope);
			string resultText = result?.ToString();
			if (result is IEnumerable enumerable && !(result is string) && !(result is IDataModel))
			{
				resultText = string.Empty;
				foreach (object item in enumerable)
				{
					if (resultText.Length > 0)
					{
						resultText += Environment.NewLine;
					}
					resultText += item.ToString();
				}
			}
			if (resultText == null)
			{
				return ErrorInfo.NoError;
			}
			return new ErrorInfo(resultText, isWarningLevel: true);
		}
		catch (Exception ex)
		{
			return new ErrorInfo(ex.Message);
		}
	}

	public bool HasFunction(string name)
	{
		ErrorInfo result = RunPythonScript("'" + name + "' in globals()");
		if (result.IsWarning)
		{
			return result.ErrorMessage == "True";
		}
		return false;
	}

	public string GetComment(string functionName)
	{
		ErrorInfo result = RunPythonScript(functionName + ".__doc__");
		if (!result.IsWarning)
		{
			return null;
		}
		return result.ErrorMessage.Trim();
	}

	public void AddVariable(string name, object value)
	{
		scope.Value.SetVariable(name, value);
	}

	public void Printer(string text)
	{
		editor.FileSystem.ShowCustomMessageBox(text, false);
	}

	public static TextEditorViewModel SetupPythonEditor()
	{
		return new TextEditorViewModel
		{
			Keywords = 
			{
				"for", "while", "in", "if", "elif", "else", "def", "return", "continue", "break",
				"yield", "class", "lambda", "import", "from", "try", "except", "with", "pass", "as",
				"is", "not", "len", "print", "zip", "range", "open", "round"
			},
			Constants = { "True", "False", "None", "str" },
			LineCommentHeader = "#",
			MultiLineCommentHeader = "'''",
			MultiLineCommentFooter = "'''",
			PreFormatter = new PythonTextFormatter()
		};
	}

	public void Close()
	{
		editor.ShowAutomationPanel = false;
	}
}
