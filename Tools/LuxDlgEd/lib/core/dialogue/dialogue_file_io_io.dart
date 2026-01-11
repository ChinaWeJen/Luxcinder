import 'dart:convert';
import 'dart:io';

import '../fs/path_utils.dart';
import 'dlg_script_codec.dart';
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
      if (!entity.path.endsWith('.dlg')) continue;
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
    if (filePath.endsWith('.dlg')) {
      final scriptFile = File(filePath);
      if (!await scriptFile.exists()) {
        throw StateError('对话脚本不存在：$filePath');
      }

      final cacheFile = File(_cachePathForDlg(filePath));
      if (await cacheFile.exists()) {
        final cacheStat = await cacheFile.stat();
        final scriptStat = await scriptFile.stat();
        if (!cacheStat.modified.isBefore(scriptStat.modified)) {
          final cachedText = await cacheFile.readAsString();
          final decoded = jsonDecode(cachedText);
          if (decoded is Map) {
            return DialogueDocument.fromJson(decoded.cast<String, Object?>());
          }
        }
      }

      final scriptText = await scriptFile.readAsString();
      return DlgScriptCodec.decode(scriptText).document;
    }

    final jsonFile = File(filePath);
    final text = await jsonFile.readAsString();
    final decoded = jsonDecode(text);
    if (decoded is! Map) throw FormatException('对话文件格式不正确：$filePath');
    return DialogueDocument.fromJson(decoded.cast<String, Object?>());
  }

  static Future<void> save({
    required String filePath,
    required DialogueDocument document,
  }) async {
    if (filePath.endsWith('.dlg')) {
      final scriptFile = File(filePath);
      await scriptFile.parent.create(recursive: true);
      await scriptFile.writeAsString(DlgScriptCodec.encode(document));

      final cachePath = _cachePathForDlg(filePath);
      final cacheFile = File(cachePath);
      await cacheFile.parent.create(recursive: true);
      const encoder = JsonEncoder.withIndent('  ');
      await cacheFile.writeAsString(encoder.convert(document.toJson()));
      return;
    }

    // Backward compat: save JSON and also emit a sibling .dlg for review.
    final jsonFile = File(filePath);
    await jsonFile.parent.create(recursive: true);
    const encoder = JsonEncoder.withIndent('  ');
    await jsonFile.writeAsString(encoder.convert(document.toJson()));

    final dlgPath = joinPath(dirname(filePath), '${stem(filePath)}.dlg');
    final scriptFile = File(dlgPath);
    await scriptFile.writeAsString(DlgScriptCodec.encode(document));
  }

  static String resolveDefaultPath({
    required String workspaceRoot,
    required String fileStem,
  }) {
    final safeStem = fileStem
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), ' ');
    return joinPath(_dialogueDir(workspaceRoot), '$safeStem.dlg');
  }

  static String _cachePathForDlg(String dlgPath) {
    final dir = dirname(dlgPath);
    final name = '${stem(dlgPath)}.luxdlg.json';
    return joinAll(dir, ['.luxdlged', name]);
  }
}
