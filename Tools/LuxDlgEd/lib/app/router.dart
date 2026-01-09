import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/editor/editor_open_args.dart';
import '../features/editor/editor_page.dart';
import '../features/home/home_page.dart';
import '../features/settings/settings_page.dart';

final goRouterProvider = Provider<GoRouter>((ref) {
  return GoRouter(
    routes: [
      GoRoute(path: '/', builder: (context, state) => const HomePage()),
      GoRoute(
        path: '/editor',
        builder: (context, state) {
          final extra = state.extra;
          if (extra is EditorOpenArgs) {
            return EditorPage(args: extra);
          }
          return const _MissingRouteArgsPage();
        },
      ),
      GoRoute(
        path: '/settings',
        builder: (context, state) => const SettingsPage(),
      ),
    ],
  );
});

class _MissingRouteArgsPage extends StatelessWidget {
  const _MissingRouteArgsPage();

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('参数缺失')),
      body: const Center(child: Text('需要通过首页打开编辑器（缺少 EditorOpenArgs）。')),
    );
  }
}
