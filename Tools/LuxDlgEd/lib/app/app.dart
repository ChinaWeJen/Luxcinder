import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'router.dart';
import 'theme.dart';

class LuxDlgEdApp extends ConsumerWidget {
  const LuxDlgEdApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final router = ref.watch(goRouterProvider);
    return MaterialApp.router(
      title: 'LuxDlgEd',
      theme: buildAppTheme(),
      routerConfig: router,
    );
  }
}
