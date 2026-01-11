import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/dialogue/dialogue_command.dart';
import '../../core/dialogue/dialogue_file_io.dart';
import 'editor_controller.dart';
import 'editor_open_args.dart';

class EditorPage extends ConsumerStatefulWidget {
  const EditorPage({super.key, required this.args});

  final EditorOpenArgs args;

  @override
  ConsumerState<EditorPage> createState() => _EditorPageState();
}

class _EditorPageState extends ConsumerState<EditorPage> {
  final _titleController = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      await ref.read(editorControllerProvider.notifier).open(widget.args);
    });
  }

  @override
  void dispose() {
    _titleController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final state = ref.watch(editorControllerProvider);
    final notifier = ref.read(editorControllerProvider.notifier);
    final doc = state.document;

    if (doc != null && _titleController.text != doc.title) {
      _titleController.text = doc.title;
      _titleController.selection = TextSelection.collapsed(
        offset: _titleController.text.length,
      );
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(state.filePath == null ? '新建对话' : '编辑对话'),
        actions: [
          IconButton(
            tooltip: '添加对白',
            onPressed: doc == null || state.readOnly ? null : notifier.addSay,
            icon: const Icon(Icons.record_voice_over),
          ),
          IconButton(
            tooltip: '添加调用',
            onPressed: doc == null || state.readOnly ? null : notifier.addCall,
            icon: const Icon(Icons.bolt),
          ),
          IconButton(
            tooltip: '保存',
            onPressed: doc == null || state.isSaving || state.readOnly
                ? null
                : () async {
                    var path = state.filePath;
                    if (path == null) {
                      final stem = await _askFileStem(
                        context,
                        initial: doc.title,
                      );
                      if (stem == null) return;
                      path = DialogueFileIO.resolveDefaultPath(
                        workspaceRoot: state.workspaceRoot,
                        fileStem: stem,
                      );
                    }
                    await notifier.saveAs(path);
                    if (!context.mounted) return;
                    ScaffoldMessenger.of(
                      context,
                    ).showSnackBar(SnackBar(content: Text('已保存：$path')));
                  },
            icon: state.isSaving
                ? const SizedBox.square(
                    dimension: 18,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Icon(Icons.save),
          ),
        ],
      ),
      body: doc == null
          ? Center(child: Text(state.errorMessage ?? '加载中...'))
          : Column(
              children: [
                if (state.errorMessage != null)
                  MaterialBanner(
                    content: Text(state.errorMessage!),
                    actions: [
                      TextButton(
                        onPressed: () => ScaffoldMessenger.of(
                          context,
                        ).hideCurrentMaterialBanner(),
                        child: const Text('关闭'),
                      ),
                    ],
                  ),
                Padding(
                  padding: const EdgeInsets.all(12),
                  child: TextField(
                    controller: _titleController,
                    decoration: const InputDecoration(labelText: '标题'),
                    enabled: !state.readOnly,
                    onChanged: notifier.updateTitle,
                  ),
                ),
                Expanded(
                  child: state.readOnly
                      ? ListView.builder(
                          padding: const EdgeInsets.symmetric(horizontal: 12),
                          itemCount: doc.commands.length,
                          itemBuilder: (context, index) {
                            final cmd = doc.commands[index];
                            final selected = index == state.selectedIndex;
                            return Card(
                              key: ValueKey('cmd_${index}_${cmd.type}'),
                              color: selected
                                  ? Theme.of(
                                      context,
                                    ).colorScheme.secondaryContainer
                                  : null,
                              child: ListTile(
                                title: Text(commandTitle(cmd)),
                                subtitle: Text(commandSubtitle(cmd)),
                                leading: Text('${index + 1}'),
                                selected: selected,
                                onTap: () => notifier.select(index),
                              ),
                            );
                          },
                        )
                      : ReorderableListView.builder(
                          padding: const EdgeInsets.symmetric(horizontal: 12),
                          itemCount: doc.commands.length,
                          onReorder: notifier.move,
                          itemBuilder: (context, index) {
                            final cmd = doc.commands[index];
                            final selected = index == state.selectedIndex;
                            return Card(
                              key: ValueKey('cmd_${index}_${cmd.type}'),
                              color: selected
                                  ? Theme.of(
                                      context,
                                    ).colorScheme.secondaryContainer
                                  : null,
                              child: ListTile(
                                title: Text(commandTitle(cmd)),
                                subtitle: Text(commandSubtitle(cmd)),
                                leading: Text('${index + 1}'),
                                trailing: const Icon(Icons.drag_handle),
                                selected: selected,
                                onTap: () => notifier.select(index),
                              ),
                            );
                          },
                        ),
                ),
                const Divider(height: 1),
                SizedBox(
                  height: 260,
                  child: Padding(
                    padding: const EdgeInsets.all(12),
                    child: _CommandEditor(
                      cmd: state.selectedIndex >= 0
                          ? doc.commands[state.selectedIndex]
                          : null,
                      readOnly: state.readOnly,
                      onUpdate: notifier.updateSelected,
                      onDelete: notifier.removeSelected,
                    ),
                  ),
                ),
              ],
            ),
    );
  }

  Future<String?> _askFileStem(
    BuildContext context, {
    required String initial,
  }) async {
    final controller = TextEditingController(
      text: initial.trim().isEmpty ? 'new_dialogue' : initial.trim(),
    );
    final result = await showDialog<String>(
      context: context,
      builder: (context) {
        return AlertDialog(
          title: const Text('保存为'),
          content: TextField(
            controller: controller,
            decoration: const InputDecoration(
              labelText: '文件名（不含扩展名）',
              hintText: '例如：intro_01（保存为 .dlg）',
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

String commandTitle(DialogueCommand cmd) {
  if (cmd is SayCommand) return '对白';
  if (cmd is CallCommand) return '调用';
  if (cmd is UnknownCommand) return '未知指令';
  return '指令';
}

String commandSubtitle(DialogueCommand cmd) {
  if (cmd is SayCommand) {
    final s = cmd.speaker.trim().isEmpty ? '（无说话人）' : cmd.speaker;
    final t = cmd.text.trim().isEmpty ? '（空文本）' : cmd.text;
    return '$s：$t';
  }
  if (cmd is CallCommand) {
    return cmd.target.trim().isEmpty ? '（未指定目标）' : cmd.target;
  }
  if (cmd is UnknownCommand) {
    return (cmd.json['type'] as String?) ?? 'unknown';
  }
  return cmd.type;
}

class _CommandEditor extends StatefulWidget {
  const _CommandEditor({
    required this.cmd,
    required this.readOnly,
    required this.onUpdate,
    required this.onDelete,
  });

  final DialogueCommand? cmd;
  final bool readOnly;
  final ValueChanged<DialogueCommand> onUpdate;
  final VoidCallback onDelete;

  @override
  State<_CommandEditor> createState() => _CommandEditorState();
}

class _CommandEditorState extends State<_CommandEditor> {
  final _speaker = TextEditingController();
  final _text = TextEditingController();
  final _target = TextEditingController();

  @override
  void dispose() {
    _speaker.dispose();
    _text.dispose();
    _target.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final cmd = widget.cmd;
    if (cmd == null) {
      return const Center(child: Text('选择一条指令以编辑'));
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                '编辑：${commandTitle(cmd)}',
                style: Theme.of(context).textTheme.titleMedium,
              ),
            ),
            IconButton(
              tooltip: '删除当前指令',
              onPressed: widget.readOnly ? null : widget.onDelete,
              icon: const Icon(Icons.delete_outline),
            ),
          ],
        ),
        const SizedBox(height: 8),
        Expanded(
          child: SingleChildScrollView(
            child: switch (cmd) {
              SayCommand(:final speaker, :final text) => _buildSay(
                speaker,
                text,
              ),
              CallCommand(:final target, :final args) => _buildCall(
                target,
                args,
              ),
              UnknownCommand() => const Text('未知指令暂不支持编辑（会原样保存）。'),
              _ => const Text('未知指令暂不支持编辑（会原样保存）。'),
            },
          ),
        ),
      ],
    );
  }

  Widget _buildSay(String speaker, String text) {
    if (_speaker.text != speaker) _speaker.text = speaker;
    if (_text.text != text) _text.text = text;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _speaker,
          decoration: const InputDecoration(labelText: '说话人'),
          enabled: !widget.readOnly,
          onChanged: (v) {
            final current = widget.cmd;
            if (current is! SayCommand) return;
            widget.onUpdate(current.copyWith(speaker: v));
          },
        ),
        const SizedBox(height: 8),
        TextField(
          controller: _text,
          decoration: const InputDecoration(labelText: '文本'),
          minLines: 3,
          maxLines: 6,
          enabled: !widget.readOnly,
          onChanged: (v) {
            final current = widget.cmd;
            if (current is! SayCommand) return;
            widget.onUpdate(current.copyWith(text: v));
          },
        ),
      ],
    );
  }

  Widget _buildCall(String target, Map<String, Object?> args) {
    if (_target.text != target) _target.text = target;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _target,
          enabled: !widget.readOnly,
          decoration: const InputDecoration(labelText: '调用目标（例如：Quest.Start）'),
          onChanged: (v) {
            final current = widget.cmd;
            if (current is! CallCommand) return;
            widget.onUpdate(current.copyWith(target: v));
          },
        ),
        const SizedBox(height: 8),
        Text(
          '参数（JSON）：${args.isEmpty ? '{}' : args}',
          style: Theme.of(context).textTheme.bodySmall,
        ),
        const SizedBox(height: 6),
        Text(
          '提示：这一版先不做参数编辑器；后续会换成结构化表单 + 自动补全。',
          style: Theme.of(context).textTheme.bodySmall,
        ),
      ],
    );
  }
}
