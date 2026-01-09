import 'dart:convert';
import 'dart:io';

import '../fs/path_utils.dart';
import 'dialogue_document.dart';

class DialogueFileEntry {
  const DialogueFileEntry({
    required this.filePath,
    required this.fileName,
    required this.lastModified,
  });

  final String filePath;
  final String fileName;
  final DateTime lastModified;
}

class DialogueFileIO {
  static String _dialogueDir(String workspaceRoot) {
    return joinAll(workspaceRoot, ['Assets', 'Dialogue']);
  }

  static Future<Directory> ensureDialogueDir(String workspaceRoot) async {
    final dir = Directory(_dialogueDir(workspaceRoot));
    await dir.create(recursive: true);
    return dir;
  }

  static Future<List<DialogueFileEntry>> listDialogueFiles(
    String workspaceRoot,
  ) async {
    final dir = await ensureDialogueDir(workspaceRoot);
    final entries = <DialogueFileEntry>[];

    await for (final entity in dir.list(followLinks: false)) {
      if (entity is! File) continue;
      if (!entity.path.endsWith('.luxdlg.json')) continue;
      final stat = await entity.stat();
      entries.add(
        DialogueFileEntry(
          filePath: entity.path,
          fileName: entity.uri.pathSegments.isNotEmpty
              ? entity.uri.pathSegments.last
              : entity.path,
          lastModified: stat.modified,
        ),
      );
    }

    entries.sort((a, b) => b.lastModified.compareTo(a.lastModified));
    return entries;
  }

  static Future<DialogueDocument> load(String filePath) async {
    final file = File(filePath);
    final text = await file.readAsString();
    final decoded = jsonDecode(text);
    if (decoded is! Map) {
      throw FormatException('对话文件格式不正确：$filePath');
    }
    return DialogueDocument.fromJson(decoded.cast<String, Object?>());
  }

  static Future<void> save({
    required String filePath,
    required DialogueDocument document,
  }) async {
    final file = File(filePath);
    await file.parent.create(recursive: true);
    const encoder = JsonEncoder.withIndent('  ');
    await file.writeAsString(encoder.convert(document.toJson()));
  }

  static String resolveDefaultPath({
    required String workspaceRoot,
    required String fileStem,
  }) {
    final safeStem = fileStem
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), ' ');
    return joinPath(_dialogueDir(workspaceRoot), '$safeStem.luxdlg.json');
  }
}
