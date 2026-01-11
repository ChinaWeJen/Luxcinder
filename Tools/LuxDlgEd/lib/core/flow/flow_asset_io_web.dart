import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

import 'flow_binding.dart';

class FlowFileEntry {
  const FlowFileEntry({
    required this.filePath,
    required this.fileName,
    required this.lastModified,
  });

  final String filePath;
  final String fileName;
  final DateTime lastModified;
}

class FlowAssetIO {
  static const _scriptIndexKey = 'lux_dlg_ed.flow.scripts.index';
  static const _scriptDataPrefix = 'lux_dlg_ed.flow.scripts.data.';

  static const _bindingIndexKey = 'lux_dlg_ed.flow.bindings.index';
  static const _bindingDataPrefix = 'lux_dlg_ed.flow.bindings.data.';

  static Future<void> ensureFlowDirs(String workspaceRoot) async {
    // Web: no filesystem, nothing to do.
  }

  static Future<List<FlowFileEntry>> listScripts(String workspaceRoot) async {
    final prefs = await SharedPreferences.getInstance();
    final indexJson = prefs.getString(_scriptIndexKey);
    if (indexJson == null || indexJson.trim().isEmpty) return const [];
    final decoded = jsonDecode(indexJson);
    if (decoded is! Map) return const [];

    final entries = <FlowFileEntry>[];
    for (final e in decoded.entries) {
      final path = e.key;
      final modifiedMs = e.value;
      if (path is! String) continue;
      if (!path.endsWith('.luxflow')) continue;
      if (modifiedMs is! int) continue;

      final dataKey = '$_scriptDataPrefix$path';
      if (!prefs.containsKey(dataKey)) continue;
      entries.add(
        FlowFileEntry(
          filePath: path,
          fileName: path.split('/').isEmpty ? path : path.split('/').last,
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

  static Future<List<FlowFileEntry>> listNpcBindings(
    String workspaceRoot,
  ) async {
    final prefs = await SharedPreferences.getInstance();
    final indexJson = prefs.getString(_bindingIndexKey);
    if (indexJson == null || indexJson.trim().isEmpty) return const [];
    final decoded = jsonDecode(indexJson);
    if (decoded is! Map) return const [];

    final entries = <FlowFileEntry>[];
    for (final e in decoded.entries) {
      final path = e.key;
      final modifiedMs = e.value;
      if (path is! String) continue;
      if (!path.startsWith('Bindings/NPC/')) continue;
      if (!path.endsWith('.json')) continue;
      if (modifiedMs is! int) continue;

      final dataKey = '$_bindingDataPrefix$path';
      if (!prefs.containsKey(dataKey)) continue;
      entries.add(
        FlowFileEntry(
          filePath: path,
          fileName: path.split('/').isEmpty ? path : path.split('/').last,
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

  static String resolveDefaultScriptPath({
    required String workspaceRoot,
    required String fileStem,
  }) {
    final safeStem = fileStem
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), ' ');
    return 'Scripts/$safeStem.luxflow';
  }

  static String resolveNpcBindingPath({
    required String workspaceRoot,
    required String npcId,
  }) {
    final safe = npcId
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), '');
    return 'Bindings/NPC/$safe.json';
  }

  static Future<String> loadScriptText(String filePath) async {
    final prefs = await SharedPreferences.getInstance();
    final text = prefs.getString('$_scriptDataPrefix$filePath');
    if (text == null) throw StateError('脚本不存在：$filePath');
    return text;
  }

  static Future<void> saveScriptText({
    required String filePath,
    required String text,
  }) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('$_scriptDataPrefix$filePath', text);

    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    final index = _readIndex(prefs, _scriptIndexKey);
    index[filePath] = now;
    await prefs.setString(_scriptIndexKey, jsonEncode(index));
  }

  static Future<FlowBindingFile> loadBinding(String filePath) async {
    final prefs = await SharedPreferences.getInstance();
    final text = prefs.getString('$_bindingDataPrefix$filePath');
    if (text == null) throw StateError('绑定不存在：$filePath');
    final decoded = jsonDecode(text);
    if (decoded is! Map) throw FormatException('绑定文件格式不正确：$filePath');
    return FlowBindingFile.fromJson(decoded.cast<String, Object?>());
  }

  static Future<void> saveBinding({
    required String filePath,
    required FlowBindingFile file,
  }) async {
    final prefs = await SharedPreferences.getInstance();
    final out = const JsonEncoder.withIndent('  ').convert(file.toJson());
    await prefs.setString('$_bindingDataPrefix$filePath', out);

    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    final index = _readIndex(prefs, _bindingIndexKey);
    index[filePath] = now;
    await prefs.setString(_bindingIndexKey, jsonEncode(index));
  }

  static String toFlowRelativePath({
    required String workspaceRoot,
    required String absolutePath,
  }) {
    return absolutePath.replaceAll('\\', '/');
  }

  static String resolveInWorkspace({
    required String workspaceRoot,
    required String flowRelativePath,
  }) {
    return flowRelativePath.replaceAll('\\', '/');
  }

  static Map<String, Object?> _readIndex(SharedPreferences prefs, String key) {
    final raw = prefs.getString(key);
    if (raw == null || raw.trim().isEmpty) return <String, Object?>{};
    final decoded = jsonDecode(raw);
    if (decoded is Map) return decoded.cast<String, Object?>();
    return <String, Object?>{};
  }
}
