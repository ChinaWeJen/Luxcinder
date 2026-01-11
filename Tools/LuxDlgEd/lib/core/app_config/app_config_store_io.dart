import 'dart:convert';
import 'dart:io';

import 'package:path_provider/path_provider.dart';

import 'app_config.dart';

class AppConfigStore {
  const AppConfigStore();

  Future<File> _configFile() async {
    final dir = await getApplicationSupportDirectory();
    final root = Directory('${dir.path}${Platform.pathSeparator}lux_dlg_ed');
    await root.create(recursive: true);
    return File('${root.path}${Platform.pathSeparator}config.json');
  }

  Future<AppConfig> load() async {
    final file = await _configFile();
    if (!await file.exists()) return const AppConfig();
    final text = await file.readAsString();
    if (text.trim().isEmpty) return const AppConfig();

    final decoded = jsonDecode(text);
    if (decoded is! Map) return const AppConfig();
    return AppConfig.fromJson(decoded.cast<String, Object?>());
  }

  Future<void> save(AppConfig config) async {
    final file = await _configFile();
    const encoder = JsonEncoder.withIndent('  ');
    await file.writeAsString(encoder.convert(config.toJson()));
  }
}
