class AppConfig {
  const AppConfig({this.externalProjectPath});

  final String? externalProjectPath;

  AppConfig copyWith({
    String? externalProjectPath,
    bool clearExternalProjectPath = false,
  }) {
    return AppConfig(
      externalProjectPath: clearExternalProjectPath
          ? null
          : externalProjectPath ?? this.externalProjectPath,
    );
  }

  Map<String, Object?> toJson() => {'externalProjectPath': externalProjectPath};

  static AppConfig fromJson(Map<String, Object?> json) {
    final v = json['externalProjectPath'];
    return AppConfig(
      externalProjectPath: v is String && v.trim().isNotEmpty ? v : null,
    );
  }
}
