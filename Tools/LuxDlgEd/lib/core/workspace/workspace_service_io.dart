import 'dart:io';

import 'package:path_provider/path_provider.dart';

class WorkspaceService {
  static Future<String> resolveWorkspaceRoot({
    required String? externalProjectPath,
  }) async {
    if (externalProjectPath != null && externalProjectPath.trim().isNotEmpty) {
      return externalProjectPath;
    }

    final docDir = await getApplicationDocumentsDirectory();
    final root = Directory(
      '${docDir.path}${Platform.pathSeparator}lux_dlg_ed'
      '${Platform.pathSeparator}workspace',
    );
    await root.create(recursive: true);
    return root.path;
  }
}
