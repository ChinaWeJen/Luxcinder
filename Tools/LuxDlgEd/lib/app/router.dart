import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/editor/editor_open_args.dart';
import '../features/editor/editor_page.dart';
import '../features/flow/binding/flow_binding_editor_page.dart';
import '../features/flow/binding/flow_binding_open_args.dart';
import '../features/flow/flow_home_page.dart';
import '../features/flow/script/flow_script_editor_page.dart';
import '../features/flow/script/flow_script_open_args.dart';
import '../features/settings/settings_page.dart';

final goRouterProvider = Provider<GoRouter>((ref) {
  return GoRouter(
    routes: [
      GoRoute(path: '/', builder: (context, state) => const FlowHomePage()),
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
        path: '/flow/script',
        builder: (context, state) {
          final extra = state.extra;
          if (extra is FlowScriptOpenArgs) {
            return FlowScriptEditorPage(args: extra);
          }
          return const _MissingRouteArgsPage();
        },
      ),
      GoRoute(
        path: '/flow/binding/npc',
        builder: (context, state) {
          final extra = state.extra;
          if (extra is FlowBindingOpenArgs) {
            return FlowBindingEditorPage(args: extra);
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
