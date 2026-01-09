import '../../core/dialogue/dialogue_document.dart';

class EditorState {
  const EditorState({
    required this.workspaceRoot,
    required this.document,
    required this.filePath,
    required this.selectedIndex,
    required this.dirty,
    required this.readOnly,
    required this.isSaving,
    required this.errorMessage,
  });

  final String workspaceRoot;
  final DialogueDocument? document;
  final String? filePath;
  final int selectedIndex;
  final bool dirty;
  final bool readOnly;
  final bool isSaving;
  final String? errorMessage;

  EditorState copyWith({
    String? workspaceRoot,
    DialogueDocument? document,
    String? filePath,
    int? selectedIndex,
    bool? dirty,
    bool? readOnly,
    bool? isSaving,
    String? errorMessage,
    bool clearErrorMessage = false,
  }) {
    return EditorState(
      workspaceRoot: workspaceRoot ?? this.workspaceRoot,
      document: document ?? this.document,
      filePath: filePath ?? this.filePath,
      selectedIndex: selectedIndex ?? this.selectedIndex,
      dirty: dirty ?? this.dirty,
      readOnly: readOnly ?? this.readOnly,
      isSaving: isSaving ?? this.isSaving,
      errorMessage: clearErrorMessage
          ? null
          : errorMessage ?? this.errorMessage,
    );
  }

  static EditorState empty(String workspaceRoot) => EditorState(
    workspaceRoot: workspaceRoot,
    document: null,
    filePath: null,
    selectedIndex: -1,
    dirty: false,
    readOnly: false,
    isSaving: false,
    errorMessage: null,
  );
}
