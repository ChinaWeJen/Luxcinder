using System;
using Terraria;

namespace Luxcinder.Functions.NPCChat
{
    /// <summary>
    /// NPC 对话系统静态 API
    /// </summary>
    public static class NPCChatAPI
    {
        private static DialogueLine _current;
        private static DialogueLine _root;
        private static NPC _targetNPC;
        private static bool _isActive;

        /// <summary>
        /// 当前对话行
        /// </summary>
        public static DialogueLine Current => _current;

        /// <summary>
        /// 对话根节点
        /// </summary>
        public static DialogueLine Root => _root;

        /// <summary>
        /// 目标 NPC
        /// </summary>
        public static NPC TargetNPC => _targetNPC;

        /// <summary>
        /// 是否处于对话状态
        /// </summary>
        public static bool IsActive => _isActive;

        /// <summary>
        /// 对话开始事件
        /// </summary>
        public static event Action OnDialogueStart;

        /// <summary>
        /// 对话结束事件
        /// </summary>
        public static event Action OnDialogueEnd;

        /// <summary>
        /// 对话行切换事件
        /// </summary>
        public static event Action<DialogueLine> OnLineChanged;

        /// <summary>
        /// 开始对话
        /// </summary>
        public static void Start(NPC npc, DialogueLine firstLine)
        {
            _targetNPC = npc;
            _root = firstLine;
            _current = firstLine;
            _isActive = true;

            OnDialogueStart?.Invoke();
            _current?.OnShow?.Invoke();
            OnLineChanged?.Invoke(_current);
        }

        /// <summary>
        /// 进入下一句（无选项时使用）
        /// </summary>
        public static void Next()
        {
            if (_current == null)
                return;

            var oldCurrent = _current;
            _current.OnComplete?.Invoke();

            // OnComplete() may modify _current

            if (_current != oldCurrent)
            {
                return;
            }

            if (_current.NextLine != null)
            {
                _current = _current.NextLine;
                _current.OnShow?.Invoke();
                OnLineChanged?.Invoke(_current);
            }
            else
            {
                // 无下一句，结束对话
                Close();
            }
        }

        /// <summary>
        /// 选择选项
        /// </summary>
        public static void SelectOption(int index)
        {
            if (_current == null)
                return;

            // OnComplete() may modify _current
            var oldCurrent = _current;

            oldCurrent.OnOptionSelected?.Invoke(index);
            oldCurrent.OnComplete?.Invoke();

            if (oldCurrent != _current)
            {
                return;
            }

            if (_current.NextLine != null)
            {
                _current = _current.NextLine;
                _current.OnShow?.Invoke();
                OnLineChanged?.Invoke(_current);
            }
            else
            {
                Close();
            }
        }

        /// <summary>
        /// 跳转到指定对话
        /// </summary>
        public static void JumpTo(DialogueLine target)
        {
            if (target == null)
            {
                Close();
                return;
            }

            _current = target;
            _current.OnShow?.Invoke();
            OnLineChanged?.Invoke(_current);
        }

        /// <summary>
        /// 关闭对话
        /// </summary>
        public static void Close()
        {
            _isActive = false;
            _current = null;
            _root = null;
            _targetNPC = null;

            // 关闭游戏内对话框
            Main.npcChatText = "";
            Main.LocalPlayer.SetTalkNPC(-1);  // 重置对话 NPC，否则游戏认为仍在对话中

            OnDialogueEnd?.Invoke();
        }

        /// <summary>
        /// 重置到对话开头
        /// </summary>
        public static void Reset()
        {
            if (_root != null)
            {
                _current = _root;
                _current.OnShow?.Invoke();
                OnLineChanged?.Invoke(_current);
            }
        }
    }
}
