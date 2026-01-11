import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'app_config.dart';
import 'app_config_store.dart';

final appConfigStoreProvider = Provider<AppConfigStore>((ref) {
  return const AppConfigStore();
});

final appConfigControllerProvider =
    AsyncNotifierProvider<AppConfigController, AppConfig>(
      AppConfigController.new,
    );

class AppConfigController extends AsyncNotifier<AppConfig> {
  late final AppConfigStore _store = ref.read(appConfigStoreProvider);

  @override
  Future<AppConfig> build() async {
    return _store.load();
  }

  Future<void> setExternalProjectPath(String path) async {
    final current = state.maybeWhen(
      data: (v) => v,
      orElse: () => const AppConfig(),
    );
    final next = current.copyWith(externalProjectPath: path);
    state = AsyncValue.data(next);
    await _store.save(next);
  }

  Future<void> clearExternalProjectPath() async {
    final current = state.maybeWhen(
      data: (v) => v,
      orElse: () => const AppConfig(),
    );
    final next = current.copyWith(clearExternalProjectPath: true);
    state = AsyncValue.data(next);
    await _store.save(next);
  }
}
