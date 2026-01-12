using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.NPCChat
{
    /// <summary>
    /// 对话行类，表示一句对话
    /// </summary>
    public class DialogueLine
    {
        /// <summary>
        /// 可选标识，用于跳转
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// 对话文本（支持动态）
        /// </summary>
        public Func<string> Text { get; private set; }

        /// <summary>
        /// 头像路径（静态；优先级低于 AvatarPathFunc）
        /// </summary>
        public string AvatarPath { get; set; }

        /// <summary>
        /// 头像路径（动态；每帧/每次取值时可变化）
        /// </summary>
        public Func<string> AvatarPathFunc { get; private set; }

        /// <summary>
        /// 可选项列表（为空则显示"下一步"按钮）
        /// </summary>
        public List<Func<string>> Options
        {
            get
            {
                if (_optionsFunc == null)
                    return new List<Func<string>>();

                Func<string>[] options;
                try
                {
                    options = _optionsFunc.Invoke();
                }
                catch
                {
                    return new List<Func<string>>();
                }

                if (options == null || options.Length == 0)
                    return new List<Func<string>>();

                var result = new List<Func<string>>(options.Length);
                foreach (Func<string> opt in options)
                {
                    if (opt == null)
                        continue;

                    string text;
                    try
                    {
                        text = opt.Invoke();
                    }
                    catch
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(text))
                        continue;

                    string captured = text;
                    result.Add(() => captured);
                }
                return result;
            }
        }

        private Func<Func<string>[]> _optionsFunc;

        /// <summary>
        /// 下一句对话（链式构建时自动设置）
        /// </summary>
        public DialogueLine NextLine { get; set; }

        /// <summary>
        /// 显示时触发
        /// </summary>
        public Action OnShow { get; set; }

        /// <summary>
        /// 选项选择回调（参数为选项索引）
        /// </summary>
        public Action<int> OnOptionSelected { get; set; }

        /// <summary>
        /// 完成时触发（点击下一步或选择选项后，进入下一句之前）
        /// </summary>
        public Action OnComplete { get; set; }

        // 内部：记录链式构建的最后一个节点
        private DialogueLine _chainTail;

        public DialogueLine(Func<string> text, string avatarPath = null)
        {
            Text = text;
            AvatarPath = avatarPath;
            _chainTail = this;
        }

        public DialogueLine(Func<string> text, Func<string> avatarPath)
        {
            Text = text;
            AvatarPathFunc = avatarPath;
            _chainTail = this;
        }

        /// <summary>
        /// 链式添加下一句对话
        /// </summary>
        public DialogueLine Say(Func<string> text, string avatarPath = null)
        {
            var next = new DialogueLine(text, avatarPath ?? AvatarPath)
            {
                AvatarPathFunc = AvatarPathFunc
            };
            _chainTail.NextLine = next;
            next._chainTail = next;
            _chainTail = next;
            return this; // 返回头节点，保持链式调用
        }

        /// <summary>
        /// 链式添加下一句对话（动态头像）
        /// </summary>
        public DialogueLine Say(Func<string> text, Func<string> avatarPath)
        {
            var next = new DialogueLine(text, avatarPath)
            {
                AvatarPath = AvatarPath
            };
            _chainTail.NextLine = next;
            next._chainTail = next;
            _chainTail = next;
            return this; // 返回头节点，保持链式调用
        }

        /// <summary>
        /// 为当前链尾设置动态头像路径
        /// </summary>
        public DialogueLine WithAvatar(Func<string> avatarPath)
        {
            _chainTail.AvatarPathFunc = avatarPath;
            return this;
        }

        /// <summary>
        /// 为当前链尾添加选项
        /// </summary>
        public DialogueLine WithOptions(params Func<string>[] options)
        {
            _chainTail._optionsFunc = () => options;
            return this;
        }

        /// <summary>
        /// 为当前链尾添加选项
        /// </summary>
        public DialogueLine WithOptions(Func<Func<string>[]> options)
        {
            _chainTail._optionsFunc = options;
            return this;
        }

        /// <summary>
        /// 为当前链尾设置选项回调
        /// </summary>
        public DialogueLine OnSelect(Action<int> callback)
        {
            _chainTail.OnOptionSelected = callback;
            return this;
        }

        /// <summary>
        /// 为当前链尾设置完成回调
        /// </summary>
        public DialogueLine OnEnd(Action callback)
        {
            _chainTail.OnComplete = callback;
            return this;
        }

        /// <summary>
        /// 为当前链尾设置显示回调
        /// </summary>
        public DialogueLine OnEnter(Action callback)
        {
            _chainTail.OnShow = callback;
            return this;
        }

        /// <summary>
        /// 设置标识
        /// </summary>
        public DialogueLine WithId(string id)
        {
            _chainTail.Id = id;
            return this;
        }

        /// <summary>
        /// 设置链尾的下一个节点（用于跳转场景）
        /// </summary>
        public DialogueLine Then(DialogueLine next)
        {
            _chainTail.NextLine = next;
            return this;
        }

        /// <summary>
        /// 获取链尾节点
        /// </summary>
        public DialogueLine GetTail() => _chainTail;
    }
}
