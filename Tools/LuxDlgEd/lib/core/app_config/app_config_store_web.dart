import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

import 'app_config.dart';

class AppConfigStore {
  const AppConfigStore();

  static const _key = 'lux_dlg_ed.config';

  Future<AppConfig> load() async {
    final prefs = await SharedPreferences.getInstance();
    final text = prefs.getString(_key);
    if (text == null || text.trim().isEmpty) return const AppConfig();

    final decoded = jsonDecode(text);
    if (decoded is! Map) return const AppConfig();
    return AppConfig.fromJson(decoded.cast<String, Object?>());
  }

  Future<void> save(AppConfig config) async {
    final prefs = await SharedPreferences.getInstance();
    const encoder = JsonEncoder.withIndent('  ');
    await prefs.setString(_key, encoder.convert(config.toJson()));
  }
}
