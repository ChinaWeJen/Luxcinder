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
        state = state.copyWith(
          document: doc,
          selectedIndex: doc.commands.isEmpty ? -1 : 0,
        );
      } else {
        state = state.copyWith(document: DialogueDocument.empty());
      }
    } catch (e) {
      state = state.copyWith(errorMessage: '打开失败：$e');
    }
  }

  void select(int index) {
    final doc = state.document;
    if (doc == null) return;
    if (index < 0 || index >= doc.commands.length) return;
    state = state.copyWith(selectedIndex: index);
  }

  void updateTitle(String title) {
    final doc = state.document;
    if (doc == null) return;
    state = state.copyWith(document: doc.copyWith(title: title), dirty: true);
  }

  void addSay() {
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
    final doc = state.document;
    final index = state.selectedIndex;
    if (doc == null) return;
    if (index < 0 || index >= doc.commands.length) return;
    final next = [...doc.commands];
    next[index] = cmd;
    state = state.copyWith(document: doc.copyWith(commands: next), dirty: true);
  }

  Future<void> saveAs(String filePath) async {
    final doc = state.document;
    if (doc == null) return;
    state = state.copyWith(isSaving: true, clearErrorMessage: true);
    try {
      await DialogueFileIO.save(filePath: filePath, document: doc);
      state = state.copyWith(isSaving: false, filePath: filePath, dirty: false);
    } catch (e) {
      state = state.copyWith(isSaving: false, errorMessage: '保存失败：$e');
    }
  }
}
