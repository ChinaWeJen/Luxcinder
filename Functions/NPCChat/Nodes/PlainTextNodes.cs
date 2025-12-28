using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Luxcinder.Functions.NPCChat.Nodes;
public class PlainText : NPCChatNode
{
	public override NPCChatPage PageInfo
    {
        get
        {
            return new NPCChatPage(_text(), null, _avatarPath);
        }
    }
	public override bool CanMoveNext => _canMoveNext;

    private Func<string> _text;
    private string _avatarPath;
    private bool _canMoveNext = false;

	public event Action<int> OnUserChooseOption;
    public PlainText(Func<string> text, string avatarPath = null)
    {
        _text = text;
        _avatarPath = avatarPath;
    }

	public override void UserChooseOption(int index)
	{
		OnUserChooseOption?.Invoke(index);
		_canMoveNext = true;
	}
}


public class PlainTextWithOptions : NPCChatNode
{
    public override NPCChatPage PageInfo
    {
        get
        {
            var optionTexts = _options.Select(o => o.Item1()).ToList(); // 提取选项文本
            return new NPCChatPage(_text(), optionTexts, _avatarPath);
        }
    }
	public event Action<int> OnUserChooseOption;

	private Func<string> _text;
    private List<(Func<string>, NPCChatNode)> _options = new List<(Func<string>, NPCChatNode)>();
    private string _avatarPath;
    private bool _canMoveNext = false;

    public PlainTextWithOptions(Func<string> text, List<(Func<string>, NPCChatNode)> options, string avatarPath = null)
    {
        _text = text;
        _options = options;
        _avatarPath = avatarPath;
    }


    public override void UserChooseOption(int index)
    {
        if (index != -1)
        {
			OnUserChooseOption?.Invoke(index);
			_canMoveNext = true;
            Next = _options[index].Item2;
        }
    }
}


public class PlainTextCondition : NPCChatNode
{
	public override NPCChatPage PageInfo
	{
		get
		{
			return new NPCChatPage(_condition() ? _textTrue() : _textFalse(), null);
		}
	}
	public override bool CanMoveNext => _condition() ? _canMoveNext : false;

	private Func<string> _textTrue;
	private Func<string> _textFalse;
	private Func<bool> _condition;

	private bool _canMoveNext = false;

	public event Action<int> OnUserChooseOption;
	public PlainTextCondition(Func<string> textTrue, Func<string> textFalse, Func<bool> condition)
	{
		_textTrue = textTrue;
		_textFalse = textFalse;
		_condition = condition;
	}

	public override void UserChooseOption(int index)
	{
		OnUserChooseOption?.Invoke(index);
		_canMoveNext = true;
	}
}
