#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class DialogueScriptParser
{
    private const string ContinueTarget = "continue";
    private const string EndTarget = "end";

    public static DialogueScript Parse(string sourceName, string scriptText)
    {
        if (scriptText == null)
            throw new ArgumentNullException(nameof(scriptText));

        var instructions = new List<DialogueInstruction>();
        var labels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var ifStack = new Stack<IfFrame>();

        string[] lines = scriptText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int lineIndex = 0;
        while (lineIndex < lines.Length)
        {
            int sourceLine = lineIndex + 1;
            string rawLine = lines[lineIndex];
            lineIndex++;

            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#"))
                continue;

            if (line.StartsWith("label ", StringComparison.OrdinalIgnoreCase))
            {
                string label = line["label ".Length..].Trim();
                if (label.Length == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} label 缺少名字");
                labels[label] = instructions.Count;
                continue;
            }

            if (line.Equals("choice", StringComparison.OrdinalIgnoreCase))
            {
                var options = new List<DialogueChoiceOption>();
                while (lineIndex < lines.Length)
                {
                    int optLineNo = lineIndex + 1;
                    string optRaw = lines[lineIndex];
                    lineIndex++;

                    string optLine = optRaw.Trim();
                    if (optLine.Length == 0 || optLine.StartsWith("#"))
                        continue;
                    if (optLine.Equals("endchoice", StringComparison.OrdinalIgnoreCase))
                        break;

                    var tokens = Tokenize(optLine);
                    if (tokens.Count < 4 || !tokens[0].Equals("option", StringComparison.OrdinalIgnoreCase) || tokens[^2] != "->")
                        throw new FormatException($"{sourceName}:{optLineNo} choice 选项格式应为：option <text> -> <label|continue|end>");

                    DialogueText text = ParseText(tokens[1]);
                    string target = tokens[^1];
                    options.Add(new DialogueChoiceOption { Text = text, Target = target });
                }

                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Choice,
                    SourceLine = sourceLine,
                    ChoiceOptions = options,
                });
                continue;
            }

            if (line.StartsWith("say ", StringComparison.OrdinalIgnoreCase))
            {
                string rest = line["say ".Length..].Trim();
                if (rest.Length == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} say 缺少文本");

                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Say,
                    SourceLine = sourceLine,
                    SayText = ParseText(rest),
                });
                continue;
            }

            if (line.StartsWith("jump ", StringComparison.OrdinalIgnoreCase))
            {
                string label = line["jump ".Length..].Trim();
                if (label.Length == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} jump 缺少目标 label");

                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Jump,
                    SourceLine = sourceLine,
                    JumpLabel = label,
                });
                continue;
            }

            if (line.StartsWith("call ", StringComparison.OrdinalIgnoreCase))
            {
                var tokens = Tokenize(line);
                if (tokens.Count < 2)
                    throw new FormatException($"{sourceName}:{sourceLine} call 缺少动作名");

                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Call,
                    SourceLine = sourceLine,
                    CallName = tokens[1],
                    CallArgs = tokens.Skip(2).Select(ParseCallArg).ToList(),
                });
                continue;
            }

            if (line.StartsWith("set ", StringComparison.OrdinalIgnoreCase))
            {
                // set foo = "bar"
                var tokens = Tokenize(line);
                int eqIndex = tokens.IndexOf("=");
                if (tokens.Count < 4 || eqIndex != 2)
                    throw new FormatException($"{sourceName}:{sourceLine} set 格式应为：set <name> = <value>");

                string varName = tokens[1];
                object? value = ParseValue(tokens[3]);

                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Set,
                    SourceLine = sourceLine,
                    SetVarName = varName,
                    SetValue = value,
                });
                continue;
            }

            if (line.StartsWith("if ", StringComparison.OrdinalIgnoreCase))
            {
                string expr = line["if ".Length..].Trim();
                if (expr.Length == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} if 缺少条件表达式");

                var inst = new DialogueInstruction
                {
                    Op = DialogueOp.If,
                    SourceLine = sourceLine,
                    IfCondition = DialogueCondition.Parse(expr),
                    IfJumpIfFalseIndex = -1,
                };
                int ifIndex = instructions.Count;
                instructions.Add(inst);
                ifStack.Push(new IfFrame(ifIndex));
                continue;
            }

            if (line.Equals("else", StringComparison.OrdinalIgnoreCase))
            {
                if (ifStack.Count == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} else 没有匹配的 if");

                IfFrame frame = ifStack.Pop();
                if (frame.ElseJumpIndex >= 0)
                    throw new FormatException($"{sourceName}:{sourceLine} 重复 else");

                // 先加一个无条件跳转，跳到 endif 后
                int elseJumpIndex = instructions.Count;
                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.Jump,
                    SourceLine = sourceLine,
                    JumpLabel = "__patch__",
                    JumpTargetIndex = -1,
                });

                // if 条件为 false 时，跳到 else 块起始（下一条指令）
                instructions[frame.IfIndex].IfJumpIfFalseIndex = elseJumpIndex + 1;

                frame = frame with { ElseJumpIndex = elseJumpIndex };
                ifStack.Push(frame);
                continue;
            }

            if (line.Equals("endif", StringComparison.OrdinalIgnoreCase))
            {
                if (ifStack.Count == 0)
                    throw new FormatException($"{sourceName}:{sourceLine} endif 没有匹配的 if");

                IfFrame frame = ifStack.Pop();
                int afterEndIf = instructions.Count;

                DialogueInstruction ifInst = instructions[frame.IfIndex];
                if (ifInst.IfJumpIfFalseIndex < 0)
                {
                    ifInst.IfJumpIfFalseIndex = afterEndIf;
                    instructions[frame.IfIndex] = ifInst;
                }

                if (frame.ElseJumpIndex >= 0)
                    instructions[frame.ElseJumpIndex].JumpTargetIndex = afterEndIf;

                continue;
            }

            if (line.Equals("end", StringComparison.OrdinalIgnoreCase))
            {
                instructions.Add(new DialogueInstruction
                {
                    Op = DialogueOp.End,
                    SourceLine = sourceLine,
                });
                continue;
            }

            throw new FormatException($"{sourceName}:{sourceLine} 未识别指令：{line}");
        }

        if (ifStack.Count > 0)
        {
            int ifLine = instructions[ifStack.Peek().IfIndex].SourceLine;
            throw new FormatException($"{sourceName}:{ifLine} if 没有对应 endif");
        }

        // Resolve jumps & choice targets
        for (int i = 0; i < instructions.Count; i++)
        {
            DialogueInstruction inst = instructions[i];
            if (inst.Op == DialogueOp.Jump)
            {
                if (inst.JumpLabel == "__patch__")
                    continue;

                inst.JumpTargetIndex = ResolveTargetIndex(labels, inst.JumpLabel!, sourceName, inst.SourceLine, i + 1);
            }

            if (inst.Op == DialogueOp.Choice && inst.ChoiceOptions != null)
            {
                foreach (DialogueChoiceOption opt in inst.ChoiceOptions)
                {
                    opt.TargetIndex = ResolveChoiceTargetIndex(labels, opt.Target, i + 1, sourceName, inst.SourceLine);
                }
            }
        }

        return new DialogueScript
        {
            SourceName = sourceName,
            Instructions = instructions,
            Labels = labels,
        };
    }

    private static int ResolveTargetIndex(Dictionary<string, int> labels, string target, string sourceName, int sourceLine, int fallbackNextIndex)
    {
        if (target.Equals(ContinueTarget, StringComparison.OrdinalIgnoreCase))
            return fallbackNextIndex;
        if (target.Equals(EndTarget, StringComparison.OrdinalIgnoreCase))
            return -2;
        if (!labels.TryGetValue(target, out int index))
            throw new FormatException($"{sourceName}:{sourceLine} 未找到 label: {target}");
        return index;
    }

    private static int ResolveChoiceTargetIndex(Dictionary<string, int> labels, string target, int fallbackNextIndex, string sourceName, int sourceLine)
    {
        if (target.Equals(ContinueTarget, StringComparison.OrdinalIgnoreCase))
            return fallbackNextIndex;
        if (target.Equals(EndTarget, StringComparison.OrdinalIgnoreCase))
            return -2;
        if (!labels.TryGetValue(target, out int index))
            throw new FormatException($"{sourceName}:{sourceLine} 未找到 label: {target}");
        return index;
    }

    private static DialogueText ParseText(string token)
    {
        token = token.Trim();
        if (token.StartsWith("@", StringComparison.Ordinal))
            return DialogueText.Loc(token[1..]);

        if (token.StartsWith("\"", StringComparison.Ordinal) && token.EndsWith("\"", StringComparison.Ordinal) && token.Length >= 2)
            return DialogueText.Literal(Unescape(token[1..^1]));

        return DialogueText.Literal(token);
    }

    private static object? ParseValue(string token)
    {
        token = token.Trim();
        if (token.Equals("null", StringComparison.OrdinalIgnoreCase))
            return null;
        if (token.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (token.Equals("false", StringComparison.OrdinalIgnoreCase))
            return false;
        if (int.TryParse(token, out int i))
            return i;
        if (double.TryParse(token, out double d))
            return d;
        if (token.StartsWith("\"", StringComparison.Ordinal) && token.EndsWith("\"", StringComparison.Ordinal) && token.Length >= 2)
            return Unescape(token[1..^1]);
        return token;
    }

    private static string ParseCallArg(string token)
    {
        token = token.Trim();
        if (token.StartsWith("\"", StringComparison.Ordinal) && token.EndsWith("\"", StringComparison.Ordinal) && token.Length >= 2)
            return Unescape(token[1..^1]);
        return token;
    }

    private static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\\", "\\");

    private static List<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && char.IsWhiteSpace(line[i]))
                i++;
            if (i >= line.Length)
                break;

            if (line[i] == '"')
            {
                int start = i;
                i++; // skip "
                bool escaped = false;
                while (i < line.Length)
                {
                    char c = line[i++];
                    if (escaped)
                    {
                        escaped = false;
                        continue;
                    }
                    if (c == '\\')
                    {
                        escaped = true;
                        continue;
                    }
                    if (c == '"')
                        break;
                }
                tokens.Add(line[start..i]);
                continue;
            }

            int j = i;
            while (j < line.Length && !char.IsWhiteSpace(line[j]))
                j++;
            tokens.Add(line[i..j]);
            i = j;
        }
        return tokens;
    }

    private readonly record struct IfFrame(int IfIndex, int ElseJumpIndex = -1);
}
