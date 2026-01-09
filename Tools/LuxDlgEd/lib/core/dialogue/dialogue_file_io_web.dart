import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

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
  static const _indexKey = 'lux_dlg_ed.dialogue.index';
  static const _dataPrefix = 'lux_dlg_ed.dialogue.data.';

  static Future<void> ensureDialogueDir(String workspaceRoot) async {
    // Web: no filesystem, nothing to do.
  }

  static Future<List<DialogueFileEntry>> listDialogueFiles(
    String workspaceRoot,
  ) async {
    final prefs = await SharedPreferences.getInstance();
    final indexJson = prefs.getString(_indexKey);
    if (indexJson == null || indexJson.trim().isEmpty) return const [];

    final decoded = jsonDecode(indexJson);
    if (decoded is! Map) return const [];

    final entries = <DialogueFileEntry>[];
    for (final e in decoded.entries) {
      final name = e.key;
      final modifiedMs = e.value;
      if (name is! String) continue;
      if (!name.endsWith('.luxdlg.json')) continue;
      if (modifiedMs is! int) continue;

      final dataKey = '$_dataPrefix$name';
      if (!prefs.containsKey(dataKey)) continue;

      entries.add(
        DialogueFileEntry(
          filePath: name,
          fileName: name,
          lastModified: DateTime.fromMillisecondsSinceEpoch(
            modifiedMs,
            isUtc: true,
          ).toLocal(),
        ),
      );
    }

    entries.sort((a, b) => b.lastModified.compareTo(a.lastModified));
    return entries;
  }

  static Future<DialogueDocument> load(String filePath) async {
    final prefs = await SharedPreferences.getInstance();
    final text = prefs.getString('$_dataPrefix$filePath');
    if (text == null || text.trim().isEmpty) {
      throw StateError('对话不存在：$filePath');
    }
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
    final prefs = await SharedPreferences.getInstance();
    const encoder = JsonEncoder.withIndent('  ');
    await prefs.setString(
      '$_dataPrefix$filePath',
      encoder.convert(document.toJson()),
    );

    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    final indexJson = prefs.getString(_indexKey);
    final index = <String, Object?>{};
    if (indexJson != null && indexJson.trim().isNotEmpty) {
      final decoded = jsonDecode(indexJson);
      if (decoded is Map) {
        index.addAll(decoded.cast<String, Object?>());
      }
    }
    index[filePath] = now;
    await prefs.setString(_indexKey, jsonEncode(index));
  }

  static String resolveDefaultPath({
    required String workspaceRoot,
    required String fileStem,
  }) {
    final safeStem = fileStem
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), ' ');
    return '$safeStem.luxdlg.json';
  }
}
