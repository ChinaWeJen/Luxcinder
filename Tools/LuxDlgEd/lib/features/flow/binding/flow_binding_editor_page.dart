import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/flow/flow_asset_io.dart';
import '../../../core/flow/flow_binding.dart';
import '../script/flow_script_open_args.dart';
import 'flow_binding_open_args.dart';

class FlowBindingEditorPage extends ConsumerStatefulWidget {
  const FlowBindingEditorPage({super.key, required this.args});

  final FlowBindingOpenArgs args;

  @override
  ConsumerState<FlowBindingEditorPage> createState() =>
      _FlowBindingEditorPageState();
}

class _FlowBindingEditorPageState extends ConsumerState<FlowBindingEditorPage> {
  FlowBindingFile? _file;
  bool _loading = true;
  bool _saving = false;
  bool _dirty = false;
  String? _errorMessage;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _errorMessage = null;
      _dirty = false;
    });

    try {
      final f = await FlowAssetIO.loadBinding(widget.args.filePath);
      setState(() {
        _file = f;
        _loading = false;
      });
    } catch (e) {
      final npcId = _guessNpcId(widget.args.filePath);
      if (npcId != null) {
        setState(() {
          _file = FlowBindingFile.emptyNpc(npcId);
          _loading = false;
          _errorMessage = '未找到绑定文件，已创建空模板（保存后生效）。';
          _dirty = true;
        });
      } else {
        setState(() {
          _loading = false;
          _errorMessage = '打开失败：$e';
        });
      }
    }
  }

  String? _guessNpcId(String path) {
    final parts = path.replaceAll('\\', '/').split('/');
    if (parts.isEmpty) return null;
    final file = parts.last;
    if (!file.endsWith('.json')) return null;
    final name = file.substring(0, file.length - '.json'.length).trim();
    return name.isEmpty ? null : name;
  }

  @override
  Widget build(BuildContext context) {
    final title = '绑定：${_file?.target.id ?? ''}';
    return Scaffold(
      appBar: AppBar(
        title: Text(title),
        actions: [
          IconButton(
            tooltip: '保存',
            onPressed: _loading || _saving ? null : _save,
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
          : _file == null
          ? Center(child: Text(_errorMessage ?? '无法加载绑定文件'))
          : Column(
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
                Padding(
                  padding: const EdgeInsets.all(12),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(
                          '${_file!.target.type}:${_file!.target.id}',
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                      ),
                      FilledButton.icon(
                        onPressed: _addNpcTalkBinding,
                        icon: const Icon(Icons.add),
                        label: const Text('添加 npcTalk'),
                      ),
                    ],
                  ),
                ),
                const Divider(height: 1),
                Expanded(
                  child: ListView.builder(
                    itemCount: _file!.bindings.length,
                    itemBuilder: (context, index) {
                      final b = _file!.bindings[index];
                      return _BindingCard(
                        binding: b,
                        onChanged: (next) => _updateBinding(index, next),
                        onDelete: () => _deleteBinding(index),
                        onOpenScript: () => _openScript(context, b),
                      );
                    },
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(12, 6, 12, 12),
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
            ),
    );
  }

  void _markDirty() {
    if (_dirty) return;
    setState(() => _dirty = true);
  }

  void _addNpcTalkBinding() {
    final f = _file;
    if (f == null) return;
    final id = '${f.target.id.toLowerCase()}.talk.${f.bindings.length + 1}';
    final next = [
      ...f.bindings,
      FlowBinding(
        id: id,
        trigger: const FlowTrigger(type: 'npcTalk'),
        entry: const FlowEntry(script: '', label: 'start'),
        presenter: const FlowPresenter(type: 'npcChat', defaultPortrait: null),
        priority: 0,
      ),
    ];
    setState(() => _file = f.copyWith(bindings: next));
    _markDirty();
  }

  void _updateBinding(int index, FlowBinding b) {
    final f = _file;
    if (f == null) return;
    final next = [...f.bindings];
    next[index] = b;
    setState(() => _file = f.copyWith(bindings: next));
    _markDirty();
  }

  void _deleteBinding(int index) {
    final f = _file;
    if (f == null) return;
    final next = [...f.bindings]..removeAt(index);
    setState(() => _file = f.copyWith(bindings: next));
    _markDirty();
  }

  void _openScript(BuildContext context, FlowBinding b) {
    final script = b.entry.script.trim();
    if (script.isEmpty) {
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('该绑定未设置 entry.script')));
      return;
    }

    final scriptPath = FlowAssetIO.resolveInWorkspace(
      workspaceRoot: widget.args.workspaceRoot,
      flowRelativePath: script,
    );
    context.push(
      '/flow/script',
      extra: FlowScriptOpenArgs(
        workspaceRoot: widget.args.workspaceRoot,
        filePath: scriptPath,
      ),
    );
  }

  Future<void> _save() async {
    final f = _file;
    if (f == null) return;
    setState(() {
      _saving = true;
      _errorMessage = null;
    });
    try {
      await FlowAssetIO.saveBinding(filePath: widget.args.filePath, file: f);
      setState(() {
        _saving = false;
        _dirty = false;
      });
      if (!mounted) return;
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text('已保存：${widget.args.filePath}')));
    } catch (e) {
      setState(() {
        _saving = false;
        _errorMessage = '保存失败：$e';
      });
    }
  }
}

class _BindingCard extends StatefulWidget {
  const _BindingCard({
    required this.binding,
    required this.onChanged,
    required this.onDelete,
    required this.onOpenScript,
  });

  final FlowBinding binding;
  final ValueChanged<FlowBinding> onChanged;
  final VoidCallback onDelete;
  final VoidCallback onOpenScript;

  @override
  State<_BindingCard> createState() => _BindingCardState();
}

class _BindingCardState extends State<_BindingCard> {
  final _id = TextEditingController();
  final _priority = TextEditingController();
  final _script = TextEditingController();
  final _label = TextEditingController();
  final _portrait = TextEditingController();

  @override
  void dispose() {
    _id.dispose();
    _priority.dispose();
    _script.dispose();
    _label.dispose();
    _portrait.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final b = widget.binding;
    if (_id.text != b.id) _id.text = b.id;
    if (_priority.text != b.priority.toString()) {
      _priority.text = b.priority.toString();
    }
    if (_script.text != b.entry.script) _script.text = b.entry.script;
    if (_label.text != b.entry.label) _label.text = b.entry.label;
    if (_portrait.text != (b.presenter.defaultPortrait ?? '')) {
      _portrait.text = b.presenter.defaultPortrait ?? '';
    }

    final subtitle = [
      b.trigger.type.isEmpty ? '（未设置 trigger）' : b.trigger.type,
      b.entry.script.isEmpty ? '（未设置脚本）' : b.entry.script,
    ].join(' · ');

    return Card(
      margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      child: ExpansionTile(
        title: Text(b.id.isEmpty ? '（未命名绑定）' : b.id),
        subtitle: Text(subtitle),
        childrenPadding: const EdgeInsets.fromLTRB(12, 0, 12, 12),
        children: [
          Row(
            children: [
              Expanded(
                child: TextField(
                  controller: _id,
                  decoration: const InputDecoration(labelText: 'id'),
                  onChanged: (v) => widget.onChanged(b.copyWith(id: v.trim())),
                ),
              ),
              const SizedBox(width: 12),
              SizedBox(
                width: 100,
                child: TextField(
                  controller: _priority,
                  decoration: const InputDecoration(labelText: 'priority'),
                  keyboardType: TextInputType.number,
                  onChanged: (v) {
                    final p = int.tryParse(v.trim()) ?? 0;
                    widget.onChanged(b.copyWith(priority: p));
                  },
                ),
              ),
            ],
          ),
          const SizedBox(height: 8),
          DropdownButtonFormField<String>(
            value: b.trigger.type.trim().isEmpty ? null : b.trigger.type,
            decoration: const InputDecoration(labelText: 'trigger.type'),
            items: const [
              DropdownMenuItem(value: 'npcTalk', child: Text('npcTalk')),
            ],
            onChanged: (v) {
              if (v == null) return;
              widget.onChanged(b.copyWith(trigger: FlowTrigger(type: v)));
            },
          ),
          const SizedBox(height: 8),
          TextField(
            controller: _script,
            decoration: const InputDecoration(
              labelText: 'entry.script（相对 Assets/Flow/）',
              hintText: 'Scripts/NPC/Siay/siay_main.luxflow',
            ),
            onChanged: (v) => widget.onChanged(
              b.copyWith(entry: b.entry.copyWith(script: v)),
            ),
          ),
          const SizedBox(height: 8),
          TextField(
            controller: _label,
            decoration: const InputDecoration(labelText: 'entry.label'),
            onChanged: (v) =>
                widget.onChanged(b.copyWith(entry: b.entry.copyWith(label: v))),
          ),
          const SizedBox(height: 8),
          DropdownButtonFormField<String>(
            value: b.presenter.type.trim().isEmpty ? null : b.presenter.type,
            decoration: const InputDecoration(labelText: 'presenter.type'),
            items: const [
              DropdownMenuItem(value: 'npcChat', child: Text('npcChat')),
            ],
            onChanged: (v) {
              if (v == null) return;
              widget.onChanged(
                b.copyWith(presenter: b.presenter.copyWith(type: v)),
              );
            },
          ),
          const SizedBox(height: 8),
          TextField(
            controller: _portrait,
            decoration: const InputDecoration(
              labelText: 'presenter.defaultPortrait（可选）',
            ),
            onChanged: (v) {
              final t = v.trim();
              widget.onChanged(
                b.copyWith(
                  presenter: b.presenter.copyWith(
                    defaultPortrait: t.isEmpty ? null : t,
                  ),
                ),
              );
            },
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              FilledButton.icon(
                onPressed: widget.onOpenScript,
                icon: const Icon(Icons.open_in_new),
                label: const Text('打开脚本'),
              ),
              const SizedBox(width: 8),
              OutlinedButton.icon(
                onPressed: widget.onDelete,
                icon: const Icon(Icons.delete_outline),
                label: const Text('删除'),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
