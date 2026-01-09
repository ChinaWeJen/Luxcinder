import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/flow/flow_asset_io.dart';
import 'flow_script_open_args.dart';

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

  @override
  void initState() {
    super.initState();
    _filePath = widget.args.filePath;
    _load();
    _controller.addListener(() {
      if (!_loading) setState(() => _dirty = true);
    });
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

  @override
  Widget build(BuildContext context) {
    final title = _filePath == null ? '新建脚本' : '编辑脚本';
    return Scaffold(
      appBar: AppBar(
        title: Text(title),
        actions: [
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
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.all(12),
                    child: TextField(
                      controller: _controller,
                      expands: true,
                      maxLines: null,
                      minLines: null,
                      style: const TextStyle(
                        fontFamily: 'monospace',
                        fontSize: 13,
                      ),
                      decoration: InputDecoration(
                        border: const OutlineInputBorder(),
                        labelText: _filePath ?? '未保存',
                      ),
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
            ),
    );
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

      await FlowAssetIO.saveScriptText(filePath: p, text: _controller.text);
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
