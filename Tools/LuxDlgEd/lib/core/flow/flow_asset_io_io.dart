import 'dart:convert';
import 'dart:io';

import '../fs/path_utils.dart';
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
  static String _flowRoot(String workspaceRoot) {
    return joinAll(workspaceRoot, ['Assets', 'Flow']);
  }

  static String _scriptsRoot(String workspaceRoot) {
    return joinAll(_flowRoot(workspaceRoot), ['Scripts']);
  }

  static String _bindingsRoot(String workspaceRoot) {
    return joinAll(_flowRoot(workspaceRoot), ['Bindings']);
  }

  static String _npcBindingsDir(String workspaceRoot) {
    return joinAll(_bindingsRoot(workspaceRoot), ['NPC']);
  }

  static Future<Directory> ensureFlowDirs(String workspaceRoot) async {
    final dir = Directory(_flowRoot(workspaceRoot));
    await dir.create(recursive: true);
    await Directory(_scriptsRoot(workspaceRoot)).create(recursive: true);
    await Directory(_bindingsRoot(workspaceRoot)).create(recursive: true);
    await Directory(_npcBindingsDir(workspaceRoot)).create(recursive: true);
    return dir;
  }

  static Future<List<FlowFileEntry>> listScripts(String workspaceRoot) async {
    await ensureFlowDirs(workspaceRoot);
    final root = Directory(_scriptsRoot(workspaceRoot));
    if (!await root.exists()) return const [];

    final entries = <FlowFileEntry>[];
    final stack = <Directory>[root];
    while (stack.isNotEmpty) {
      final dir = stack.removeLast();
      await for (final entity in dir.list(followLinks: false)) {
        if (entity is Directory) {
          stack.add(entity);
          continue;
        }
        if (entity is! File) continue;
        if (!entity.path.endsWith('.luxflow')) continue;
        final stat = await entity.stat();
        entries.add(
          FlowFileEntry(
            filePath: entity.path,
            fileName: entity.uri.pathSegments.isNotEmpty
                ? entity.uri.pathSegments.last
                : entity.path,
            lastModified: stat.modified,
          ),
        );
      }
    }

    entries.sort((a, b) => b.lastModified.compareTo(a.lastModified));
    return entries;
  }

  static Future<List<FlowFileEntry>> listNpcBindings(
    String workspaceRoot,
  ) async {
    await ensureFlowDirs(workspaceRoot);
    final dir = Directory(_npcBindingsDir(workspaceRoot));
    if (!await dir.exists()) return const [];

    final entries = <FlowFileEntry>[];
    await for (final entity in dir.list(followLinks: false)) {
      if (entity is! File) continue;
      if (!entity.path.endsWith('.json')) continue;
      final stat = await entity.stat();
      entries.add(
        FlowFileEntry(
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

  static String resolveDefaultScriptPath({
    required String workspaceRoot,
    required String fileStem,
  }) {
    final safeStem = fileStem
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), ' ');
    return joinPath(_scriptsRoot(workspaceRoot), '$safeStem.luxflow');
  }

  static String resolveNpcBindingPath({
    required String workspaceRoot,
    required String npcId,
  }) {
    final safe = npcId
        .trim()
        .replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')
        .replaceAll(RegExp(r'\s+'), '');
    return joinPath(_npcBindingsDir(workspaceRoot), '$safe.json');
  }

  static Future<String> loadScriptText(String filePath) async {
    final file = File(filePath);
    return file.readAsString();
  }

  static Future<void> saveScriptText({
    required String filePath,
    required String text,
  }) async {
    final file = File(filePath);
    await file.parent.create(recursive: true);
    await file.writeAsString(text);
  }

  static Future<FlowBindingFile> loadBinding(String filePath) async {
    final file = File(filePath);
    final text = await file.readAsString();
    final decoded = jsonDecode(text);
    if (decoded is! Map) throw FormatException('绑定文件格式不正确：$filePath');
    return FlowBindingFile.fromJson(decoded.cast<String, Object?>());
  }

  static Future<void> saveBinding({
    required String filePath,
    required FlowBindingFile file,
  }) async {
    final out = const JsonEncoder.withIndent('  ').convert(file.toJson());
    final f = File(filePath);
    await f.parent.create(recursive: true);
    await f.writeAsString(out);
  }

  static String toFlowRelativePath({
    required String workspaceRoot,
    required String absolutePath,
  }) {
    final flowRoot = _flowRoot(workspaceRoot);
    if (absolutePath.startsWith(flowRoot)) {
      var rel = absolutePath.substring(flowRoot.length);
      rel = rel.replaceAll('\\', '/');
      rel = rel.trimLeft();
      if (rel.startsWith('/')) rel = rel.substring(1);
      return rel;
    }
    return absolutePath.replaceAll('\\', '/');
  }

  static String resolveInWorkspace({
    required String workspaceRoot,
    required String flowRelativePath,
  }) {
    final rel = flowRelativePath.replaceAll('\\', '/').trimLeft();
    final parts = rel.split('/').where((p) => p.isNotEmpty).toList();
    return joinAll(workspaceRoot, ['Assets', 'Flow', ...parts]);
  }
}
