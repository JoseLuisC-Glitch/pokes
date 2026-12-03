using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class TextEditorViewModel : ViewModelCore
{
	private string commentHeader = string.Empty;

	private string multiLineCommentStart = string.Empty;

	private string multiLineCommentEnd = string.Empty;

	private HashSet<string> keywordSet;

	private HashSet<string> constantSet;

	private bool contentChanging;

	private string content = string.Empty;

	private int caretIndex;

	public ObservableCollection<string> Keywords { get; } = new ObservableCollection<string>();

	public ObservableCollection<string> Constants { get; } = new ObservableCollection<string>();

	public ObservableCollection<TextSegment> ErrorLocations { get; } = new ObservableCollection<TextSegment>();

	public string LineCommentHeader
	{
		get
		{
			return commentHeader;
		}
		set
		{
			Set(ref commentHeader, value, "LineCommentHeader");
		}
	}

	public string MultiLineCommentHeader
	{
		get
		{
			return multiLineCommentStart;
		}
		set
		{
			Set(ref multiLineCommentStart, value, "MultiLineCommentHeader");
		}
	}

	public string MultiLineCommentFooter
	{
		get
		{
			return multiLineCommentEnd;
		}
		set
		{
			Set(ref multiLineCommentEnd, value, "MultiLineCommentFooter");
		}
	}

	public bool SyntaxHighlighting { get; }

	public ITextPreProcessor PreFormatter { get; set; }

	private HashSet<string> KeywordSet => keywordSet ?? (keywordSet = new HashSet<string>(Keywords.Where((string keyword) => !string.IsNullOrEmpty(keyword))));

	private HashSet<string> ConstantSet => constantSet ?? (constantSet = new HashSet<string>(Constants.Where((string constant) => !string.IsNullOrEmpty(constant))));

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			if (value == null)
			{
				value = string.Empty;
			}
			if (content == value)
			{
				return;
			}
			string oldContent = content;
			content = value;
			UpdateLayers();
			using (ViewModelCore.Scope(ref contentChanging, value: true, (bool back) =>
			{
				contentChanging = back;
			}))
			{
				NotifyPropertyChanged(oldContent, "Content");
			}
		}
	}

	public int CaretIndex
	{
		get
		{
			return caretIndex;
		}
		set
		{
			if (!contentChanging)
			{
				Set(ref caretIndex, value, (int old) =>
				{
					RequestCaretMove.Raise(this);
				}, "CaretIndex");
			}
		}
	}

	public string AccentContent { get; private set; } = string.Empty;

	public string PlainContent { get; private set; } = string.Empty;

	public string ConstantContent { get; private set; } = string.Empty;

	public string NumericContent { get; private set; } = string.Empty;

	public string CommentContent { get; private set; } = string.Empty;

	public string TextContent { get; private set; } = string.Empty;

	public event EventHandler RequestCaretMove;

	public event EventHandler RequestKeyboardFocus;

	/// <summary>
	/// Whether the little square where the vertical and the horizontal scroll bar of a text box meet has to be painted over:
	/// that square only exists while BOTH scroll bars are showing (the text is wider than the box and taller than the box).
	/// With one bar or none there is no such square, so nothing may be painted there (a dark square at the corner of the trainer team box was exactly that).
	/// All four sizes must come from a finished WPF layout (ScrollViewer.ScrollChanged), never from the moment the text changes:
	/// then they still describe the previous text. A scroll bar shows exactly when the extent is larger than the viewport (WPF's own rule, including its rounding slack).
	/// </summary>
	public static bool NeedsScrollCornerCover(double extentWidth, double viewportWidth, double extentHeight, double viewportHeight)
	{
		if (double.IsNaN(extentWidth) || double.IsNaN(viewportWidth) || double.IsNaN(extentHeight) || double.IsNaN(viewportHeight))
		{
			return false;
		}
		if (IsGreater(extentWidth, viewportWidth))
		{
			return IsGreater(extentHeight, viewportHeight);
		}
		return false;
	}

	/// <summary>WPF's DoubleUtil.GreaterThan: larger, and not just larger by floating point noise.</summary>
	private static bool IsGreater(double value, double other)
	{
		if (!(value > other))
		{
			return false;
		}
		double slack = (Math.Abs(value) + Math.Abs(other) + 10.0) * 2.220446049250313E-16;
		return value - other >= slack;
	}

	public TextEditorViewModel()
		: this(syntaxHighlighting: true)
	{
	}

	public TextEditorViewModel(bool syntaxHighlighting)
	{
		Keywords.CollectionChanged += (object? sender, NotifyCollectionChangedEventArgs e) =>
		{
			keywordSet = null;
			UpdateLayers();
		};
		Constants.CollectionChanged += (object? sender, NotifyCollectionChangedEventArgs e) =>
		{
			constantSet = null;
			UpdateLayers();
		};
		SyntaxHighlighting = syntaxHighlighting;
	}

	public void PushCaretUpdate(int index)
	{
		CaretIndex = index;
		RequestCaretMove.Raise(this);
	}

	public void FocusKeyboard()
	{
		RequestKeyboardFocus.Raise(this);
	}

	private void UpdateLayers()
	{
		ErrorLocations.Clear();
		if (content.Length == 0)
		{
			if (PlainContent.Length != 0)
			{
				string text = (TextContent = string.Empty);
				string text2 = (CommentContent = text);
				string text4 = (NumericContent = text2);
				string text6 = (ConstantContent = text4);
				string plainContent = (AccentContent = text6);
				PlainContent = plainContent;
				NotifyPropertiesChanged("PlainContent", "AccentContent", "ConstantContent", "NumericContent", "CommentContent", "TextContent");
			}
			return;
		}
		MutableString basic = new MutableString(Content);
		MutableString accent = new MutableString(basic.Length);
		MutableString constants = new MutableString(basic.Length);
		MutableString numeric = new MutableString(basic.Length);
		MutableString comments = new MutableString(basic.Length);
		MutableString text9 = new MutableString(basic.Length);
		accent.CopyWhitespace(basic);
		constants.CopyWhitespace(basic);
		numeric.CopyWhitespace(basic);
		comments.CopyWhitespace(basic);
		text9.CopyWhitespace(basic);
		if (PreFormatter != null)
		{
			TextFormatting[] pre = PreFormatter.Format(Content);
			for (int i = 0; i < pre.Length; i++)
			{
				if (pre[i] != TextFormatting.None)
				{
					if (pre[i] == TextFormatting.Keyword)
					{
						accent.Replace(i, basic, i, 1);
					}
					if (pre[i] == TextFormatting.Constant)
					{
						constants.Replace(i, basic, i, 1);
					}
					if (pre[i] == TextFormatting.Numeric)
					{
						numeric.Replace(i, basic, i, 1);
					}
					if (pre[i] == TextFormatting.Comment)
					{
						comments.Replace(i, basic, i, 1);
					}
					if (pre[i] == TextFormatting.Text)
					{
						text9.Replace(i, basic, i, 1);
					}
					basic.Clear(i, 1);
				}
			}
			foreach (TextSegment error in PreFormatter.FindErrors(Content))
			{
				ErrorLocations.Add(error);
			}
		}
		while (!string.IsNullOrEmpty(LineCommentHeader))
		{
			int index = basic.IndexOf(LineCommentHeader);
			if (index == -1)
			{
				break;
			}
			int endIndex = basic.IndexOfCharacter(index, '\n', '\r');
			if (index == -1)
			{
				break;
			}
			comments.Replace(index, basic, index, endIndex - index);
			basic.Clear(index, endIndex - index);
		}
		while (!string.IsNullOrEmpty(multiLineCommentStart) && !string.IsNullOrEmpty(multiLineCommentEnd))
		{
			int index2 = basic.IndexOf(multiLineCommentStart);
			if (index2 == -1)
			{
				break;
			}
			int endIndex2 = basic.IndexOf(multiLineCommentEnd, index2 + multiLineCommentStart.Length);
			endIndex2 = ((endIndex2 != -1) ? (endIndex2 + multiLineCommentEnd.Length) : basic.Length);
			comments.Replace(index2, basic, index2, endIndex2 - index2);
			basic.Clear(index2, endIndex2 - index2);
		}
		List<(int, int)> check = basic.GetPossibleKeywordStartPoints().ToList();
		HashSet<string> hashSet = KeywordSet;
		HashSet<string> hashSet2 = ConstantSet;
		HashSet<string> keywords = hashSet;
		HashSet<string> constantNames = hashSet2;
		for (int j = 0; j < check.Count; j++)
		{
			if (check[j].Item1 + check[j].Item2 <= basic.Length)
			{
				string token = basic.Substring(check[j].Item1, check[j].Item2);
				if (keywords.Contains(token))
				{
					accent.Replace(check[j].Item1, token);
					basic.Clear(check[j].Item1, token.Length);
				}
				else if (constantNames.Contains(token))
				{
					constants.Replace(check[j].Item1, token);
					basic.Clear(check[j].Item1, token.Length);
				}
			}
		}
		if (SyntaxHighlighting)
		{
			int start = 0;
			while (true)
			{
				var (index3, length) = basic.IndexOfNumber(start);
				if (index3 == -1)
				{
					break;
				}
				start = index3;
				numeric.Replace(index3, basic, index3, length);
				basic.Clear(index3, length);
			}
		}
		PlainContent = basic.ToString();
		AccentContent = accent.ToString();
		ConstantContent = constants.ToString();
		NumericContent = numeric.ToString();
		CommentContent = comments.ToString();
		TextContent = text9.ToString();
		NotifyPropertiesChanged("PlainContent", "AccentContent", "ConstantContent", "NumericContent", "CommentContent", "TextContent");
	}
}
