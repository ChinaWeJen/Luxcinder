import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/flow/flow_asset_io.dart';
import '../../../core/flow/luxflow_codec.dart';
import '../../../core/flow/luxflow_script.dart';
import 'flow_script_open_args.dart';

enum _ScriptEditMode { event, text }

class FlowScriptEditorPage extends ConsumerStatefulWidget {
  const FlowScriptEditorPage({super.key, required this.args});

  final FlowScriptOpenArgs args;

  @override
  ConsumerState<FlowScriptEditorPage> createState() =>
      _FlowScriptEditorPageState();
}

class _FlowScriptEditorPageState extends ConsumerState<FlowScriptEditorPage> {
  final _controller = TextEditingController();

  String? _filePath;
  bool _loading = true;
  bool _saving = false;
  bool _dirty = false;
  String? _errorMessage;

  _ScriptEditMode _mode = _ScriptEditMode.event;
  LuxFlowScript _script = const LuxFlowScript(nodes: []);
  List<LuxFlowLintIssue> _lintIssues = const [];
  int _selectedIndex = -1;

  @override
  void initState() {
    super.initState();
    _filePath = widget.args.filePath;
    _load();
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _errorMessage = null;
      _dirty = false;
    });

    try {
      final p = _filePath;
      if (p == null) {
        _controller.text = _defaultTemplate();
      } else {
        _controller.text = await FlowAssetIO.loadScriptText(p);
      }

      _tryEnterEventModeFromText();
      setState(() => _loading = false);
    } catch (e) {
      setState(() {
        _loading = false;
        _errorMessage = '打开失败：$e';
      });
    }
  }

  String _defaultTemplate() {
    return [
      '# New flow script',
      '',
      'label start',
      'say "（TODO）"',
      'end',
      '',
    ].join('\n');
  }

  void _tryEnterEventModeFromText() {
    final parsed = LuxFlowCodec.parse(_controller.text);
    final issues = LuxFlowCodec.lint(parsed.script);
    final hasUnknown = issues.any((i) => i.message.startsWith('存在未知指令'));

    if (parsed.hasUnsupported || hasUnknown) {
      _mode = _ScriptEditMode.text;
      _script = parsed.script;
      _lintIssues = issues;
      _selectedIndex = -1;
      _errorMessage = '脚本包含编辑器暂不支持的指令，已切换到文本模式。';
      return;
    }

    _mode = _ScriptEditMode.event;
    _script = parsed.script;
    _lintIssues = issues;
    _selectedIndex = _script.nodes.isEmpty ? -1 : 0;
    _errorMessage = null;
  }

  @override
  Widget build(BuildContext context) {
    final title = _filePath == null ? '新建脚本' : '编辑脚本';
    return Scaffold(
      appBar: AppBar(
        title: Text(title),
        actions: [
          if (!_loading)
            _ModeMenu(value: _mode, onChanged: (next) => _setMode(next)),
          IconButton(
            tooltip: '保存',
            onPressed: _saving ? null : _save,
            icon: _saving
                ? const SizedBox.square(
                    dimension: 18,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Icon(Icons.save),
          ),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : _mode == _ScriptEditMode.text
          ? _buildTextMode(context)
          : _buildEventMode(context),
    );
  }

  void _setMode(_ScriptEditMode next) {
    if (next == _mode) return;
    if (next == _ScriptEditMode.event) {
      final parsed = LuxFlowCodec.parse(_controller.text);
      final issues = LuxFlowCodec.lint(parsed.script);
      final hasUnknown = issues.any((i) => i.message.startsWith('存在未知指令'));
      if (parsed.hasUnsupported || hasUnknown) {
        setState(() {
          _mode = _ScriptEditMode.text;
          _errorMessage = '脚本包含编辑器暂不支持的指令，无法进入事件模式。';
        });
        return;
      }

      setState(() {
        _mode = _ScriptEditMode.event;
        _script = parsed.script;
        _lintIssues = issues;
        _selectedIndex = _script.nodes.isEmpty ? -1 : 0;
        _errorMessage = null;
      });
      return;
    }

    setState(() => _mode = next);
  }

  Widget _buildTextMode(BuildContext context) {
    return Column(
      children: [
        if (_errorMessage != null)
          MaterialBanner(
            content: Text(_errorMessage!),
            actions: [
              TextButton(
                onPressed: () => setState(() => _errorMessage = null),
                child: const Text('关闭'),
              ),
            ],
          ),
        Expanded(
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: TextField(
              controller: _controller,
              expands: true,
              maxLines: null,
              minLines: null,
              style: const TextStyle(fontFamily: 'monospace', fontSize: 13),
              decoration: InputDecoration(
                border: const OutlineInputBorder(),
                labelText: _filePath ?? '未保存',
              ),
              onChanged: (_) => setState(() => _dirty = true),
            ),
          ),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(12, 0, 12, 12),
          child: Row(
            children: [
              Expanded(
                child: Text(
                  _dirty ? '未保存更改' : '已保存',
                  style: Theme.of(context).textTheme.bodySmall,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildEventMode(BuildContext context) {
    final issues = _lintIssues;
    return Column(
      children: [
        if (issues.isNotEmpty)
          MaterialBanner(
            content: Text('Lint：${issues.first.message}（共 ${issues.length} 条）'),
            actions: [
              TextButton(
                onPressed: () => setState(() => _mode = _ScriptEditMode.text),
                child: const Text('切到文本查看'),
              ),
            ],
          ),
        Padding(
          padding: const EdgeInsets.all(12),
          child: Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              FilledButton.icon(
                onPressed: _addSay,
                icon: const Icon(Icons.record_voice_over),
                label: const Text('对白'),
              ),
              FilledButton.icon(
                onPressed: _addChoice,
                icon: const Icon(Icons.list),
                label: const Text('选项'),
              ),
              FilledButton.icon(
                onPressed: _addIf,
                icon: const Icon(Icons.alt_route),
                label: const Text('If'),
              ),
              FilledButton.icon(
                onPressed: _addJump,
                icon: const Icon(Icons.turn_right),
                label: const Text('Jump'),
              ),
              FilledButton.icon(
                onPressed: _addCall,
                icon: const Icon(Icons.bolt),
                label: const Text('Call'),
              ),
              OutlinedButton.icon(
                onPressed: _addLabel,
                icon: const Icon(Icons.label_outline),
                label: const Text('Label'),
              ),
              OutlinedButton.icon(
                onPressed: _addSet,
                icon: const Icon(Icons.tune),
                label: const Text('Set'),
              ),
              OutlinedButton.icon(
                onPressed: _addEnd,
                icon: const Icon(Icons.stop_circle_outlined),
                label: const Text('End'),
              ),
            ],
          ),
        ),
        Expanded(
          child: Row(
            children: [
              Expanded(
                flex: 3,
                child: ReorderableListView.builder(
                  padding: const EdgeInsets.fromLTRB(12, 0, 12, 12),
                  itemCount: _script.nodes.length,
                  onReorder: _moveNode,
                  itemBuilder: (context, index) {
                    final n = _script.nodes[index];
                    final selected = index == _selectedIndex;
                    return Card(
                      key: ValueKey('node_${index}_${n.type}'),
                      color: selected
                          ? Theme.of(context).colorScheme.secondaryContainer
                          : null,
                      child: ListTile(
                        title: Text(_nodeTitle(n)),
                        subtitle: Text(_nodeSubtitle(n)),
                        leading: Text('${index + 1}'),
                        trailing: const Icon(Icons.drag_handle),
                        selected: selected,
                        onTap: () => setState(() => _selectedIndex = index),
                      ),
                    );
                  },
                ),
              ),
              const VerticalDivider(width: 1),
              Expanded(
                flex: 2,
                child: Padding(
                  padding: const EdgeInsets.all(12),
                  child: _NodeEditor(
                    node:
                        _selectedIndex >= 0 &&
                            _selectedIndex < _script.nodes.length
                        ? _script.nodes[_selectedIndex]
                        : null,
                    onUpdate: _updateSelected,
                    onDelete: _deleteSelected,
                  ),
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }

  void _setScript(LuxFlowScript next) {
    _script = next;
    _lintIssues = LuxFlowCodec.lint(next);
    _dirty = true;
  }

  void _addNode(LuxFlowNode node) {
    final next = [..._script.nodes, node];
    setState(() {
      _setScript(_script.copyWith(nodes: next));
      _selectedIndex = next.length - 1;
    });
  }

  void _addLabel() => _addNode(const LuxFlowLabel('start'));

  void _addSay() => _addNode(const LuxFlowSay(text: '（TODO）'));

  void _addCall() => _addNode(const LuxFlowCall(name: 'close'));

  void _addJump() => _addNode(const LuxFlowJump('start'));

  void _addSet() => _addNode(const LuxFlowSet(name: 'flag', value: 'true'));

  void _addIf() => _addNode(const LuxFlowIf('mission.accepted "Siay_Help"'));

  void _addChoice() => _addNode(
    LuxFlowChoice(
      options: const [
        LuxFlowChoiceOption(text: '选项A', target: 'continue'),
        LuxFlowChoiceOption(text: '选项B', target: 'end'),
      ],
    ),
  );

  void _addEnd() => _addNode(const LuxFlowEnd());

  void _moveNode(int oldIndex, int newIndex) {
    final nodes = [..._script.nodes];
    final adjustedNewIndex = newIndex > oldIndex ? newIndex - 1 : newIndex;
    if (oldIndex < 0 || oldIndex >= nodes.length) return;
    if (adjustedNewIndex < 0 || adjustedNewIndex >= nodes.length) return;
    final item = nodes.removeAt(oldIndex);
    nodes.insert(adjustedNewIndex, item);

    final selected = _selectedIndex;
    var nextSelected = selected;
    if (selected == oldIndex) {
      nextSelected = adjustedNewIndex;
    } else if (oldIndex < selected && adjustedNewIndex >= selected) {
      nextSelected = selected - 1;
    } else if (oldIndex > selected && adjustedNewIndex <= selected) {
      nextSelected = selected + 1;
    }

    setState(() {
      _setScript(_script.copyWith(nodes: nodes));
      _selectedIndex = nextSelected;
    });
  }

  void _deleteSelected() {
    final idx = _selectedIndex;
    if (idx < 0 || idx >= _script.nodes.length) return;
    final next = [..._script.nodes]..removeAt(idx);
    setState(() {
      _setScript(_script.copyWith(nodes: next));
      _selectedIndex = next.isEmpty ? -1 : idx.clamp(0, next.length - 1);
    });
  }

  void _updateSelected(LuxFlowNode node) {
    final idx = _selectedIndex;
    if (idx < 0 || idx >= _script.nodes.length) return;
    final next = [..._script.nodes];
    next[idx] = node;
    setState(() => _setScript(_script.copyWith(nodes: next)));
  }

  String _nodeTitle(LuxFlowNode n) {
    return switch (n) {
      LuxFlowLabel() => 'Label',
      LuxFlowSay() => '对白',
      LuxFlowChoice() => '选项',
      LuxFlowIf() => 'If',
      LuxFlowElse() => 'Else',
      LuxFlowEndIf() => 'EndIf',
      LuxFlowJump() => 'Jump',
      LuxFlowCall() => 'Call',
      LuxFlowSet() => 'Set',
      LuxFlowEnd() => 'End',
      LuxFlowComment() => '注释',
      LuxFlowUnknown() => '未知',
    };
  }

  String _nodeSubtitle(LuxFlowNode n) {
    return switch (n) {
      LuxFlowLabel(:final name) => name,
      LuxFlowSay(:final speaker, :final text) =>
        '${(speaker == null || speaker.trim().isEmpty) ? '（无说话人）' : speaker}：${text.trim().isEmpty ? '（空文本）' : text}',
      LuxFlowChoice(:final options) => '选项数：${options.length}',
      LuxFlowIf(:final condition) => condition,
      LuxFlowJump(:final target) => target,
      LuxFlowCall(:final name, :final args) =>
        args.isEmpty ? name : '$name (${args.length})',
      LuxFlowSet(:final name, :final value) => '$name = $value',
      LuxFlowComment(:final text) => text,
      LuxFlowUnknown(:final rawLine) => rawLine.trim(),
      _ => n.type,
    };
  }

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _errorMessage = null;
    });

    try {
      var p = _filePath;
      if (p == null) {
        final stem = await _askFileStem(context, initial: 'new_flow');
        if (!mounted) return;
        if (stem == null) {
          setState(() => _saving = false);
          return;
        }
        p = FlowAssetIO.resolveDefaultScriptPath(
          workspaceRoot: widget.args.workspaceRoot,
          fileStem: stem,
        );
      }

      var outText = _controller.text;
      if (_mode == _ScriptEditMode.event) {
        final issues = LuxFlowCodec.lint(_script);
        if (issues.isNotEmpty) {
          setState(() {
            _saving = false;
            _errorMessage = '保存失败：Lint 未通过：${issues.first.message}';
          });
          return;
        }
        outText = LuxFlowCodec.encode(_script);
        _controller.text = outText;
      }

      await FlowAssetIO.saveScriptText(filePath: p, text: outText);
      if (!mounted) return;
      setState(() {
        _filePath = p;
        _saving = false;
        _dirty = false;
      });
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text('已保存：$p')));
    } catch (e) {
      setState(() {
        _saving = false;
        _errorMessage = '保存失败：$e';
      });
    }
  }

  Future<String?> _askFileStem(
    BuildContext context, {
    required String initial,
  }) async {
    final controller = TextEditingController(text: initial);
    final result = await showDialog<String>(
      context: context,
      builder: (context) {
        return AlertDialog(
          title: const Text('保存为'),
          content: TextField(
            controller: controller,
            decoration: const InputDecoration(
              labelText: '文件名（不含扩展名）',
              hintText: '例如：siay_main（保存为 .luxflow）',
            ),
            autofocus: true,
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.of(context).pop(),
              child: const Text('取消'),
            ),
            FilledButton(
              onPressed: () => Navigator.of(context).pop(controller.text),
              child: const Text('确定'),
            ),
          ],
        );
      },
    );
    final stem = result?.trim();
    if (stem == null || stem.isEmpty) return null;
    return stem;
  }
}

class _ModeMenu extends StatelessWidget {
  const _ModeMenu({required this.value, required this.onChanged});

  final _ScriptEditMode value;
  final ValueChanged<_ScriptEditMode> onChanged;

  @override
  Widget build(BuildContext context) {
    return PopupMenuButton<_ScriptEditMode>(
      tooltip: '切换编辑模式',
      icon: Icon(value == _ScriptEditMode.event ? Icons.list_alt : Icons.code),
      onSelected: onChanged,
      itemBuilder: (context) {
        return const [
          PopupMenuItem(
            value: _ScriptEditMode.event,
            child: ListTile(leading: Icon(Icons.list_alt), title: Text('事件模式')),
          ),
          PopupMenuItem(
            value: _ScriptEditMode.text,
            child: ListTile(leading: Icon(Icons.code), title: Text('文本模式')),
          ),
        ];
      },
    );
  }
}

class _NodeEditor extends StatefulWidget {
  const _NodeEditor({
    required this.node,
    required this.onUpdate,
    required this.onDelete,
  });

  final LuxFlowNode? node;
  final ValueChanged<LuxFlowNode> onUpdate;
  final VoidCallback onDelete;

  @override
  State<_NodeEditor> createState() => _NodeEditorState();
}

class _NodeEditorState extends State<_NodeEditor> {
  final _a = TextEditingController();
  final _b = TextEditingController();

  @override
  void dispose() {
    _a.dispose();
    _b.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final node = widget.node;
    if (node == null) {
      return const Center(child: Text('选择一条指令以编辑'));
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                '编辑：${node.type}',
                style: Theme.of(context).textTheme.titleMedium,
              ),
            ),
            IconButton(
              tooltip: '删除当前指令',
              onPressed: widget.onDelete,
              icon: const Icon(Icons.delete_outline),
            ),
          ],
        ),
        const SizedBox(height: 8),
        Expanded(
          child: SingleChildScrollView(
            child: switch (node) {
              LuxFlowLabel(:final name) => _editSingle(
                label: 'label 名称',
                value: name,
                onChanged: (v) => widget.onUpdate(LuxFlowLabel(v)),
              ),
              LuxFlowSay(:final speaker, :final text) => _editTwo(
                labelA: '说话人（可选）',
                valueA: speaker ?? '',
                labelB: '文本（可写 @LocKey 或 纯文本，不需要引号）',
                valueB: text,
                minLinesB: 3,
                onChanged: (a, b) => widget.onUpdate(
                  LuxFlowSay(
                    speaker: a.trim().isEmpty ? null : a,
                    text: _normalizeTextInput(b),
                  ),
                ),
              ),
              LuxFlowCall(:final name, :final args) => _editTwo(
                labelA: 'call 名称',
                valueA: name,
                labelB: '参数（空格分隔，支持引号）',
                valueB: args.join(' '),
                minLinesB: 2,
                onChanged: (a, b) =>
                    widget.onUpdate(LuxFlowCall(name: a, args: _splitArgs(b))),
              ),
              LuxFlowJump(:final target) => _editSingle(
                label: 'jump 目标 label（或 continue/end）',
                value: target,
                onChanged: (v) => widget.onUpdate(LuxFlowJump(v)),
              ),
              LuxFlowIf(:final condition) => _editSingle(
                label: 'if 条件（原样）',
                value: condition,
                onChanged: (v) => widget.onUpdate(LuxFlowIf(v)),
              ),
              LuxFlowSet(:final name, :final value) => _editTwo(
                labelA: '变量名',
                valueA: name,
                labelB: '值（原样，支持引号）',
                valueB: value,
                minLinesB: 1,
                onChanged: (a, b) => widget.onUpdate(
                  LuxFlowSet(name: a, value: _normalizeScalarInput(b)),
                ),
              ),
              LuxFlowChoice(:final options) => _editChoice(options),
              LuxFlowElse() => const Text('else 无参数'),
              LuxFlowEndIf() => const Text('endif 无参数'),
              LuxFlowEnd() => const Text('end 无参数'),
              LuxFlowComment(:final text) => _editSingle(
                label: '注释内容（不含 #）',
                value: text.trim(),
                onChanged: (v) => widget.onUpdate(LuxFlowComment(v)),
              ),
              LuxFlowUnknown(:final rawLine) => Text('未知指令：$rawLine'),
            },
          ),
        ),
      ],
    );
  }

  Widget _editSingle({
    required String label,
    required String value,
    required ValueChanged<String> onChanged,
  }) {
    if (_a.text != value) _a.text = value;
    return TextField(
      controller: _a,
      decoration: InputDecoration(labelText: label),
      onChanged: onChanged,
    );
  }

  Widget _editTwo({
    required String labelA,
    required String valueA,
    required String labelB,
    required String valueB,
    required int minLinesB,
    required void Function(String a, String b) onChanged,
  }) {
    if (_a.text != valueA) _a.text = valueA;
    if (_b.text != valueB) _b.text = valueB;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _a,
          decoration: InputDecoration(labelText: labelA),
          onChanged: (v) => onChanged(v, _b.text),
        ),
        const SizedBox(height: 8),
        TextField(
          controller: _b,
          decoration: InputDecoration(labelText: labelB),
          minLines: minLinesB,
          maxLines: minLinesB + 3,
          onChanged: (v) => onChanged(_a.text, v),
        ),
      ],
    );
  }

  Widget _editChoice(List<LuxFlowChoiceOption> options) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                '选项（${options.length}）',
                style: Theme.of(context).textTheme.titleSmall,
              ),
            ),
            FilledButton.icon(
              onPressed: () {
                final next = [
                  ...options,
                  const LuxFlowChoiceOption(text: '新选项', target: 'continue'),
                ];
                widget.onUpdate(LuxFlowChoice(options: next));
              },
              icon: const Icon(Icons.add),
              label: const Text('添加'),
            ),
          ],
        ),
        const SizedBox(height: 8),
        for (var i = 0; i < options.length; i++)
          _ChoiceOptionEditor(
            key: ValueKey('opt_$i'),
            index: i,
            option: options[i],
            onChanged: (opt) {
              final next = [...options];
              next[i] = opt;
              widget.onUpdate(LuxFlowChoice(options: next));
            },
            onDelete: () {
              final next = [...options]..removeAt(i);
              widget.onUpdate(LuxFlowChoice(options: next));
            },
          ),
      ],
    );
  }

  String _normalizeTextInput(String raw) {
    final t = raw.trim();
    if (t.startsWith('@')) return t;
    return _normalizeQuotedString(t);
  }

  String _normalizeScalarInput(String raw) =>
      _normalizeQuotedString(raw.trim());

  String _normalizeQuotedString(String t) {
    if (t.length >= 2 && t.startsWith('"') && t.endsWith('"')) {
      return _unescape(t.substring(1, t.length - 1));
    }
    return t;
  }

  String _unescape(String s) => s
      .replaceAll('\\n', '\n')
      .replaceAll('\\t', '\t')
      .replaceAll('\\"', '"')
      .replaceAll('\\\\', '\\');

  List<String> _splitArgs(String raw) {
    final t = raw.trim();
    if (t.isEmpty) return const [];
    final tokens = <String>[];
    var i = 0;
    while (i < t.length) {
      while (i < t.length && t.codeUnitAt(i) <= 0x20) {
        i++;
      }
      if (i >= t.length) break;
      if (t[i] == '"') {
        final start = i;
        i++;
        var escaped = false;
        while (i < t.length) {
          final c = t[i];
          i++;
          if (escaped) {
            escaped = false;
            continue;
          }
          if (c == r'\') {
            escaped = true;
            continue;
          }
          if (c == '"') break;
        }
        tokens.add(_normalizeQuotedString(t.substring(start, i)));
        continue;
      }
      var j = i;
      while (j < t.length && t.codeUnitAt(j) > 0x20) {
        j++;
      }
      tokens.add(_normalizeQuotedString(t.substring(i, j)));
      i = j;
    }

    return tokens;
  }
}

class _ChoiceOptionEditor extends StatefulWidget {
  const _ChoiceOptionEditor({
    super.key,
    required this.index,
    required this.option,
    required this.onChanged,
    required this.onDelete,
  });

  final int index;
  final LuxFlowChoiceOption option;
  final ValueChanged<LuxFlowChoiceOption> onChanged;
  final VoidCallback onDelete;

  @override
  State<_ChoiceOptionEditor> createState() => _ChoiceOptionEditorState();
}

class _ChoiceOptionEditorState extends State<_ChoiceOptionEditor> {
  final _text = TextEditingController();
  final _target = TextEditingController();

  @override
  void dispose() {
    _text.dispose();
    _target.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final opt = widget.option;
    if (_text.text != opt.text) _text.text = opt.text;
    if (_target.text != opt.target) _target.text = opt.target;

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Expanded(child: Text('选项 ${widget.index + 1}')),
                IconButton(
                  tooltip: '删除该选项',
                  onPressed: widget.onDelete,
                  icon: const Icon(Icons.delete_outline),
                ),
              ],
            ),
            TextField(
              controller: _text,
              decoration: const InputDecoration(
                labelText: '文本（可写 @LocKey 或 纯文本，不需要引号）',
              ),
              onChanged: (v) => widget.onChanged(opt.copyWith(text: v.trim())),
            ),
            const SizedBox(height: 8),
            TextField(
              controller: _target,
              decoration: const InputDecoration(
                labelText: '目标（label / continue / end）',
              ),
              onChanged: (v) =>
                  widget.onChanged(opt.copyWith(target: v.trim())),
            ),
          ],
        ),
      ),
    );
  }
}
