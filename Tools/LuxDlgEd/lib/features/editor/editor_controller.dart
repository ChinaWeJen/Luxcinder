import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/dialogue/dialogue_command.dart';
import '../../core/dialogue/dialogue_document.dart';
import '../../core/dialogue/dialogue_file_io.dart';
import 'editor_open_args.dart';
import 'editor_state.dart';

final editorControllerProvider =
    NotifierProvider.autoDispose<EditorController, EditorState>(
      EditorController.new,
    );

class EditorController extends Notifier<EditorState> {
  @override
  EditorState build() => EditorState.empty('');

  Future<void> open(EditorOpenArgs args) async {
    state = EditorState.empty(
      args.workspaceRoot,
    ).copyWith(filePath: args.filePath);

    try {
      if (args.filePath != null) {
        final doc = await DialogueFileIO.load(args.filePath!);
        final readOnly = doc.commands.any((c) => c is UnknownCommand);
        state = state.copyWith(
          document: doc,
          selectedIndex: doc.commands.isEmpty ? -1 : 0,
          readOnly: readOnly,
          errorMessage: readOnly ? '脚本包含当前编辑器不支持的指令，已进入只读模式（避免保存破坏脚本）。' : null,
        );
      } else {
        state = state.copyWith(document: DialogueDocument.empty());
      }
    } catch (e) {
      state = state.copyWith(errorMessage: '打开失败：$e');
    }
  }

  bool _ensureWritable() {
    if (!state.readOnly) return true;
    state = state.copyWith(errorMessage: '当前为只读模式，无法修改或保存。');
    return false;
  }

  void select(int index) {
    final doc = state.document;
    if (doc == null) return;
    if (index < 0 || index >= doc.commands.length) return;
    state = state.copyWith(selectedIndex: index);
  }

  void updateTitle(String title) {
    if (!_ensureWritable()) return;
    final doc = state.document;
    if (doc == null) return;
    state = state.copyWith(document: doc.copyWith(title: title), dirty: true);
  }

  void addSay() {
    if (!_ensureWritable()) return;
    final doc = state.document;
    if (doc == null) return;
    final next = [...doc.commands, const SayCommand(speaker: '', text: '')];
    state = state.copyWith(
      document: doc.copyWith(commands: next),
      selectedIndex: next.length - 1,
      dirty: true,
    );
  }

  void addCall() {
    if (!_ensureWritable()) return;
    final doc = state.document;
    if (doc == null) return;
    final next = [...doc.commands, const CallCommand(target: '', args: {})];
    state = state.copyWith(
      document: doc.copyWith(commands: next),
      selectedIndex: next.length - 1,
      dirty: true,
    );
  }

  void removeSelected() {
    if (!_ensureWritable()) return;
    final doc = state.document;
    final index = state.selectedIndex;
    if (doc == null) return;
    if (index < 0 || index >= doc.commands.length) return;
    final next = [...doc.commands]..removeAt(index);
    state = state.copyWith(
      document: doc.copyWith(commands: next),
      selectedIndex: next.isEmpty ? -1 : index.clamp(0, next.length - 1),
      dirty: true,
    );
  }

  void move(int oldIndex, int newIndex) {
    if (!_ensureWritable()) return;
    final doc = state.document;
    if (doc == null) return;
    final cmds = [...doc.commands];
    final adjustedNewIndex = newIndex > oldIndex ? newIndex - 1 : newIndex;
    if (oldIndex < 0 || oldIndex >= cmds.length) return;
    if (adjustedNewIndex < 0 || adjustedNewIndex >= cmds.length) return;
    final item = cmds.removeAt(oldIndex);
    cmds.insert(adjustedNewIndex, item);

    final selected = state.selectedIndex;
    var nextSelected = selected;
    if (selected == oldIndex) {
      nextSelected = adjustedNewIndex;
    } else if (oldIndex < selected && adjustedNewIndex >= selected) {
      nextSelected = selected - 1;
    } else if (oldIndex > selected && adjustedNewIndex <= selected) {
      nextSelected = selected + 1;
    }

    state = state.copyWith(
      document: doc.copyWith(commands: cmds),
      selectedIndex: nextSelected,
      dirty: true,
    );
  }

  void updateSelected(DialogueCommand cmd) {
    if (!_ensureWritable()) return;
    final doc = state.document;
    final index = state.selectedIndex;
    if (doc == null) return;
    if (index < 0 || index >= doc.commands.length) return;
    final next = [...doc.commands];
    next[index] = cmd;
    state = state.copyWith(document: doc.copyWith(commands: next), dirty: true);
  }

  Future<void> saveAs(String filePath) async {
    if (!_ensureWritable()) return;
    final doc = state.document;
    if (doc == null) return;

    final validationError = _validate(doc);
    if (validationError != null) {
      state = state.copyWith(errorMessage: validationError);
      return;
    }

    state = state.copyWith(isSaving: true, clearErrorMessage: true);
    try {
      await DialogueFileIO.save(filePath: filePath, document: doc);
      state = state.copyWith(isSaving: false, filePath: filePath, dirty: false);
    } catch (e) {
      state = state.copyWith(isSaving: false, errorMessage: '保存失败：$e');
    }
  }

  String? _validate(DialogueDocument document) {
    for (var i = 0; i < document.commands.length; i++) {
      final cmd = document.commands[i];
      if (cmd is CallCommand && cmd.target.trim().isEmpty) {
        return '第 ${i + 1} 条调用缺少目标（call target）。';
      }
    }
    return null;
  }
}
